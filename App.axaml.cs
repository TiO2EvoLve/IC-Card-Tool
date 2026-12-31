using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using D8_Demo.Service;
using D8_Demo.Service.Chip;
using D8_Demo.Tool;
using D8_Demo.ViewModels;
using D8_Demo.Views;

namespace D8_Demo;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var settings = new SettingsManage();
            var reader = new CardHelper();
            var content = new ContentViewModel(reader, settings, new Mdb());
            var identification = new ChipIdentificationService(reader, new FmcosChipReader(reader), new HycosChipReader(reader));
            var fmcosResult = new FmcosResultViewModel(reader, new CardErrorService(), content);
            var cardCheck = new CardCheckViewModel(reader, content, settings, identification, fmcosResult, new HycosResultViewModel());
            var m1 = new M1ReadViewModel(reader, content, new LoadM1KeyViewModel(reader, content));

            desktop.MainWindow = new MainWindow
            {
                DataContext = new MainWindowViewModel(new MenuViewModel(content), content,
                    new SettingsViewModel(settings), cardCheck, m1)
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
