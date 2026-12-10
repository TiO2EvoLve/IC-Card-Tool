using D8_Demo.Tool;

namespace D8_Demo.Models;

/// <summary>
/// 一次寻卡得到的卡片特征。厂商判定只需要这些信息，判定器不关心寻卡与复位流程。
/// </summary>
/// <param name="Uid">寻卡返回的 UID</param>
/// <param name="Atqa">特征值（ATQA）</param>
/// <param name="Sak">选卡返回的 SAK</param>
/// <param name="Ats">复位返回的 ATS，非 CPU 卡为空</param>
public readonly record struct CardSnapshot(ulong Uid, string Atqa, string Sak, string Ats)
{
    /// <summary>8 位十六进制 UID（未调整字节序）。</summary>
    public string UidRaw => Uid.ToString("X8");

    /// <summary>字节对反转后的 UID，华翼 3DES 密钥派生使用（与参考实现一致）。</summary>
    public string UidReversed => Tools.ChangeHexPairs(UidRaw);
}
