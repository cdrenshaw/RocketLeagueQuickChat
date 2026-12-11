using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application.Activity;
using RocketLeagueQuickChat.Application.Configuration;
using RocketLeagueQuickChat.Domain.Settings;

namespace RocketLeagueQuickChat.Application.Input;

/// <summary>
/// Keeps the input thread in step with the configuration: the hotkey bindings, the arming inputs and the game detection
/// settings, each pushed only when it changes. A key another app holds is recorded in the activity feed once per binding,
/// until the bindings change.
/// </summary>
public sealed class InputConfigurationSync(
    ActiveConfiguration configuration,
    IHotkeySource hotkeys,
    IForegroundMonitor foreground,
    ActivityFeed activity,
    ILogger<InputConfigurationSync> logger) : IDisposable
{
    private readonly Lock gate = new();
    private readonly HashSet<HotkeyBinding> reported = [];
    private IReadOnlyList<HotkeyBinding>? pushedBindings;
    private ArmingInputs? pushedInputs;
    private GameDetection? pushedDetection;
    private int started;
    private int disposed;

    /// <summary>
    /// Pushes the current configuration, then follows every change and registration failure. Subscribes first, then reads
    /// <see cref="ActiveConfiguration.Current"/> under the lock, so a snapshot published meanwhile is never missed and an
    /// older one is never pushed over it; one pushed twice is pushed once. Idempotent.
    /// </summary>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        if (Interlocked.Exchange(ref started, 1) != 0)
        {
            return;
        }

        configuration.Changed += OnConfigurationChanged;
        hotkeys.RegistrationFailed += OnRegistrationFailed;

        // Current is set before Changed is raised, and publishes are serialized, so the snapshot read here under the lock
        // is at least as new as any pushed before it, and a handler waiting on the lock carries one at least as new again.
        lock (gate)
        {
            PushLocked(configuration.Current);
        }
    }

    /// <summary>Stops pushing and recording. Idempotent.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
        {
            return;
        }

        configuration.Changed -= OnConfigurationChanged;
        hotkeys.RegistrationFailed -= OnRegistrationFailed;
    }

    /// <summary>The publishing thread, with the update gate held: only enqueues.</summary>
    private void OnConfigurationChanged(object? sender, ConfigurationSnapshot snapshot)
    {
        lock (gate)
        {
            PushLocked(snapshot);
        }
    }

    /// <summary>With the lock held.</summary>
    private void PushLocked(ConfigurationSnapshot snapshot)
    {
        if (Volatile.Read(ref disposed) != 0)
        {
            return;
        }

        var bindings = HotkeyPlan.BindingsFor(snapshot.Chats);
        if (pushedBindings is null || !pushedBindings.SequenceEqual(bindings))
        {
            pushedBindings = bindings;
            reported.Clear();
            hotkeys.SetBindings(bindings);
            var count = bindings.Count;
            InputLog.BindingsPushed(logger, count);
        }

        var inputs = ArmingInputs.From(snapshot.Settings);
        if (pushedInputs != inputs)
        {
            pushedInputs = inputs;
            hotkeys.SetArmingInputs(inputs);
            var isEnabled = inputs.IsEnabled;
            var disclosureAccepted = inputs.DisclosureAccepted;
            var onlyWhenGameFocused = inputs.OnlyWhenGameFocused;
            InputLog.ArmingInputsPushed(logger, isEnabled, disclosureAccepted, onlyWhenGameFocused);
        }

        var detection = snapshot.Settings.GameDetection;
        if (pushedDetection != detection)
        {
            pushedDetection = detection;
            foreground.SetGameDetection(detection);
            InputLog.GameDetectionPushed(logger);
        }
    }

    /// <summary>
    /// The input thread. Recorded once per binding until the bindings change. A failure for a quick chat that has since
    /// gone is logged but not recorded: the next push drops its binding.
    /// </summary>
    private void OnRegistrationFailed(object? sender, RegistrationFailure failure)
    {
        lock (gate)
        {
            if (Volatile.Read(ref disposed) != 0 || !reported.Add(failure.Binding))
            {
                return;
            }
        }

        var chord = failure.Binding.Chord;
        var chatId = failure.Binding.ChatId;
        var errorCode = failure.ErrorCode;
        if (configuration.Current.Chats.Find(chatId) is { } chat)
        {
            _ = activity.Record(ActivityKind.Warning, ActivityText.KeyInUse(chord, chat.Label));
        }

        InputLog.KeyInUse(logger, chord, chatId, errorCode);
    }
}
