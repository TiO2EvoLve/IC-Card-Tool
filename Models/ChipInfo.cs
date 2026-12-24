namespace D8_Demo.Models;

/// <summary>
/// 厂商判定结果。出厂信息与厂商专用的版本响应分别保留。
/// </summary>
public sealed record ChipInfo(CardVendor Vendor)
{
    public CplcInfo? FactoryInfo { get; init; }

    /// <summary>芯片型号，如 FM1280-2164、A4_V2、A4_V1、A7；null 表示型号未能识别。</summary>
    public string? Model { get; init; }

    /// <summary>COS 版本（4 位码，如 0037），目前只有华翼链路会给出。</summary>
    public string? CosVersion { get; init; }

    /// <summary>读版本指令的原始返回（华翼为 000A000000 的返回，复旦为 80CA00F10A 的返回）。</summary>
    public string? RawResponse { get; init; }
}
