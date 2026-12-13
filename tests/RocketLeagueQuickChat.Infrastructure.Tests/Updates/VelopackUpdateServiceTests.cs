using Microsoft.Extensions.Time.Testing;
using RocketLeagueQuickChat.Application.Updates;
using RocketLeagueQuickChat.Infrastructure.Tests.Support;
using RocketLeagueQuickChat.Infrastructure.Updates;
using Velopack;
using Velopack.Locators;
using Velopack.Sources;

namespace RocketLeagueQuickChat.Infrastructure.Tests.Updates;

/// <summary>Nothing here reaches the network or starts an updater: the copy of the app and the updater are stand-ins.</summary>
public sealed class VelopackUpdateServiceTests : IDisposable
{
    private readonly TempFolder folder = new();
    private readonly FakeTimeProvider time = new();
    private readonly FakeInstall install;
    private readonly FakeManager manager;
    private readonly VelopackUpdateService service;

    public VelopackUpdateServiceTests()
    {
        Directory.CreateDirectory(Path.Combine(folder.Path, "packages"));
        File.WriteAllText(Path.Combine(folder.Path, "Update.exe"), "not a program");
        install = new FakeInstall(folder.Path);
        manager = new FakeManager(install);
        service = new VelopackUpdateService(manager, Path.Combine(folder.Path, "packages"), time);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => folder.Dispose();

    /// <summary>A test never runs the installer's hooks, and a build from source isn't installed.</summary>
    [Fact]
    public async Task A_copy_that_wasnt_installed_cant_update_itself()
    {
        var local = VelopackUpdateService.ForThisProgram("https://github.com/owner/repository", time);

        Assert.False(local.IsSupported);
        Assert.Null(local.ReadyVersion);
        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => local.CheckAndDownloadAsync(Token));
        _ = Assert.Throws<InvalidOperationException>(() => local.InstallAfterExit(UpdateRestart.InTray));
    }

    [Fact]
    public async Task Nothing_is_downloaded_when_there_is_nothing_newer()
    {
        Assert.True(service.IsSupported);

        Assert.Null(await service.CheckAndDownloadAsync(Token));

        Assert.Empty(manager.Downloads);
        Assert.Null(service.ReadyVersion);
    }

    [Fact]
    public async Task A_newer_version_is_downloaded_and_then_waits()
    {
        manager.Found = Package("1.1.0-rc.2");

        Assert.Equal("1.1.0-rc.2", await service.CheckAndDownloadAsync(Token));

        Assert.Equal([manager.Found], manager.Downloads);
        Assert.Equal("1.1.0-rc.2", service.ReadyVersion);
    }

    /// <summary>Velopack deletes every package when a download fails.</summary>
    [Fact]
    public void A_waiting_version_that_has_gone_isnt_reported_any_more()
    {
        install.Waiting = Package("1.1.0");
        Assert.Equal("1.1.0", service.ReadyVersion);

        install.Waiting = null;

        Assert.Null(service.ReadyVersion);
    }

