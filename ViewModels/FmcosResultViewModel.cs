using System;
using D8_Demo.Models;
using D8_Demo.Service;
using D8_Demo.Tool;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace D8_Demo.ViewModels;

/// <summary>
/// 复旦（FMCOS）结果面板（M1 / UL 等非华翼卡也显示在这里）。
/// 只做展示与「外部认证」这一项复旦特有交互，判定逻辑在 <see cref="Service.Chip.FmcosChipReader"/> 里。
/// </summary>
public partial class FmcosResultViewModel : ReactiveObject
{
    private readonly CardHelper _cardHelper;
    private readonly CardErrorService _cardErrorService;
    private readonly ContentViewModel _contentViewModel;
    private ulong _lastAuthUid;

    // 按 UID 缓存的最近一次认证结果，用于轮询时还原展示（不重复发认证指令）
    private string _lastTryCount = string.Empty;
    private string _lastRespon = string.Empty;
    private bool _lastAuthOk;

    [Reactive] private string _response = string.Empty;
    [Reactive] private bool _isAuth;
    [Reactive] private bool _authCheck;
    [Reactive] private string _tryCount = string.Empty;
    [Reactive] private string _respon = string.Empty;

    public FmcosResultViewModel(CardHelper cardHelper, CardErrorService cardErrorService,
        ContentViewModel contentViewModel)
    {
        _cardHelper = cardHelper;
        _cardErrorService = cardErrorService;
        _contentViewModel = contentViewModel;
    }

    /// <summary>
    /// 展示 CPU 卡判定结果；开启外部认证时按 UID 只认证一次，避免重复认证导致锁卡。
    /// 认证结果按 UID 缓存：同一张卡轮询时直接还原上次结果与剩余次数（不重复认证），
    /// 关闭认证开关才清空缓存，卡拿开只清展示。
    /// </summary>
    public void Apply(ChipInfo info, ulong uid)
    {
        Response = info.RawResponse ?? "该芯片类型无返回值";

        if (!IsAuth)
        {
            ResetAuth();
            return;
        }

        if (uid == _lastAuthUid)
        {
            RestoreAuthDisplay();
            return;
        }

        _lastAuthUid = uid;
        TryCount = Respon = string.Empty;
        AuthCheck = CheckAuth();
        _lastTryCount = TryCount;
        _lastRespon = Respon;
        _lastAuthOk = AuthCheck;
    }

    /// <summary>M1 / UL 等不走复旦指令的卡：无返回值。同一张卡只是本轮没读到 ATS 时保留上次认证展示。</summary>
    public void ApplyFallback(string response, ulong uid)
    {
        Response = response;

        if (uid == _lastAuthUid)
        {
            RestoreAuthDisplay();
            return;
        }

        TryCount = Respon = string.Empty;
        AuthCheck = false;
    }

    /// <summary>卡拿开：清空展示（含读版本返回值），保留按 UID 缓存的认证结果；同一张卡再放上不会重复认证消耗次数。</summary>
    public void Clear()
    {
        Response = TryCount = Respon = string.Empty;
        AuthCheck = false;
    }

    private void RestoreAuthDisplay()
    {
        TryCount = _lastTryCount;
        Respon = _lastRespon;
        AuthCheck = _lastAuthOk;
    }

    private void ResetAuth()
    {
        _lastAuthUid = 0;
        _lastTryCount = _lastRespon = string.Empty;
        _lastAuthOk = false;
        TryCount = Respon = string.Empty;
        AuthCheck = false;
    }

    /// <summary>复旦外部认证（0084000008 取随机数，3DES 后 0082000008 验证）。</summary>
    private bool CheckAuth()
    {
        AddLog("进行外部认证验证");
        var random = _cardHelper.APDU("0084000008");
        if (string.IsNullOrWhiteSpace(random) || random.Length < 16) return false;

        var randomBytes = Tools.HexStringToBytes(random[..16]);
        var keyBytes = Tools.HexStringToBytes("FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF");
        var data = Tools.EncryptEcb(randomBytes, keyBytes);
        var response = _cardHelper.APDU("0082000008" + Convert.ToHexString(data));

        if (response == "9000")
        {
            AddLog("外部认证成功");
            return true;
        }

        if (response?.StartsWith("63C", StringComparison.Ordinal) == true)
        {
            // 63Cx：x 为剩余可尝试次数，保留在界面上直到卡拿开
            TryCount = response.Substring(3, 1);
            AddLog($"外部认证未通过，剩余次数：{TryCount}");
        }
        else
        {
            AddLog("外部认证返回值:" + response);
            Respon = _cardErrorService.GetMessage(response ?? string.Empty);
        }

        return false;
    }

    private void AddLog(string message) => _contentViewModel.AddLog(message);
}
