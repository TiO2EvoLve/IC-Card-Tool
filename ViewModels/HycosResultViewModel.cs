using D8_Demo.Models;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace D8_Demo.ViewModels;

/// <summary>
/// 华翼（HYCOS）结果面板。只做展示，判定与握手全部在 <see cref="Service.Chip.HycosChipReader"/> 里。
/// </summary>
public partial class HycosResultViewModel : ReactiveObject
{
    /// <summary>COS 版本：0A 返回里的 4 位码，如 0037。</summary>
    [Reactive] private string _cosVersion = string.Empty;

    /// <summary>000A000000 的原始返回。</summary>
    [Reactive] private string _versionResponse = string.Empty;

    public void Apply(ChipInfo info)
    {
        CosVersion = info.CosVersion ?? "未知";
        VersionResponse = info.RawResponse ?? string.Empty;
    }

    public void Clear()
    {
        CosVersion = VersionResponse = string.Empty;
    }
}
