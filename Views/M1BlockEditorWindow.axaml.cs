using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D8_Demo.ViewModels;

namespace D8_Demo.Views;

public partial class M1BlockEditorWindow : Window
{
    public M1BlockEditorWindow()
    {
        InitializeComponent();
        AddHandler(TextInputEvent, OnHexInput, RoutingStrategies.Tunnel);
        ByteInputs.AddHandler(PointerReleasedEvent, OnByteClick, RoutingStrategies.Bubble, true);
    }

    private void CancelEdit(object? sender, RoutedEventArgs e) => Close();

    private void SelectByte(object? sender, FocusChangedEventArgs e)
    {
        if (sender is TextBox box) box.SelectAll();
    }

    private void OnByteClick(object? sender, PointerReleasedEventArgs e)
    {
        if (e.Source is Visual visual)
            visual.GetSelfAndVisualAncestors().OfType<TextBox>().FirstOrDefault()?.SelectAll();
    }

    private void OnHexInput(object? sender, TextInputEventArgs e)
    {
        if (e.Source is not TextBox box || !box.Classes.Contains("hex")) return;
        e.Handled = true;
        if (string.IsNullOrEmpty(e.Text) || !e.Text.All(Uri.IsHexDigit)) return;
        InsertHex(box, e.Text.ToUpperInvariant());
    }

    private void InsertHex(TextBox box, string text)
    {
        var current = box.Text ?? "";
        int start = Math.Min(box.SelectionStart, box.SelectionEnd);
        int end = Math.Max(box.SelectionStart, box.SelectionEnd);
        if (start == end && start < current.Length && current[start] == '?')
            end = Math.Min(start + text.Length, current.Length);

        var result = current[..start] + text + current[end..];
        if (result.Length > box.MaxLength) return;
        box.SetCurrentValue(TextBox.TextProperty, result);
        box.CaretIndex = start + text.Length;
        box.ClearSelection();

        if (box.DataContext is not M1ByteEditor item || result.Length != 2 || item.Index == 15) return;
        Dispatcher.UIThread.Post(() =>
        {
            if (!box.IsFocused || box.DataContext != item) return;
            var next = ByteInputs.GetVisualDescendants().OfType<TextBox>()
                .FirstOrDefault(b => b.DataContext is M1ByteEditor cell && cell.Index == item.Index + 1);
            next?.Focus();
        });
    }

    private async void CopyBlock(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not M1ReadViewModel vm || !vm.Editor.CanWrite) return;
        var editor = vm.Editor;
        try
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard == null) throw new InvalidOperationException();
            await clipboard.SetTextAsync(editor.WholeText);
            editor.Message = "";
        }
        catch (Exception)
        {
            editor.Message = "无法复制，请检查剪贴板。";
        }
    }

    private async void PasteBlock(object? sender, RoutedEventArgs e) => await PasteAsync(null);

    private async void PasteHex(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        await PasteAsync(sender as TextBox);
    }

    private async Task PasteAsync(TextBox? box)
    {
        if (DataContext is not M1ReadViewModel vm || !vm.Editor.HasData) return;
        var editor = vm.Editor;
        string? value;
        try
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard == null) throw new InvalidOperationException();
            value = await clipboard.TryGetTextAsync();
        }
        catch (Exception)
        {
            editor.Message = "无法读取剪贴板。";
            return;
        }

        if (editor != vm.Editor) return;
        var text = string.Concat((value ?? "").Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();
        if (text.Length is > 0 and <= 32 && text.All(Uri.IsHexDigit))
        {
            if (text.Length == 32)
            {
                editor.WholeText = text;
                editor.Message = "";
                return;
            }
            if (box != null && text.Length <= box.MaxLength)
            {
                InsertHex(box, text);
                return;
            }
        }

        editor.Message = "请粘贴 32 位十六进制数据，可包含空格和换行。";
    }
}
