using System;
using System.Collections.Generic;
using D8_Demo.Models;
using D8_Demo.Tool;

namespace D8_Demo.Service.Chip;

/// <summary>
/// 复旦（FMCOS）芯片判定。
/// 出厂信息确认复旦，或出厂信息不可用且华翼未识别时执行。
/// 选临时目录 → 80CA00F10A 读芯片信息，9000 则在型号表里匹配 FM1280 系列，
/// 否则按 ATQA / ATS 推断 FM1208 系列。
/// </summary>
public sealed class FmcosChipReader(CardHelper cardHelper) : IChipReader
{
    private const string SelectTemporaryMf = "00A404000C54656D706F726172792E4D46";
    private const string ReadChipInfo = "80CA00F10A";
    private const string NoResponse = "该芯片类型无返回值";

    /// <summary>响应片段 → 芯片型号。</summary>
    private static readonly IReadOnlyDictionary<string, string> ChipModels =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["331A1"] = "FM1280-331-A1", ["334A1"] = "FM1280-334-A1", ["169A3"] = "FM1280-169-A3",
            ["331E1"] = "FM1280-331-E1", ["169C1"] = "FM1280-169-C1", ["2164"] = "FM1280-2164",
            ["2165"] = "FM1280-2165", ["165C1"] = "FM1280-165-C1", ["102A1"] = "FM1280-102-A1",
            ["137C3"] = "FM1280-137-C3", ["160110A1"] = "FM1216-110-A1", ["160109A1"] = "FM1216-109-A1",
            ["165A1"] = "FM1280-165-A1-02",["118A1"] = "FM1280-118-A1"
        };

    public CardVendor Vendor => CardVendor.Fmcos;

    public ChipInfo? TryRead(CardSnapshot card)
    {
        cardHelper.APDU(SelectTemporaryMf);
        var response = cardHelper.APDU(ReadChipInfo);

        // 兜底时不能把无响应当成确认复旦，否则可能触发外部认证。
        if (string.IsNullOrEmpty(response)) return null;

        return response.EndsWith("9000", StringComparison.Ordinal)
            ? new ChipInfo(Vendor) { Model = ResolveFm1280(response), RawResponse = response }
            : new ChipInfo(Vendor) { Model = ResolveFm1208(card.Atqa, card.Ats), RawResponse = NoResponse };
    }

    /// <summary>FM1280 系列：按响应里的型号片段匹配。</summary>
    private static string ResolveFm1280(string response)
    {
        foreach (var entry in ChipModels)
        {
            if (response.Contains(entry.Key, StringComparison.OrdinalIgnoreCase)) return entry.Value;
        }

        return "未知型号芯片";
    }

    /// <summary>FM1208 系列：按 ATQA 与 ATS 尾部的 8 字节推断。</summary>
    private static string ResolveFm1208(string atqa, string ats)
    {
        if (string.IsNullOrEmpty(ats) || ats.Length < 16) return "无法解析 ATS";
        var isZero = ats.Substring(ats.Length - 16, 8) == "00000000";
        return atqa switch
        {
            "8" => isZero ? "FM1208-09或FM1216-109" : "FM1208-59或FM1208-73或FM1216-143",
            "4" => isZero ? "FM1208-10或FM1216-110" : "FM1208-76",
            _ => "未知 FM1208 特征"
        };
    }
}
