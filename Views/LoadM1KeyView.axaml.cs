using Avalonia.Controls;
using Avalonia.Interactivity;
using D8_Demo.ViewModels;

namespace D8_Demo.Views;

public partial class LoadM1KeyView : Window
{
    private readonly LoadM1KeyViewModel _viewModel;

    public LoadM1KeyView(LoadM1KeyViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    public void Prepare(byte mode, string[] keys)
    {
        Title = $"装载 M1 扇区密码（{(mode == 0 ? "A" : "B")} 密码）";
        _viewModel.Prepare(mode, keys);
    }

    private void OnLoadKeys(object? sender, RoutedEventArgs e)
    {
        var keys = _viewModel.LoadKeys();
        if (keys != null) Close(keys);
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();
}
