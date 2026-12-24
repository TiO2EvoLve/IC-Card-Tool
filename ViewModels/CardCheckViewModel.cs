using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media;
using D8_Demo.Enum;
using D8_Demo.Models;
using D8_Demo.Service.Chip;
using D8_Demo.Tool;
using MsBox.Avalonia;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace D8_Demo.ViewModels;

/// <summary>
/// 芯片检测：只负责「寻卡 → 取卡特征 → 交给厂商判定服务 → 分发给对应厂商面板」，
/// 不含任何厂商协议细节；华翼与复旦的判定分别在
/// <see cref="HycosChipReader"/> / <see cref="FmcosChipReader"/> 中，互不引用。
/// </summary>
public partial class CardCheckViewModel : ReactiveObject
{
    private readonly CardHelper _cardHelper;
    private readonly ContentViewModel _contentViewModel;
    private readonly SettingsManage _settingsManage;
    private readonly ChipIdentificationService _chipIdentification;

    /// <summary>华翼判定结果缓存（按 UID）：同一张卡只握手一次，避免轮询反复认证。</summary>
    private readonly Dictionary<string, ChipInfo> _hycosCache = new();

    private CancellationTokenSource? _cts;
    private Task? _runningTask;
    private ulong _lastReportedUid;

    [Reactive] private IImmutableSolidColorBrush _findCard = Brushes.Red;

    /// <summary>检测结果一句话结论：芯片型号（如 FM1280-2164 / A4_V2）；无卡、停止时是提示语。</summary>
    [Reactive] private string _status = "未检测到卡片";

    [Reactive] private string _ats = string.Empty;
    [Reactive] private string _atqa = string.Empty;
    [Reactive] private string _sak = string.Empty;
    [Reactive] private int _lastDuration;
    [Reactive] private int _count;
    [Reactive] private CardCheckType _cardCheckType = CardCheckType.Unknown;

    /// <summary>标识是否正在检测中。</summary>
    [Reactive] private bool _isChecking;

    [Reactive] private CplcInfo? _factoryInfo;

    // 其他厂商和未知芯片不显示任一专用面板。
    [Reactive] private bool _isHycosPanel;
    [Reactive] private bool _isFmcosPanel = true;

    /// <summary>复旦 / 非 CPU 卡结果面板。</summary>
    public FmcosResultViewModel Fmcos { get; }

    /// <summary>华翼卡结果面板。</summary>
    public HycosResultViewModel Hycos { get; }

    public bool IsCpu => CardCheckType == CardCheckType.Cpu;
    public bool IsM1 => CardCheckType == CardCheckType.M1;
    public bool IsUl => CardCheckType == CardCheckType.Ul;

    public ObservableCollection<CardTable> Tables { get; } =
    [
        new() { Name = "S50", Atqa = "4", Sak = "08" }, new() { Name = "S70", Atqa = "4", Sak = "18" },
        new() { Name = "UL", Atqa = "44", Sak = "00" }, new() { Name = "CPU", Atqa = "8", Sak = "20" },
        
    ];

    public CardCheckViewModel(CardHelper cardHelper, ContentViewModel contentViewModel, SettingsManage settingsManage,
        ChipIdentificationService chipIdentification, FmcosResultViewModel fmcos, HycosResultViewModel hycos)
    {
        _cardHelper = cardHelper;
        _contentViewModel = contentViewModel;
        _settingsManage = settingsManage;
        _chipIdentification = chipIdentification;
        Fmcos = fmcos;
        Hycos = hycos;

        this.WhenAnyValue(x => x.CardCheckType).Subscribe(_ =>
        {
            this.RaisePropertyChanged(nameof(IsCpu));
            this.RaisePropertyChanged(nameof(IsM1));
            this.RaisePropertyChanged(nameof(IsUl));
        });
    }

    [ReactiveCommand]
    private async Task CheckChipType()
    {
        if (!_cardHelper.isConnected)
        {
            await ShowMessage("警告", "请先打开端口");
            return;
        }

        if (_cts != null) return;
        _cts = new CancellationTokenSource();
        IsChecking = true;
        _runningTask = Task.Run(() => Check(_cts.Token));
    }

    [ReactiveCommand]
    private Task StopChipType() => StopAsync();

    public async Task StopAsync(TimeSpan? timeout = null)
    {
        var cts = _cts;
        if (cts == null) return;
        await cts.CancelAsync();
        try
        {
            await (_runningTask ?? Task.CompletedTask).WaitAsync(timeout ?? TimeSpan.FromSeconds(2));
        }
        catch (TimeoutException)
        {
        }
        finally
        {
            FindCard = Brushes.Red;
            Count = 0;
            ShowNoCard();
            Status = "已停止检测";
        }
    }

