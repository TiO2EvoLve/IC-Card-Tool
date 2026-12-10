using System;

namespace D8_Demo.Service.Chip;

/// <summary>
/// 华翼（HYCOS）0A 返回（版本信息）的纯解析规则：只做字符串切片，不涉及指令与设备，可单独验证。
/// 规则与参考实现（CommonTools/读版本工具.cs）一致。
/// </summary>
public static class HycosVersionParser
{
    /// <summary>A7 形态：以 80 开头且长度为 36（含结尾 9000）。</summary>
    public static bool IsA7(string version) =>
        version.Length == 36 && version.StartsWith("80", StringComparison.Ordinal);

    /// <summary>A7 的 COS 版本：第 12 位起的 4 位（样例 800020220511003742415349434A54009000 → 0037）。</summary>
    public static string? A7CosVersion(string version) => Slice(version, 12, 4);

    /// <summary>
    /// A4 系列的 COS 版本：倒数第 8 位起的 4 位；若这 4 位是 0000，则取第 28 位起的 4 位。
    /// </summary>
    public static string? A4CosVersion(string version)
    {
        if (version.Length < 8) return null;
        var tail = version.Substring(version.Length - 8, 4);
        return tail != "0000" ? tail : Slice(version, 28, 4);
    }

    private static string? Slice(string value, int start, int length) =>
        value.Length >= start + length ? value.Substring(start, length) : null;
}
