using System;
using D8_Demo.Models;
using D8_Demo.Tool;

namespace D8_Demo.Service.Chip;

/// <summary>
/// CPU 卡优先按出厂信息分流。无法读取时先识别华翼，再用复旦流程兜底。
/// </summary>
public sealed class ChipIdentificationService
{
    private readonly Func<string, string?> _send;
    private readonly IChipReader _fmcos;
    private readonly IChipReader _hycos;

    public ChipIdentificationService(CardHelper cardHelper, FmcosChipReader fmcos, HycosChipReader hycos)
        : this(cardHelper.APDU, fmcos, hycos) { }

    internal ChipIdentificationService(Func<string, string?> send, IChipReader fmcos, IChipReader hycos)
    {
        _send = send;
        _fmcos = fmcos;
        _hycos = hycos;
    }

    /// <summary>判定卡片厂商并读取型号 / COS 版本。</summary>
    public ChipInfo Identify(CardSnapshot card)
    {
        var factory = CplcInfo.Parse(_send("80CA9F7F00"));
        if (factory is null)
            return _hycos.TryRead(card) ?? _fmcos.TryRead(card) ?? new ChipInfo(CardVendor.Unknown);

        // 已确认厂商时，即使专用的型号指令失败，也保留厂商和完整出厂信息。
        var info = factory.ManufacturerCode switch
        {
            "0090" => _fmcos.TryRead(card) ?? new ChipInfo(CardVendor.Fmcos),
            "009D" => _hycos.TryRead(card) ?? new ChipInfo(CardVendor.Hycos),
            _ => new ChipInfo(CardVendor.Other)
        };
        return info with { FactoryInfo = factory };
    }
}