    private async Task Check(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                var stopwatch = Stopwatch.StartNew();
                if (!_cardHelper.isConnected) break;

                if (!_cardHelper.Reset())
                {
                    ShowNoCard();
                    await Delay(token);
                    continue;
                }

                var cardUid = _cardHelper.FindCard();
                if (cardUid == 0)
                {
                    ShowNoCard();
                    await Delay(token);
                    continue;
                }

                if (cardUid != _lastReportedUid) FactoryInfo = null;
                FindCard = Brushes.LimeGreen;
                Atqa = _cardHelper.Request();
                var uid = _cardHelper.Anticoll();
                Sak = string.IsNullOrEmpty(uid) ? string.Empty : _cardHelper.Select(uid);
                CardCheckType = Sak switch
                {
                    "08" or "18" => CardCheckType.M1,
                    "00" => CardCheckType.Ul,
                    "20" => CardCheckType.Cpu,
                    _ => CardCheckType.Unknown
                };

                var ats = _cardHelper.ResetHex();
                Ats = ats;

                // 非 CPU 卡没有 ATS，不做厂商判定，保持原有 M1 / UL 处理
                if (string.IsNullOrEmpty(ats)) ShowNonCpuCard(Atqa, Sak, cardUid);
                else ShowCpuCard(cardUid, ats);

                FindCard = Brushes.Red;
                _cardHelper.Beep(_settingsManage.Settings.Sound);
                Count++;
                stopwatch.Stop();
                LastDuration = (int)stopwatch.ElapsedMilliseconds;
                await Delay(token);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            _contentViewModel.AddLog("卡片检测错误：" + ex.Message);
        }
        finally
        {
            FactoryInfo = null;
            FindCard = Brushes.Red;
            IsChecking = false;
            _cts?.Dispose();
            _cts = null;
            _runningTask = null;
        }
    }

    /// <summary>M1 / UL 等非 CPU 卡：沿用原有型号判断，展示在复旦面板里。</summary>
    private void ShowNonCpuCard(string atqa, string sak, ulong cardUid)
    {
        FactoryInfo = null;
        IsFmcosPanel = true;
        IsHycosPanel = false;
        Ats = "该芯片类型无ATS";

        var model = atqa switch
        {
            "44" when sak == "00" => "UL卡",
            "4" when sak == "08" => "M1 S50卡",
            "4" when sak == "18" => "M1 S70卡",
            _ => "未知芯片型号"
        };

        Fmcos.ApplyFallback("该芯片类型无返回值", cardUid);
        Hycos.Clear();
        Status = model;
        _lastReportedUid = 0;
    }

    /// <summary>CPU 卡：交给厂商判定服务，按厂商分发给对应面板。</summary>
    private void ShowCpuCard(ulong cardUid, string ats)
    {
        var card = new CardSnapshot(cardUid, Atqa, Sak, ats);
        var info = Identify(card);

        FactoryInfo = info.FactoryInfo;
        IsHycosPanel = info.Vendor == CardVendor.Hycos;
        IsFmcosPanel = info.Vendor == CardVendor.Fmcos;
        CardCheckType = CardCheckType.Cpu;
        switch (info.Vendor)
        {
            case CardVendor.Hycos:
                Hycos.Apply(info);
                Fmcos.Clear();
                Status = info.Model ?? "华翼 · 未知型号";
                break;
            case CardVendor.Fmcos:
                Fmcos.Apply(info, cardUid);
                Hycos.Clear();
                Status = info.Model ?? "复旦 · 未知型号";
                break;
            default:
                // Fmcos.Apply 可能触发外部认证，未知卡和其他厂商只清空展示。
                Fmcos.Clear();
                Hycos.Clear();
                Status = info.FactoryInfo is { } factory
                    ? $"{factory.Manufacturer}（{factory.ManufacturerCode}）"
                    : "未知芯片";
                break;
        }

        if (cardUid != _lastReportedUid)
        {
            _lastReportedUid = cardUid;
            ReportIdentification(card, info);
        }
    }

    /// <summary>华翼结果按 UID 缓存（握手有失败计数风险，同一张卡不重复握手）；复旦与原来一样每轮重读。</summary>
    private ChipInfo Identify(CardSnapshot card)
    {
        if (_hycosCache.TryGetValue(card.UidRaw, out var cached)) return cached;

        var info = _chipIdentification.Identify(card);
        if (info.Vendor == CardVendor.Hycos && info.RawResponse != null)
            _hycosCache[card.UidRaw] = info;
        return info;
    }

    private void ShowNoCard()
    {
        FindCard = Brushes.Red;
        Status = "未检测到卡片";
        Ats = Atqa = Sak = string.Empty;
        CardCheckType = CardCheckType.Unknown;
        Fmcos.Clear();
        Hycos.Clear();
        FactoryInfo = null;
        IsFmcosPanel = true;
        IsHycosPanel = false;
        _lastReportedUid = 0;
        if (_hycosCache.Count > 0) _hycosCache.Clear();
    }

    /// <summary>换卡时把判定结论写进日志（不记录指令与返回值的收发细节）。</summary>
    private void ReportIdentification(CardSnapshot card, ChipInfo info)
    {
        var summary = info.Vendor switch
        {
            CardVendor.Hycos => $"华翼芯片 {info.Model ?? "未知型号"}，COS版本 {info.CosVersion ?? "未知"}",
            CardVendor.Fmcos => $"复旦芯片 {info.Model ?? "未知型号"}",
            _ => Status
        };
        _contentViewModel.AddLog($"卡片 {card.UidReversed}：{summary}");
    }

    private Task Delay(CancellationToken token) => Task.Delay(_settingsManage.Settings.SleepTime, token);

    private Task ShowMessage(string title, string message) =>
        MessageBoxManager.GetMessageBoxStandard(title, message).ShowAsync();
}
