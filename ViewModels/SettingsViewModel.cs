using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using D8_Demo.Models;
using D8_Demo.Tool;
using D8_Demo.Views;

namespace D8_Demo.ViewModels;

public partial class SettingsViewModel : ViewModelBase
{
    [ObservableProperty] private int sleepTime;
    [ObservableProperty] private bool sound;
    [ObservableProperty] private BackgroundTheme? selectedBackgroundTheme;

    public IReadOnlyList<BackgroundTheme> BackgroundThemes => BackgroundTheme.Options;

    private readonly SettingsManage _settingsManage;
    private readonly AppSettings Settings;

    public SettingsViewModel(SettingsManage settingsManage)
    {
        _settingsManage = settingsManage;
        Settings = settingsManage.Settings;
        SleepTime = Settings.SleepTime;
        Sound = Settings.Sound;
        SelectedBackgroundTheme = BackgroundThemes.FirstOrDefault(theme => theme.Id == Settings.BackgroundThemeId)
                                  ?? BackgroundTheme.Default;
    }

    partial void OnSelectedBackgroundThemeChanged(BackgroundTheme? value) => value?.Apply();

    [RelayCommand]
    private void Save()
    {
        Settings.SleepTime = SleepTime;
        Settings.Sound = Sound;
        Settings.BackgroundThemeId = (SelectedBackgroundTheme ?? BackgroundTheme.Default).Id;
        _settingsManage.Save();
    }

    [RelayCommand]
    private void Reset()
    {
        Settings.Reset();
        SleepTime = Settings.SleepTime;
        Sound = Settings.Sound;
        SelectedBackgroundTheme = BackgroundTheme.Default;
        Save();
    }
}
