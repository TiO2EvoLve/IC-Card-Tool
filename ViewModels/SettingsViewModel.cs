using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D8_Demo.Models;
using D8_Demo.Tool;

namespace D8_Demo.ViewModels;

public partial class SettingsViewModel : ViewModelBase
{
    [ObservableProperty] private int sleepTime;
    [ObservableProperty] private bool sound;

    private readonly SettingsManage _settingsManage;
    private readonly AppSettings Settings;

    public SettingsViewModel(SettingsManage settingsManage)
    {
        _settingsManage = settingsManage;
        Settings = settingsManage.Settings;
        SleepTime = Settings.SleepTime;
        Sound = Settings.Sound;
    }

    [RelayCommand]
    private void Save()
    {
        Settings.SleepTime = SleepTime;
        Settings.Sound = Sound;
        _settingsManage.Save();
    }

    [RelayCommand]
    private void Reset()
    {
        Settings.Reset();
        SleepTime = Settings.SleepTime;
        Sound = Settings.Sound;
        Save();
    }
}
