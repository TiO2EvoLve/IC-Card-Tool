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
    /// </summary>
    public void Apply(ChipInfo info, ulong uid)
    {
        Response = info.RawResponse ?? "该芯片类型无返回值";
        TryCount = Respon = string.Empty;

        if (!IsAuth)
        {
            AuthCheck = false;
            return;
        }

        if (uid == _lastAuthUid) return;
        _lastAuthUid = uid;
        AuthCheck = CheckAuth();
    }

    /// <summary>M1 / UL 等不走复旦指令的卡：无返回值。</summary>
    public void ApplyFallback(string response)
    {
        Response = response;
        TryCount = Respon = string.Empty;
        AuthCheck = false;
        _lastAuthUid = 0;
    }

    public void Clear()
    {
        Response = TryCount = Respon = string.Empty;
        AuthCheck = false;
        _lastAuthUid = 0;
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

        if (response?.StartsWith("63C", StringComparison.Ordinal) == true) TryCount = response.Substring(3, 1);
        else
        {
            AddLog("外部认证返回值:" + response);
            Respon = _cardErrorService.GetMessage(response ?? string.Empty);
        }

        return false;
    }

    private void AddLog(string message) => _contentViewModel.AddLog(message);
}
