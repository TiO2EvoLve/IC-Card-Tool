using System;
using System.Collections.Generic;

namespace D8_Demo.Models;

public sealed record CplcField(string Name, string Value, string Description);

/// <summary>9F7F 的 42 字节正文。保留十六进制原值，包括前导零和未填写的字段。</summary>
public sealed record CplcInfo
{
    private readonly string _body;

    private CplcInfo(string body) => _body = body;

    public static CplcInfo? Parse(string? response)
    {
        const string header = "9F7F2A";
        int end = header.Length + 42 * 2;
        if (response is null || response.Length < end + 4
            || !response.StartsWith(header, StringComparison.OrdinalIgnoreCase))
            return null;

        // 文档示例在声明的正文和 9000 之间多一组 0000，不把它计入最后一个字段。
        if (response.AsSpan(end) is not ("9000" or "00009000")) return null;

        var body = response[header.Length..end];
        foreach (var ch in body)
            if (!char.IsAsciiHexDigit(ch)) return null;

        return new CplcInfo(body.ToUpperInvariant());
    }

    public string ManufacturerCode => _body[..4];

    public string Manufacturer => ManufacturerCode switch
    {
        "0004" => "NXP",
        "0005" => "Infineon",
        "0002" => "ST",
        "000E" => "SAMSUNG",
        "0081" => "华大半导体-华大",
        "0087" => "大唐微电子",
        "008C" => "清华同方微电子",
        "0090" => "复旦微电子",
        "0085" => "华大半导体-华虹",
        "0096" => "国民技术（原 ZTE 集成电路）",
        "009D" => "华翼微电子",
        _ => "未知厂商"
    };

    // 按字节偏移取值。日期只有年份末位，不能据此确定具体年份。
    public IReadOnlyList<CplcField> Fields =>
    [
        new("IC 芯片制造商", ManufacturerCode, Manufacturer),
        new("IC 芯片型号", Read(2), "厂商定义的型号代码"),
        new("操作系统提供商", Read(4), "COS 提供商代码"),
        new("操作系统发布日期", Read(6), "YDDD"),
        new("操作系统版本", Read(8), "COS 版本代码"),
        new("芯片制造日期", Read(10), "YDDD"),
        new("芯片序列号", Read(12, 4), "生产序列号"),
        new("芯片生产批次号", Read(16), "生产批次标识"),
        new("模块封装厂商", Read(18), "封装厂商代码"),
        new("模块封装日期", Read(20), "YDDD"),
        new("卡片制造商", Read(22), "制卡厂商代码"),
        new("芯片嵌入卡基日期", Read(24), "YDDD"),
        new("预个人化厂商", Read(26), "预个人化厂商代码"),
        new("预个人化日期", Read(28), "YDDD"),
        new("预个人化设备标识", Read(30, 4), "预个人化设备编号"),
        new("个人化厂商", Read(34), "个人化厂商代码"),
        new("个人化日期", Read(36), "YDDD"),
        new("个人化设备标识", Read(38, 4), "个人化设备编号")
    ];

    private string Read(int offset, int length = 2) => _body.Substring(offset * 2, length * 2);
}
