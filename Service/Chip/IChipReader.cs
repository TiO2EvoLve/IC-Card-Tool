using D8_Demo.Models;

namespace D8_Demo.Service.Chip;

/// <summary>
/// 单个厂商的芯片判定器。各实现之间互不引用、互不知道对方指令，
/// 新增厂商只需再实现一个并注册进 <see cref="ChipIdentificationService"/>。
/// </summary>
public interface IChipReader
{
    /// <summary>本实现负责的厂商。</summary>
    CardVendor Vendor { get; }

    /// <summary>
    /// 尝试按本厂商协议读取芯片信息。
    /// 返回 null 表示「这张卡不是本厂商的卡」，调用方应继续询问下一个厂商。
    /// </summary>
    /// <param name="card">一次寻卡得到的卡片特征</param>
    ChipInfo? TryRead(CardSnapshot card);
}
