namespace D8_Demo.Models;

/// <summary>
/// 卡片芯片厂商（以各自的 COS 命名）：FMCOS = 复旦，HYCOS = 华翼。
/// </summary>
public enum CardVendor
{
    /// <summary>未能识别厂商。</summary>
    Unknown,

    /// <summary>复旦（FMCOS，FM 系列芯片）。</summary>
    Fmcos,

    /// <summary>华翼（HYCOS，A4 / A7 系列芯片）。</summary>
    Hycos,

    /// <summary>已读到有效的出厂信息，但没有对应的小号判定流程。</summary>
    Other
}
