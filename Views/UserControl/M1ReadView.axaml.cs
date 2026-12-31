using System;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using D8_Demo.ViewModels;
using MsBox.Avalonia;

namespace D8_Demo.Views.UserControl;

public partial class M1ReadView : Avalonia.Controls.UserControl
{
    public M1ReadView()
    {
        InitializeComponent();
    }

    private void SelectMenuBlock(object? sender, RoutedEventArgs e)
    {
        if (sender is ContextMenu { DataContext: BlockCellViewModel block })
            block.SelectCommand.Execute(null);
    }

    private async void CopyRawBlock(object? sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { DataContext: BlockCellViewModel block } || !block.HasData) return;
        try
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard == null) throw new InvalidOperationException();
            await clipboard.SetTextAsync(block.Data);
        }
        catch (Exception)
        {
            await MessageBoxManager.GetMessageBoxStandard("提示", "无法复制，请检查剪贴板。").ShowAsync();
        }
    }
}
