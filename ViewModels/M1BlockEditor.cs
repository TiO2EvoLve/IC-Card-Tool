using System;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace D8_Demo.ViewModels;

public partial class M1BlockEditor : ViewModelBase
{
    public M1ByteEditor[] Bytes { get; }
    public bool HasData { get; }
    public bool IsTrailer { get; }
    public string KeyHint { get; }
    private bool _updating;
    private string _wholeText = "";

    [ObservableProperty] private string status = "";
    [ObservableProperty] private bool canWrite;
    [ObservableProperty] private bool hasChanges;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasMessage))]
    private string message = "";
    public bool HasMessage => Message.Length > 0;

    public M1BlockEditor(string data = "", bool trailer = false, bool usedKeyA = true, string? verifiedKey = null)
    {
        HasData = data.Length == 32 && data.All(Uri.IsHexDigit);
        IsTrailer = HasData && trailer;
        KeyHint = usedKeyA ? "仅预填已验证的 Key A" : "仅预填已验证的 Key B";
        Bytes = new M1ByteEditor[16];
        for (int i = 0; i < Bytes.Length; i++)
        {
            var value = HasData ? data.Substring(i * 2, 2).ToUpperInvariant() : "";
            // 密钥区域的读回值可能是占位数据，只使用本次读卡实际验证过的密钥。
            if (IsTrailer && (i < 6 || i >= 10))
            {
                var offset = i < 6 ? i : i - 10;
                value = (i < 6) == usedKeyA && verifiedKey is { Length: 12 }
                    ? verifiedKey.Substring(offset * 2, 2).ToUpperInvariant() : "";
            }
            Bytes[i] = new M1ByteEditor(this, i, value);
        }
        Refresh();
    }

    public string WholeText
    {
        get => _wholeText;
        set
        {
            var text = (value ?? "").ToUpperInvariant();
            if (_updating || text == _wholeText || text.Length > 32 ||
                text.Any(c => c != '?' && !Uri.IsHexDigit(c))) return;

            _updating = true;
            for (int i = 0; i < Bytes.Length; i++)
            {
                int start = i * 2;
                Bytes[i].Text = start >= text.Length ? "" :
                    text.Substring(start, Math.Min(2, text.Length - start)).Replace("?", "");
            }
            _updating = false;
            Refresh(text);
        }
    }

    // 空位用问号保留位置，切换模式时不把后面的字节向前挪。
    internal void Refresh(string? whole = null)
    {
        if (_updating) return;
        Message = "";
        var text = whole ?? string.Concat(Bytes.Select(b => b.Text.PadRight(2, '?')));
        SetProperty(ref _wholeText, text, nameof(WholeText));
        var filled = Bytes.Count(b => !b.Incomplete);
        var changed = Bytes.Count(b => b.Changed);
        Status = $"{filled}/16 字节 · 已改 {changed}";
        HasChanges = changed != 0;
        CanWrite = HasData && filled == 16 && text.Length == 32 && text.All(Uri.IsHexDigit);
    }

    internal void ApplyPreset(string? preset)
    {
        if (preset is "0" or "1" or "F") FillBlock(preset);
        else if (preset is "A0" or "A1" or "AF") FillKeyA(preset[1..]);
        else if (preset is "B0" or "B1" or "BF") FillKeyB(preset[1..]);
    }

    [RelayCommand]
    private void FillBlock(string digit)
    {
        if (HasData && !IsTrailer) WholeText = new string(digit[0], 32);
    }

    [RelayCommand]
    private void FillKeyA(string digit) => FillKey(0, digit);

    [RelayCommand]
    private void FillKeyB(string digit) => FillKey(10, digit);

    private void FillKey(int start, string digit)
    {
        if (!IsTrailer) return;
        var value = new string(digit[0], 2);
        _updating = true;
        for (int i = start; i < start + 6; i++) Bytes[i].Text = value;
        _updating = false;
        Refresh();
    }

    [RelayCommand]
    private void Restore()
    {
        _updating = true;
        foreach (var item in Bytes) item.Text = item.Original;
        _updating = false;
        Refresh();
    }
}

public class M1ByteEditor : ViewModelBase
{
    private readonly M1BlockEditor _editor;
    private string _text;
    public string Original { get; }
    public int Index { get; }
    public string Label => Index.ToString("00");
    public bool KeyA => _editor.IsTrailer && Index < 6;
    public bool Control => _editor.IsTrailer && Index is >= 6 and < 10;
    public bool KeyB => _editor.IsTrailer && Index >= 10;
    public bool GroupStart => _editor.IsTrailer ? Index is 6 or 10 : Index is 4 or 8 or 12;
    public bool Changed => Text != Original;
    public bool Incomplete => Text.Length != 2;

    public M1ByteEditor(M1BlockEditor editor, int index, string original)
    {
        _editor = editor;
        Index = index;
        _text = Original = original;
    }

    public string Text
    {
        get => _text;
        set
        {
            var text = (value ?? "").ToUpperInvariant();
            if (text.Length > 2 || !text.All(Uri.IsHexDigit) || !SetProperty(ref _text, text)) return;
            OnPropertyChanged(nameof(Changed));
            OnPropertyChanged(nameof(Incomplete));
            _editor.Refresh();
        }
    }
}
