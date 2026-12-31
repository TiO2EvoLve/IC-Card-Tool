using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Threading;
using AvaloniaEdit.Document;
using D8_Demo.Enum;
using D8_Demo.Models;
using D8_Demo.Tool;
using MiniExcelLibs;
using MiniExcelLibs.Attributes;
using MiniExcelLibs.OpenXml;
using MsBox.Avalonia;
using MsBox.Avalonia.Dto;
using MsBox.Avalonia.Models;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Stateless;

namespace D8_Demo.ViewModels;

public sealed partial class ContentViewModel : ReactiveObject
{
    // 读卡器状态机
    private enum ReaderState
    {
        PortClosed,
        PortOpen,
        Reading
    }

    private enum ReaderTrigger
    {
        OpenSucceeded,
        CloseSucceeded,
        StartReading,
        StopReading,
        PortLost
    }
    // D8工具函数
    private readonly CardHelper _cardHelper;
    // 系统设置类
    private readonly AppSettings _settings;
    // 数据库操作类
    private readonly Mdb _mdb;
    private readonly StateMachine<ReaderState, ReaderTrigger> _machine;
    private CancellationTokenSource? _cts;
    private Task? _runningTask;

    //端口
    [Reactive] private int _port = 100;
    //频率
    [Reactive] private int _hz = 115200;

    //端口指示灯
    [Reactive(SetModifier = AccessModifier.Private)]
    private IImmutableSolidColorBrush _color = Brushes.Red;
    //读卡指示灯
    [Reactive(SetModifier = AccessModifier.Private)]
    private IImmutableSolidColorBrush _findCard = Brushes.Red;

    //读取的信息参数
    [Reactive(SetModifier = AccessModifier.Private)]
    private string? _uid16, _uid16_, _uid10, _uid10_, _ats, _deviceName, _firmwareVersion;

    //状态展示
    [Reactive(SetModifier = AccessModifier.Private)]
    private State? _status = State.等待读取;

    //比特率下拉框
    public ObservableCollection<string> Options { get; } =
    [
        "1200", "2400", "4800", "9600", "14400", "19200", "28800", "38400", "57600", "115200", "128000", "230400",
        "256000", "460800", "921600"
    ];
    //选中的波特率
    [Reactive] private string? _selectedOption = "115200";
    // 下张新卡的编号
    [Reactive] private string _sn = "1";
    //是否保存开关
    [Reactive] private bool _isChecked = true;
    //读卡列表绑定
    public ObservableCollection<Card> Cards { get; } = new();
    public Card? LastReadCard { get; private set; }
    public event Action<Card>? CardLocated;

    [Reactive(SetModifier = AccessModifier.Private)]
    private bool _isRunning;

    //日志类
    [Reactive(SetModifier = AccessModifier.Private)]
    private TextDocument _logDoc = new();

    public ContentViewModel(CardHelper cardHelper, SettingsManage settingsManage, Mdb mdb)
    {
        _cardHelper = cardHelper;
        _settings = settingsManage.Settings;
        _mdb = mdb;
        _machine = new StateMachine<ReaderState, ReaderTrigger>(cardHelper.isConnected
            ? ReaderState.PortOpen
            : ReaderState.PortClosed);
        _machine.Configure(ReaderState.PortClosed).Permit(ReaderTrigger.OpenSucceeded, ReaderState.PortOpen);
        _machine.Configure(ReaderState.PortOpen).Permit(ReaderTrigger.CloseSucceeded, ReaderState.PortClosed)
            .Permit(ReaderTrigger.StartReading, ReaderState.Reading);
        _machine.Configure(ReaderState.Reading).Permit(ReaderTrigger.StopReading, ReaderState.PortOpen)
            .Permit(ReaderTrigger.PortLost, ReaderState.PortClosed);
    }

    [ReactiveCommand]
    public async Task OpenPort()
    {
        if (_machine.State != ReaderState.PortClosed) return;
        try
        {
            if (!_cardHelper.OpenPort(Convert.ToInt16(Port), Convert.ToInt32(SelectedOption)))
            {
                await ShowMessage("失败", "打开端口失败,请检查读卡器是否已连接");
                return;
            }

            _machine.Fire(ReaderTrigger.OpenSucceeded);
            Color = Brushes.LimeGreen;
            _cardHelper.Beep(_settings.Sound);
            AddLog("打开端口成功！");
        }
        catch (DllNotFoundException)
        {
            await ShowMessage("失败", "请根据你的系统更换对应的dcrf32.dll，请检查");
        }

        DeviceName = _cardHelper.GetDeviceName();
        FirmwareVersion = _cardHelper.GetDeviceVersion();
    }
    
