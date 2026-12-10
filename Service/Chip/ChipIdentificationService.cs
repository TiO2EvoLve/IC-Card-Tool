using System.Collections.Generic;
using D8_Demo.Models;

namespace D8_Demo.Service.Chip;

/// <summary>
/// 厂商判定编排：按顺序询问每个厂商判定器，谁先认出就是谁。
/// 顺序即优先级：华翼先探测（发 000A000000，不通即视为非华翼），复旦最后兜底。
/// 本类不含任何指令，厂商之间的差异全部封装在各自的 IChipReader 里。
/// </summary>
public sealed class ChipIdentificationService
{
    private readonly IReadOnlyList<IChipReader> _readers;

    public ChipIdentificationService(FmcosChipReader fmcos, HycosChipReader hycos)
    {
        _readers = [hycos, fmcos];
    }

    /// <summary>判定卡片厂商并读取型号 / COS 版本。</summary>
    public ChipInfo Identify(CardSnapshot card)
    {
        foreach (var reader in _readers)
        {
            var info = reader.TryRead(card);
            if (info != null) return info;
        }

        return new ChipInfo(CardVendor.Unknown);
    }
}
