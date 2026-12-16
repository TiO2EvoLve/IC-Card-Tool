using System;
using System.Diagnostics.CodeAnalysis;
using D8_Demo.Models;
using D8_Demo.Tool;

namespace D8_Demo.Service.Chip;

/// <summary>
/// 华翼（HYCOS）芯片判定。判定链与参考实现（CommonTools/读版本工具.cs）一致：
/// <list type="number">
/// <item>000A000000 读版本，返回必须是「版本数据 + 9000」才算华翼（如 8105202410110128454445504F4E4C599000）；
/// 6D00、无返回、仅有 9000 等都不算，本类返回 null，交给别的厂商判定器。</item>
/// <item>320B 链：0084000008 取随机数 → 00DB000008 + 3DES(固定密钥派生的会话密钥) → 103BB86802，
/// 返回以 320B 开头则型号 A4_V2。</item>
/// <item>320A 链：0084000008 取随机数 → 00DB + 默认密钥（UID 派生）→ 103BB86802，
/// 返回以 320A 开头则型号 A4_V1。</item>
/// <item>两条链都不成立时，若 0A 返回以 80 开头且长度 36，则型号 A7（完整名称 HY4616A7）。</item>
/// <item>仍不成立：厂商确认为华翼，型号与 COS 版本留空（界面显示未知）。</item>
/// </list>
/// COS 版本取 0A 返回里的 4 位码（A4 系列取 [^8..^4]，为 0000 时取 [28..32]；A7 取 [12..16]）。
/// </summary>
public sealed class HycosChipReader(CardHelper cardHelper) : IChipReader
{
    /// <summary>读版本。</summary>
    private const string ReadVersion = "000A000000";

    /// <summary>取 8 字节随机数。</summary>
    private const string GetRandom = "0084000008";

    /// <summary>读型号，返回 320A / 320B + 9000。</summary>
    private const string ReadModel = "103BB86802";

    /// <summary>320B 认证头（后接 8 字节密文）。</summary>
    private const string Auth320B = "00DB000008";

    /// <summary>320A 认证头（后接 2 字节认证数据与 00）。</summary>
    private const string Auth320A = "00DB";

    /// <summary>320B 会话密钥派生用的固定主密钥。</summary>
    private const string Key320B = "96B7C13C0A7BA8B5877668E77D28D303";

    /// <summary>320B 密钥派生里的异或掩码。</summary>
    private const string Mask320B = "FFFFFFFFFFFFFFFF";

    /// <summary>型号：103BB86802 的返回前缀 → 显示名。</summary>
    private const string ModelA4V2 = "A4_V2";
    private const string ModelA4V1 = "A4_V1";

    /// <summary>A7 的完整芯片名称。</summary>
    private const string ModelA7 = "HY4616A7";

    public CardVendor Vendor => CardVendor.Hycos;

    public ChipInfo? TryRead(CardSnapshot card)
    {
        var version = cardHelper.APDU(ReadVersion);

        // 不是华翼：复旦等卡片会回 6D00（未知指令）、其它状态字，或只有 9000 没有版本数据
        if (!IsHycosVersionResponse(version)) return null;

        var info = new ChipInfo(Vendor) { RawResponse = version };
        var uid = card.UidReversed;

        // 320B：支持 00DB000008 握手的卡片
        if (TryHandshake320B(uid) && HasModel("320B"))
            return info with { Model = ModelA4V2, CosVersion = HycosVersionParser.A4CosVersion(version) };

        // 320A：只支持 00DB 默认密钥握手的卡片
        if (TryHandshake320A(uid) && HasModel("320A"))
            return info with { Model = ModelA4V1, CosVersion = HycosVersionParser.A4CosVersion(version) };

        // A7：两条链都不支持，只能按 0A 返回的形态判断
        if (HycosVersionParser.IsA7(version))
            return info with { Model = ModelA7, CosVersion = HycosVersionParser.A7CosVersion(version) };

        // 确认是华翼，但型号 / COS 版本未知
        return info;
    }

    /// <summary>320B 握手：随机数 + 3DES 会话密钥。00DB 的结果不作判据，由 103BB86802 的返回确认型号。</summary>
    private bool TryHandshake320B(string uid)
    {
        var random = RequestRandom();
        if (random == null) return false;

        var challenge = Tools.EncryptEcb(Tools.HexStringToBytes(random), DeriveKey320B(uid));
        cardHelper.APDU(Auth320B + Convert.ToHexString(challenge));
        return true;
    }

    /// <summary>320A 握手：随机数 + 默认密钥（UID 派生）。</summary>
    private bool TryHandshake320A(string uid)
    {
        var random = RequestRandom();
        if (random == null) return false;

        var key = Tools.HexStringToBytes(uid + "00000000" + uid + "00000000");
        var plain = Tools.DecryptEcb(Tools.HexStringToBytes(random), key);
        var payload = new[]
        {
            (byte)(plain[0] ^ plain[6]),
            (byte)(plain[3] | plain[5])
        };
        cardHelper.APDU(Auth320A + Convert.ToHexString(payload) + "00");
        return true;
    }

    /// <summary>
    /// 320B 会话密钥：主密钥分别加密（UID+00000000）与（UID+00000000 异或 FF..FF），
    /// 各取前 8 字节拼成 16 字节会话密钥。
    /// </summary>
    private static byte[] DeriveKey320B(string uid)
    {
        var masterKey = Tools.HexStringToBytes(Key320B);
        var seed = Tools.HexStringToBytes(uid + "00000000");
        var mask = Tools.HexStringToBytes(Mask320B);

        var left = Tools.EncryptEcb(seed, masterKey);
        var mixed = new byte[seed.Length];
        for (var i = 0; i < seed.Length; i++) mixed[i] = (byte)(seed[i] ^ mask[i]);
        var right = Tools.EncryptEcb(mixed, masterKey);

        var sessionKey = new byte[16];
        Buffer.BlockCopy(left, 0, sessionKey, 0, 8);
        Buffer.BlockCopy(right, 0, sessionKey, 8, 8);
        return sessionKey;
    }

    /// <summary>0084000008 取 8 字节随机数（16 位十六进制），失败返回 null。</summary>
    private string? RequestRandom()
    {
        var response = cardHelper.APDU(GetRandom);
        if (!IsSuccess(response)) return null;

        var payload = response![..^4]; // 去掉 9000
        return payload.Length >= 16 ? payload[..16] : null;
    }

    /// <summary>103BB86802 是否返回指定型号前缀（320A / 320B）。</summary>
    private bool HasModel(string expectedPrefix)
    {
        var response = cardHelper.APDU(ReadModel);
        return IsSuccess(response) && response.StartsWith(expectedPrefix, StringComparison.Ordinal);
    }

    /// <summary>
    /// 000A000000 读版本的返回是否是华翼版本串：必须有版本数据且以 9000 结尾。
    /// 示例：8105202410110128454445504F4E4C599000（36 位，末尾 9000）。
    /// </summary>
    private static bool IsHycosVersionResponse([NotNullWhen(true)] string? response) =>
        response is { Length: > 4 } && response.EndsWith("9000", StringComparison.Ordinal);

    /// <summary>APDU 返回是否成功（以 9000 结尾）。</summary>
    private static bool IsSuccess([NotNullWhen(true)] string? response) =>
        response is { Length: >= 4 } && response.EndsWith("9000", StringComparison.Ordinal);
}