    [Fact]
    public async Task A_check_can_be_cancelled_although_the_library_cant_be()
    {
        manager.Hold = new TaskCompletionSource();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var check = service.CheckAndDownloadAsync(cancellation.Token);

        await cancellation.CancelAsync();

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => check);
    }

    [Theory]
    [InlineData(UpdateRestart.InTray, "--silent apply --package {package} --rootDir {root} --packageDir {packages} -- --tray")]
    [InlineData(UpdateRestart.WithWindow, "apply --package {package} --rootDir {root} --packageDir {packages}")]
    public void The_updater_is_told_how_the_app_comes_back_and_shows_itself_only_to_a_player_who_waits(UpdateRestart restart, string expected)
    {
        var waiting = install.Waiting = Package("1.1.0");
        var package = install.PathOf(waiting);
        var packages = Path.Combine(folder.Path, "packages");

        service.InstallAfterExit(restart);

        var (program, arguments) = Assert.Single(install.Started);
        Assert.Equal(Path.Combine(folder.Path, "Update.exe"), program);
        Assert.Equal(
            expected
                .Replace("{package}", package, StringComparison.Ordinal)
                .Replace("{packages}", packages, StringComparison.Ordinal)
                .Replace("{root}", folder.Path, StringComparison.Ordinal),
            arguments);
    }

    [Theory]
    [InlineData("1.0.0", false)]
    [InlineData("1.1.0-rc.1", true)]
    public void Only_a_pre_release_is_offered_pre_releases(string installed, bool expected) =>
        Assert.Equal(expected, VelopackUpdateService.SourceFor("https://github.com/owner/repository", SemanticVersion.Parse(installed)).Prerelease);

    /// <summary>A published release is only taken back when it does harm.</summary>
    [Fact]
    public async Task A_waiting_version_that_was_taken_back_is_deleted()
    {
        var waiting = install.Waiting = Package("1.1.0");

        Assert.Null(await service.CheckAndDownloadAsync(Token));

        Assert.False(File.Exists(install.PathOf(waiting)));
        Assert.Null(service.ReadyVersion);
    }

    [Fact]
    public async Task A_version_that_was_taken_back_but_cant_be_deleted_still_counts_as_ready()
    {
        var waiting = install.Waiting = Package("1.1.0");
        using var held = File.OpenRead(install.PathOf(waiting));

        Assert.Equal("1.1.0", await service.CheckAndDownloadAsync(Token));
    }

    [Fact]
    public async Task A_check_that_gets_no_answer_fails_after_a_while()
    {
        manager.Hold = new TaskCompletionSource();
        var check = service.CheckAndDownloadAsync(Token);

        time.Advance(VelopackUpdateService.StallLimit);

        _ = await Assert.ThrowsAsync<TimeoutException>(() => check);
    }

    [Fact]
    public async Task A_slow_download_goes_on_as_long_as_something_arrives()
    {
        manager.Found = Package("1.1.0");
        manager.HoldDownload = new TaskCompletionSource();
        var check = service.CheckAndDownloadAsync(Token);
        for (var percent = 3; percent < 30; percent += 3)
        {
            time.Advance(VelopackUpdateService.StallLimit - TimeSpan.FromSeconds(1));
            manager.Progress!(percent);
        }

        Assert.False(check.IsCompleted);

        time.Advance(VelopackUpdateService.StallLimit);

        _ = await Assert.ThrowsAsync<TimeoutException>(() => check);
    }

    [Fact]
    public void Nothing_is_started_when_no_update_waits()
    {
        _ = Assert.Throws<InvalidOperationException>(() => service.InstallAfterExit(UpdateRestart.WithWindow));

        Assert.Empty(install.Started);
    }

    private static VelopackAsset Package(string version) => new()
    {
        PackageId = "RLQC.Tests",
        Version = SemanticVersion.Parse(version),
        FileName = $"RLQC.Tests-{version}-full.nupkg",
    };

    /// <summary>An installed copy of version 1.0.0. Its process id is 0, which leaves out the wait for this process.</summary>
    private sealed class FakeInstall(string root) : TestVelopackLocator(
        "RLQC.Tests", "1.0.0", Path.Combine(root, "packages"), Path.Combine(root, "current"), root, Path.Combine(root, "Update.exe"))
    {
        private readonly Recorder recorder = new();

        /// <summary>The downloaded update. It's there as long as its file is, as in a real install.</summary>
        public VelopackAsset? Waiting
        {
            get => field is not null && File.Exists(PathOf(field)) ? field : null;
            set
            {
                field = value;
                if (value is not null)
                {
                    File.WriteAllText(PathOf(value), "");
                }
            }
        }

        public string PathOf(VelopackAsset package) => Path.Combine(PackagesDir!, package.FileName);

        public List<(string Program, string Arguments)> Started => recorder.Started;

        public override IProcessImpl Process => recorder;

        public override VelopackAsset? GetLatestLocalFullPackage() => Waiting;
    }

    private sealed class FakeManager(FakeInstall install) : UpdateManager(new SimpleWebSource("https://localhost.invalid"), locator: install)
    {
        public VelopackAsset? Found { get; set; }

        public TaskCompletionSource? Hold { get; set; }

        public TaskCompletionSource? HoldDownload { get; set; }

        public Action<int>? Progress { get; private set; }

        public List<VelopackAsset> Downloads { get; } = [];

        public override async Task<UpdateInfo?> CheckForUpdatesAsync()
        {
            await (Hold?.Task ?? Task.CompletedTask);
            return Found is null ? null : new UpdateInfo(Found, isDowngrade: false);
        }

        public override async Task DownloadUpdatesAsync(UpdateInfo updates, Action<int>? progress = null, CancellationToken cancelToken = default)
        {
            Progress = progress;
            await (HoldDownload?.Task ?? Task.CompletedTask).WaitAsync(cancelToken);
            Downloads.Add(updates.TargetFullRelease);
            install.Waiting = updates.TargetFullRelease;
        }
    }

    private sealed class Recorder : IProcessImpl
    {
        public List<(string Program, string Arguments)> Started { get; } = [];

        public string GetCurrentProcessPath() => throw new NotSupportedException();

        public uint GetCurrentProcessId() => 0;

        public void StartProcess(string exePath, IEnumerable<string> args, string workDir, bool showWindow) =>
            Started.Add((exePath, string.Join(' ', args)));

        public void Exit(int exitCode) => throw new NotSupportedException();
    }
}
