using System;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D8_Demo.Tool;

namespace D8_Demo.ViewModels;

public partial class LoadM1KeyViewModel(CardHelper cardHelper, ContentViewModel contentViewModel) : ViewModelBase
{
    private byte _mode;
    [ObservableProperty] private KeyItem[] keyList = [];
    [ObservableProperty] private string error = "";

    public void Prepare(byte mode, string[] keys)
    {
        _mode = mode;
        Error = "";
        KeyList = keys.Select((key, index) => new KeyItem(index, key ?? "FFFFFFFFFFFF")).ToArray();
    }

    [RelayCommand]
    private void FillAll(string digit)
    {
        foreach (var item in KeyList) item.Fill(digit);
        Error = "";
    }

    public string[]? LoadKeys()
    {
        var keys = new string[KeyList.Length];
        foreach (var item in KeyList)
        {
            var key = item.Value?.Trim();
            if (key is not { Length: 12 } || !key.All(Uri.IsHexDigit))
            {
                Error = $"扇区 {item.Index} 的密码须为 12 位十六进制字符（0–9、A–F）。";
                return null;
            }
            keys[item.Index] = key.ToUpperInvariant();
        }

        if (!cardHelper.isConnected)
        {
            Error = "请先打开读卡器端口。";
            return null;
        }

        for (var i = 0; i < keys.Length; i++)
        {
            if (cardHelper.LoadKey(i, keys[i], _mode)) continue;
            Error = $"扇区 {i} 装载失败，请检查读卡器后重试。";
            contentViewModel.AddLog(Error);
            return null;
        }

        contentViewModel.AddLog($"已装载 {keys.Length} 个扇区的 {(_mode == 0 ? "A" : "B")} 密码");
        return keys;
    }
}

public partial class KeyItem(int index, string initialValue) : ViewModelBase
{
    public int Index { get; } = index;
    [ObservableProperty] private string value = initialValue;

    [RelayCommand]
    public void Fill(string digit) => Value = new string(digit[0], 12);
}
