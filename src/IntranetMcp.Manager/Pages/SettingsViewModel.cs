using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IntranetMcp.Core;
using IntranetMcp.Core.Autostart;
using IntranetMcp.Core.Configuration;
using IntranetMcp.Manager.Hosting;
using IntranetMcp.Manager.Shell;

namespace IntranetMcp.Manager.Pages;

/// <summary>Settings page: log retention, query strings, autostart, folders.</summary>
internal sealed partial class SettingsViewModel(SettingsStore settings, AutostartManager autostart, ManagerEnvironment environment, AppPaths paths)
    : ObservableObject, IPage
{
    [ObservableProperty]
    public partial int LogRetentionDays { get; set; }

    [ObservableProperty]
    public partial bool KeepQueryStrings { get; set; }

    [ObservableProperty]
    public partial string Message { get; set; } = string.Empty;

    public bool StartWithWindows
    {
        get => autostart.GetState(environment.ExecutablePath) == AutostartState.On;
        set
        {
            if (value)
            {
                autostart.Enable(environment.ExecutablePath);
            }
            else
            {
                autostart.Disable();
            }

            OnPropertyChanged();
        }
    }

    public bool AutostartElsewhere => autostart.GetState(environment.ExecutablePath) == AutostartState.OtherLocation;

    public string DataFolder => paths.DataDirectory;

    public string ProgramFolder => environment.Directory;

    public void OnShown()
    {
        var s = settings.Current;
        LogRetentionDays = s.LogRetentionDays;
        KeepQueryStrings = s.KeepQueryStrings;
        OnPropertyChanged(nameof(StartWithWindows));
        OnPropertyChanged(nameof(AutostartElsewhere));
    }

    [RelayCommand]
    private void Save()
    {
        settings.Update(s =>
        {
            s.LogRetentionDays = LogRetentionDays;
            s.KeepQueryStrings = KeepQueryStrings;
        });
        OnShown();
        Message = "Saved.";
    }

    [RelayCommand]
    private void OpenDataFolder() => PageSupport.Open(paths.DataDirectory);

    [RelayCommand]
    private void OpenLogFolder() => PageSupport.Open(paths.LogDirectory);
}
