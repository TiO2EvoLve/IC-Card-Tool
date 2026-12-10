namespace D8_Demo.Models;

/// <summary>
/// 厂商判定结果：只描述「这张卡是谁家的、型号与版本号是多少」，不包含任何指令与协议细节。
/// 由 <see cref="Service.Chip.IChipReader"/> 产出，供界面层展示。
/// </summary>
public sealed record ChipInfo(CardVendor Vendor)
{
    /// <summary>芯片型号，如 FM1280-2164、A4_V2、A4_V1、A7；null 表示型号未能识别。</summary>
    public string? Model { get; init; }

    /// <summary>COS 版本（4 位码，如 0037），目前只有华翼链路会给出。</summary>
    public string? CosVersion { get; init; }

    /// <summary>读版本指令的原始返回（华翼为 000A000000 的返回，复旦为 80CA00F10A 的返回）。</summary>
    public string? RawResponse { get; init; }
}