    [ReactiveCommand]
    public async Task ClosePort()
    {
        if (IsRunning) await StopAsync();
        if (_cardHelper.ClosePort())
        {
            if (_machine.State == ReaderState.PortOpen) _machine.Fire(ReaderTrigger.CloseSucceeded);
            Color = Brushes.Red;
            AddLog("端口已关闭");
        }
        else await MessageBoxManager.GetMessageBoxStandard("失败", "关闭端口失败").ShowAsync();
    }

    [ReactiveCommand]
    private async Task ReadCard()
    {
        if (!_cardHelper.isConnected || _machine.State != ReaderState.PortOpen)
        {
            await ShowMessage("警告", "请先打开端口");
            return;
        }

        _machine.Fire(ReaderTrigger.StartReading);
        _cts = new CancellationTokenSource();
        IsRunning = true;
        _runningTask = Task.Run(() => RunLoopAsync(_cts.Token));
    }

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
            _cardHelper.Beep(_settings.Sound);
        }
    }

    private async Task RunLoopAsync(CancellationToken token)
    {
        ulong previousUid = 0;
        try
        {
            while (!token.IsCancellationRequested)
            {
                if (!_cardHelper.isConnected)
                {
                    await UiAsync(() =>
                    {
                        if (_machine.State == ReaderState.Reading) _machine.Fire(ReaderTrigger.PortLost);
                    });
                    break;
                }

                if (!_cardHelper.Reset())
                {
                    await UiAsync(() =>
                    {
                        Status = State.复位异常;
                        AddLog("复位异常");
                    });
                    break;
                }

                var cardUid = _cardHelper.FindCard();
                if (cardUid == 0)
                {
                    previousUid = 0;
                    await UiAsync(Clear);
                    await Task.Delay(_settings.SleepTime, token);
                    continue;
                }

                var uid16Raw = cardUid.ToString("X").PadLeft(8, '0');
                var uid16 = Tools.ChangeHexPairs(uid16Raw).PadLeft(8, '0');
                var uid10 = Convert.ToUInt32(uid16, 16).ToString();
                var uid10Raw = Convert.ToUInt32(uid16Raw, 16).ToString();
                var ats = _cardHelper.ResetHex();

                // 卡刚放上时可能还不稳定，ATS 一次读不到不代表不是 CPU 卡；本轮内先重试几次
                for (var retry = 0; retry < 2 && string.IsNullOrEmpty(ats); retry++)
                {
                    await Task.Delay(60, token);
                    _cardHelper.Reset();
                    ats = _cardHelper.ResetHex();
                }

                await UiAsync(() =>
                {
                    FindCard = Brushes.LimeGreen;
                    Uid16_ = uid16Raw;
                    Uid16 = uid16;
                    Uid10 = uid10;
                    Uid10_ = uid10Raw;
                    AddLog($"发现卡片:{uid16}");

                    var atsText = string.IsNullOrEmpty(ats) ? "非CPU卡" : ats;
                    Ats = atsText;
                    Status = string.IsNullOrEmpty(ats) ? State.非CPU卡 : State.读卡中;
                    if (previousUid == cardUid) Status = State.同一张卡;

                    var item = Cards.FirstOrDefault(card => card.UID10_ == uid10Raw);
                    if (item == null)
                    {
                        item = new Card
                        {
                            UID10 = uid10, UID10_ = uid10Raw, UID16 = uid16, UID16_ = uid16Raw, ATS = atsText,
                            Time = DateTime.Now
                        };
                        if (IsChecked)
                        {
                            if (!TryGetNextSn(Sn, out var next))
                            {
                                Status = State.卡号无效;
                                return;
                            }
                            item.SN = Sn;
                            Sn = next;
                        }

                        Cards.Add(item);
                        _cardHelper.Beep(_settings.Sound);
                    }
                    else if (!string.IsNullOrEmpty(ats))
                    {
                        // 之前（如第一轮卡未稳定）没读到 ATS 记为「非CPU卡」，后续读到就补全记录
                        if (item.ATS != ats)
                        {
                            item.ATS = ats;
                            Status = State.读卡中;
                        }
                    }

                    // 卡留在读卡器上时只定位一次，便于手动浏览其他记录。
                    if (previousUid != cardUid || LastReadCard != item)
                    {
                        LastReadCard = item;
                        CardLocated?.Invoke(item);
                    }
                });
                previousUid = cardUid;
                if (previousUid == cardUid) await Task.Delay(500, token);
                await Task.Delay(_settings.SleepTime, token);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            await UiAsync(() => AddLog("读取错误：" + ex.Message));
        }
        finally
        {
            await UiAsync(() =>
            {
                FindCard = Brushes.Red;
                Status = State.等待读取;
                IsRunning = false;
                if (_machine.State == ReaderState.Reading) _machine.Fire(ReaderTrigger.StopReading);
            });
            _cts?.Dispose();
            _cts = null;
            _runningTask = null;
        }
    }

    private static Task UiAsync(Action action) => Dispatcher.UIThread.InvokeAsync(action).GetTask();
    [ReactiveCommand]
    private void ClearCards()
    {
        LastReadCard = null;
        Cards.Clear();
    }

    private static bool TryGetNextSn(string? value, out string next)
    {
        next = "";
        if (!ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            || number == ulong.MaxValue) return false;

        next = (number + 1).ToString(CultureInfo.InvariantCulture).PadLeft(value.Length, '0');
        return true;
    }

    [ReactiveCommand]
    private async Task SaveData()
    {
        if (Cards.Count == 0)
        {
            await ShowMessage("失败", "没有数据需要保存");
            return;
        }

        if (App.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktopApp ||
            desktopApp.MainWindow is not { } owner) return;

        var format = await MessageBoxManager.GetMessageBoxCustom(new MessageBoxCustomParams
        {
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ContentTitle = "保存卡片信息",
            ContentMessage = "请选择保存到桌面的文件格式",
            ButtonDefinitions = new[]
            {
                new ButtonDefinition { Name = "MDB" },
                new ButtonDefinition { Name = "Excel" },
                new ButtonDefinition { Name = "取消", IsCancel = true }
            }
        }).ShowWindowDialogAsync(owner);
        if (format is not ("MDB" or "Excel")) return;

        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        try
        {
            string fileName;
            if (format == "Excel")
            {
                fileName = $"卡片信息_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx";
                var rows = Cards.Select(card => new Dictionary<string, object>
                {
                    [nameof(Card.SN)] = card.SN ?? "",
                    [nameof(Card.UID16)] = card.UID16 ?? "",
                    [nameof(Card.UID16_)] = card.UID16_ ?? "",
                    [nameof(Card.UID10)] = card.UID10 ?? "",
                    [nameof(Card.UID10_)] = card.UID10_ ?? "",
                    [nameof(Card.ATS)] = card.ATS ?? "",
                    [nameof(Card.Time)] = card.Time
                }).ToArray();
                var configuration = new OpenXmlConfiguration
                {
                    DynamicColumns =
                    [
                        new DynamicExcelColumn(nameof(Card.SN)) { Width = 20 },
                        new DynamicExcelColumn(nameof(Card.UID16)) { Width = 14 },
                        new DynamicExcelColumn(nameof(Card.UID16_)) { Width = 14 },
                        new DynamicExcelColumn(nameof(Card.UID10)) { Width = 16 },
                        new DynamicExcelColumn(nameof(Card.UID10_)) { Width = 16 },
                        new DynamicExcelColumn(nameof(Card.ATS)) { Width = 48 },
                        new DynamicExcelColumn(nameof(Card.Time)) { Width = 24 }
                    ]
                };
                await Task.Run(() => MiniExcel.SaveAs(Path.Combine(desktop, fileName), rows,
                    sheetName: "卡片信息", configuration: configuration));
            }
            else
            {
                if (!Mdb.IsEngineInstalled())
                {
                    await ShowMessage("警告", "未检测到可用的 Microsoft Access 数据库驱动。请安装与程序位数匹配的 Access 数据库引擎，或选择保存为 Excel。");
                    return;
                }

                fileName = "卡片信息.mdb";
                var destination = Path.Combine(desktop, fileName);
                var cards = Cards.ToArray();
                var template = Path.Combine(AppContext.BaseDirectory, "temple", fileName);
                await Task.Run(() =>
                {
                    // 数据全部写入后再替换桌面上的旧文件。
                    var pending = Path.Combine(desktop, $"{Guid.NewGuid():N}.mdb");
                    try
                    {
                        File.Copy(template, pending);
                        _mdb.SaveCards(pending, cards);
                        File.Move(pending, destination, overwrite: true);
                    }
                    finally
                    {
                        File.Delete(pending);
                    }
                });
            }
            await ShowMessage("成功", $"已保存到桌面：{fileName}");
        }
        catch (Exception ex)
        {
            await ShowMessage("失败", $"保存失败：{ex.Message}");
        }
    }

    private void Clear()
    {
        FindCard = Brushes.Red;
        Uid10 = Uid10_ = Uid16 = Uid16_ = Ats = "";
        Status = State.等待放卡;
    }

    [ReactiveCommand]
    private void ClearLogs() => LogDoc.Text = string.Empty;

    public void AddLog(string msg) =>
        Dispatcher.UIThread.Post(() => LogDoc.Insert(LogDoc.TextLength, $"{msg}{Environment.NewLine}"));

    private static Task ShowMessage(string title, string message) =>
        MessageBoxManager.GetMessageBoxStandard(title, message).ShowAsync();
}

