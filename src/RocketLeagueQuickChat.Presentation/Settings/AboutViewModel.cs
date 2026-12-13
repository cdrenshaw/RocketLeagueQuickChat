using CommunityToolkit.Mvvm.Input;
using RocketLeagueQuickChat.Presentation.Common;
using RocketLeagueQuickChat.Presentation.Shell;

namespace RocketLeagueQuickChat.Presentation.Settings;

/// <summary>What this app is, who it isn't from, and where its files are.</summary>
public sealed partial class AboutViewModel(AppInfo app, IShellLauncher launcher, ServiceCalls calls)
{
    public string Name { get; } = StatusText.AppName;

    public string Version { get; } = $"Version {app.Version}";

    /// <summary>What the first-run notice says, to read again.</summary>
    public IReadOnlyList<DisclosureSection> Sections { get; } = DisclosureText.Sections;

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task OpenRepositoryAsync() => OpenAsync(app.RepositoryUrl);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task OpenLicenseAsync() => OpenAsync(app.LicenseFile);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task OpenNoticesAsync() => OpenAsync(app.NoticesFile);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task OpenDataFolderAsync() => OpenAsync(app.DataFolder);

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task OpenLogsFolderAsync() => OpenAsync(app.LogsFolder);

    private async Task OpenAsync(string target) => _ = await calls.TryAsync(() => launcher.OpenAsync(target));
}
