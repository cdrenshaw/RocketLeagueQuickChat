using System.Windows;
using System.Windows.Threading;
using RocketLeagueQuickChat.UI.Shell;
using Wpf.Ui.Appearance;

namespace RocketLeagueQuickChat.UI.Tests.Support;

/// <summary>
/// The app with all its resources, on a UI thread of its own. WPF allows one in a process, so every test shares it, and they
/// run one at a time: the theme is the whole app's.
/// </summary>
internal static class WpfApp
{
    public const string Collection = "WPF";

    private static readonly Lazy<Dispatcher> Ui = new(Start);

    public static Task RunAsync(Func<Task> test) => Ui.Value.InvokeAsync(test).Task.Unwrap();

    /// <summary>On the UI thread.</summary>
    public static void Use(ApplicationTheme theme)
    {
        ApplicationThemeManager.Apply(theme);
        AppTheme.UseReadableBrushes(System.Windows.Application.Current.Resources, theme == ApplicationTheme.HighContrast);
    }

    private static Dispatcher Start()
    {
        var started = new TaskCompletionSource<Dispatcher>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                // As in the real app: closing the last window doesn't end it.
                new App { ShutdownMode = ShutdownMode.OnExplicitShutdown }.InitializeComponent();
                started.SetResult(Dispatcher.CurrentDispatcher);
            }
            catch (Exception exception)
            {
                started.SetException(exception);
                return;
            }

            Dispatcher.Run();
        })
        {
            IsBackground = true,
            Name = "WPF tests",
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return started.Task.GetAwaiter().GetResult();
    }
}

[CollectionDefinition(WpfApp.Collection)]
public sealed class WpfGroup;
