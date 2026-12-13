using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using RocketLeagueQuickChat.Application;
using RocketLeagueQuickChat.Application.Input;
using RocketLeagueQuickChat.Application.Typing;
using RocketLeagueQuickChat.Domain.Keys;
using RocketLeagueQuickChat.Domain.Settings;
using RocketLeagueQuickChat.Infrastructure.Windows.Typing;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Accessibility;
using Windows.Win32.UI.WindowsAndMessaging;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Input;

/// <summary>
/// The input thread: it owns every hotkey, follows the window in front, and runs everything asked of it in call order.
/// <para>
/// Other threads only queue commands, under one lock, and post one message to wake the thread. All hotkey and window
/// state belongs to the input thread, which changes it and raises every event with no lock held, so a handler may call
/// straight back in. <see cref="Status"/>, <see cref="Current"/> and <see cref="LastOtherWindow"/> are immutable objects,
/// replaced whole.
/// </para>
/// <para>
/// Windows puts a press ahead of everything else in the queue, so one may be handled before commands that were queued
/// earlier. It then follows the settings as they were, as if the player had pressed a moment sooner.
/// </para>
/// <para>The host calls <see cref="Start"/> and <see cref="Stop"/> one after the other, never at the same time.</para>
/// </summary>
public sealed class InputMessageLoop : IHotkeySource, IForegroundMonitor, IDisposable
{
    /// <summary>"There are commands, or the window in front moved." It carries nothing: the queue and the flag do.</summary>
    private const uint WakeMessage = PInvoke.WM_APP + 1;

    private const nuint TickTimer = 1;
    private const uint TickMilliseconds = 1000;

    /// <summary>The tick while a hotkey's key is down, so its next press counts as soon as it's let go.</summary>
    private const uint ReleaseTickMilliseconds = 20;

    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(2);

    /// <summary>
    /// The loop whose thread this is. Windows delivers a WinEvent on the thread that asked for it, so the callback finds
    /// its loop here, with no handle to keep alive.
    /// </summary>
    [ThreadStatic]
    private static InputMessageLoop? onThisThread;

    private readonly ILogger<InputMessageLoop> logger;
    private readonly TimeProvider time;
    private readonly GameWindowClassifier classifier;
    private readonly HotkeyTable hotkeys;
    private readonly Func<bool> readCapsLock;
    private readonly bool followWindowEvents;
    private readonly TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Thread? thread;

    // Guarded by gate.
    private readonly Lock gate = new();
    private readonly Queue<Action> commands = new();
    private Phase phase = Phase.NotStarted;
    private HWND window;
    private bool wakePosted;

    // Written by the input thread, read by any.
    private volatile HotkeyStatus status = HotkeyStatus.Initial;
    private volatile ForegroundWindow current = ForegroundWindow.None;
    private volatile ForegroundWindow lastOther = ForegroundWindow.None;

    // The input thread only.
    private GameDetection detection = GameDetection.Default;
    private bool foregroundMoved;
    private bool leftTheFront;
    private bool waitingForRelease;
    private bool stopping;

    public InputMessageLoop(TimeProvider time, ILogger<InputMessageLoop> logger)
        : this(time, logger, new Win32HotkeyRegistrar(), new Win32WindowReader(), new ToolhelpProcessDirectory(), new Win32KeyboardState(), ReadCapsLock, followWindowEvents: true)
    {
    }

    /// <summary>For tests, which follow no window events: those would tell them about the real desktop.</summary>
    internal InputMessageLoop(
        TimeProvider time,
        ILogger<InputMessageLoop> logger,
        IHotkeyRegistrar registrar,
        IWindowReader windows,
        IProcessDirectory processes,
        IKeyboardState keyboard,
        Func<bool> readCapsLock,
        bool followWindowEvents)
    {
        this.time = time;
        this.logger = logger;
        this.readCapsLock = readCapsLock;
        this.followWindowEvents = followWindowEvents;
        classifier = new GameWindowClassifier(windows, processes);
        hotkeys = new HotkeyTable(registrar, keyboard, logger);
    }

    public event EventHandler<HotkeyPress>? Pressed;

    public event EventHandler<RegistrationFailure>? RegistrationFailed;

    public event EventHandler<HotkeyStatus>? StatusChanged;

    public event EventHandler<ForegroundWindow>? Changed;

    private enum Phase
    {
        /// <summary>Commands are kept, and run when the thread starts.</summary>
        NotStarted,
        Running,

        /// <summary>Nothing is registered, and nothing more is queued.</summary>
        Stopped,
    }

    public HotkeyStatus Status => status;

    public ForegroundWindow Current => current;

    public ForegroundWindow LastOtherWindow => lastOther;

    /// <summary>The message-only window, so tests can post what Windows would. 0 unless running.</summary>
    internal nint Window
    {
        get
        {
            lock (gate)
            {
                return window;
            }
        }
    }

    /// <summary>
    /// Starts the thread. Returns once its window exists, everything queued so far has been applied and the window in front
    /// is known. Throws <see cref="Win32Exception"/> when Windows won't create the window. Once only.
    /// </summary>
    public void Start()
    {
        if (thread is not null)
        {
            throw new InvalidOperationException("The input thread has already been started.");
        }

        // MTA, the default: nothing here needs COM, and an MTA wait never pumps messages.
        thread = new Thread(Run)
        {
            Name = "RLQC.Input",
            IsBackground = true,
            Priority = ThreadPriority.AboveNormal,
        };
        thread.Start();
        ready.Task.GetAwaiter().GetResult();
    }

    /// <summary>
    /// Runs the commands queued so far, unregisters every hotkey and ends the thread, waiting up to two seconds for it.
    /// Raises no <see cref="StatusChanged"/> for the keys it lets go. Idempotent; does nothing before <see cref="Start"/>.
    /// </summary>
    public void Stop()
    {
        if (thread is null)
        {
            return;
        }

        _ = Post(() => stopping = true);

        // An event handler that stops the app runs on the thread that has to end, which ends once the handler returns.
        if (thread != Thread.CurrentThread && !thread.Join(StopTimeout))
        {
            var timeoutMs = StopTimeout.TotalMilliseconds;
            InputLoopLog.StopTimedOut(logger, timeoutMs);
        }
    }

    /// <summary>The same as <see cref="Stop"/>.</summary>
    public void Dispose() => Stop();

    public void SetBindings(IReadOnlyList<HotkeyBinding> bindings)
    {
        HotkeyBinding[] copy = [.. bindings];
        _ = Post(() =>
        {
            hotkeys.SetBindings(copy);
            Reconcile();
        });
    }

    public void SetArmingInputs(ArmingInputs inputs) =>
        _ = Post(() =>
        {
            hotkeys.SetArmingInputs(inputs);
            Reconcile();
        });

    public Task SuspendForCaptureAsync(CancellationToken cancellationToken) => SetCapturingAsync(capturing: true, cancellationToken);

    public Task ResumeAfterCaptureAsync(CancellationToken cancellationToken) => SetCapturingAsync(capturing: false, cancellationToken);

    public Task<ProbeResult> ProbeAsync(KeyChord chord, CancellationToken cancellationToken) =>
        Ask(() => hotkeys.Probe(chord))?.WaitAsync(cancellationToken) ?? Task.FromResult(ProbeResult.Free);

    /// <remarks>
    /// The answer is a task, so one that comes after the timeout has somewhere to go: nothing is disposed under the input
    /// thread. If suspending fails, no answer comes, and this returns false. It's false too when Windows won't let one of
    /// the chords go.
    /// </remarks>
    public bool SuspendColliding(IReadOnlySet<ushort> virtualKeys, TimeSpan timeout)
    {
        ushort[] copy = [.. virtualKeys];
        var answer = new TaskCompletionSource<bool>();
        var isRunning = Post(() =>
        {
            hotkeys.Suspend(copy);
            Reconcile();
            answer.SetResult(hotkeys.SuspendedAreFree);
        });
        return !isRunning || (answer.Task.Wait(timeout) && answer.Task.Result);
    }

    public void ResumeSuspended() =>
        _ = Post(() =>
        {
            hotkeys.ClearSuspended();
            Reconcile();
        });

    public bool IsInFront(ForegroundWindow target) => classifier.IsInFront(target);

    public void SetGameDetection(GameDetection detection) =>
        _ = Post(() =>
        {
            this.detection = detection;
            Publish(GameWindowClassifier.Reclassify(current, detection), GameWindowClassifier.Reclassify(lastOther, detection));
            Reconcile();
        });

    /// <summary>
    /// What a window event leaves behind: a reason to look again, and whether the window known to be in front lost its
    /// place meanwhile, which a look alone can't tell once it has it back. The input thread only.
    /// </summary>
    internal void NoteWindowEvent(uint winEvent, nint window)
    {
        foregroundMoved = true;
        leftTheFront |= winEvent == PInvoke.EVENT_SYSTEM_FOREGROUND && window != current.Handle;
        Wake();
    }

    /// <summary>
    /// The Caps Lock toggle. Windows documents this state as following the calling thread's own key messages, and the input
    /// thread gets none, so that it's right here goes beyond the documentation. GetAsyncKeyState has no toggle to read
    /// instead.
    /// </summary>
    private static bool ReadCapsLock() => (PInvoke.GetKeyState(VirtualKeys.CapsLock) & 1) != 0;

    /// <summary>
    /// Windows calls this from inside GetMessage, on the input thread. It only takes a note and wakes the loop, so no state
    /// changes while the loop is between two steps. Internal for tests.
    /// </summary>
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    internal static void OnWinEvent(HWINEVENTHOOK hook, uint winEvent, HWND window, int objectId, int childId, uint threadId, uint milliseconds)
    {
        try
        {
            onThisThread?.NoteWindowEvent(winEvent, window);
        }
        catch (Exception)
        {
            // An exception that got out into Windows would end the app. The next tick looks again.
        }
    }

    private Task SetCapturingAsync(bool capturing, CancellationToken cancellationToken) =>
        Ask(() =>
        {
            hotkeys.SetCapturing(capturing);
            Reconcile();
            return true;
        })?.WaitAsync(cancellationToken) ?? Task.CompletedTask;

    /// <summary>
    /// Queues a question for the input thread; null when it isn't running. A failure reaches the asker as well as the log,
    /// so no caller waits for ever. Continuations never run on the input thread.
    /// </summary>
    private Task<T>? Ask<T>(Func<T> question)
    {
        var answer = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var isRunning = Post(() =>
        {
            try
            {
                answer.SetResult(question());
            }
            catch (Exception exception)
            {
                answer.SetException(exception);
                throw;
            }
        });
        return isRunning ? answer.Task : null;
    }

    /// <summary>
    /// Queues a command and wakes the thread. Commands run in call order, each exactly once. True when the thread is
    /// running. False otherwise: before <see cref="Start"/> the command is kept for the start, and once stopped it's
    /// dropped.
    /// </summary>
    private bool Post(Action command)
    {
        lock (gate)
        {
            if (phase == Phase.Stopped)
            {
                return false;
            }

            commands.Enqueue(command);
            WakeLocked();
            return phase == Phase.Running;
        }
    }

    private void Wake()
    {
        lock (gate)
        {
            WakeLocked();
        }
    }

    /// <summary>
    /// With the lock held. One wake message at a time, however many commands are queued. If Windows refuses it, the next
    /// tick runs the commands.
    /// </summary>
    private void WakeLocked()
    {
        if (wakePosted || phase != Phase.Running)
        {
            return;
        }

        wakePosted = PInvoke.PostMessage(window, WakeMessage, default, default);
        if (!wakePosted)
        {
            var errorCode = Marshal.GetLastPInvokeError();
            InputLoopLog.WakeFailed(logger, errorCode);
        }
    }

    private unsafe void Run()
    {
        onThisThread = this;
        var created = default(HWND);
        var foregroundHook = default(HWINEVENTHOOK);
        var minimizeHook = default(HWINEVENTHOOK);
        try
        {
            created = CreateMessageWindow();
            if (followWindowEvents)
            {
                foregroundHook = Follow(PInvoke.EVENT_SYSTEM_FOREGROUND, PInvoke.EVENT_SYSTEM_FOREGROUND);
                minimizeHook = Follow(PInvoke.EVENT_SYSTEM_MINIMIZESTART, PInvoke.EVENT_SYSTEM_MINIMIZEEND);
                if (foregroundHook.IsNull || minimizeHook.IsNull)
                {
                    InputLoopLog.WindowEventsUnavailable(logger);
                }
            }

            if (PInvoke.SetTimer(created, TickTimer, TickMilliseconds, null) == 0)
            {
                var errorCode = Marshal.GetLastPInvokeError();
                InputLoopLog.TimerUnavailable(logger, errorCode);
            }

            lock (gate)
            {
                window = created;
                phase = Phase.Running;
            }

            RefreshForeground();
            RunCommands();
            InputLoopLog.Started(logger);
            ready.SetResult();
            Pump();
        }
        catch (Exception exception)
        {
            // Only starting can fail here, and Start throws it: once running, Pump catches everything.
            _ = ready.TrySetException(exception);
        }
        finally
        {
            hotkeys.Close();
            var before = status;
            status = hotkeys.Status;
            lock (gate)
            {
                phase = Phase.Stopped;
                window = default;
            }

            // Whatever was accepted still runs once, against a closed table, so nobody waits for an answer for ever.
            RunCommands();

            // Nobody asked for this end, so whoever shows the status has to hear that the keys are gone.
            if (!stopping && before != status)
            {
                Raise(StatusChanged, status);
            }

            // The timer goes with the window.
            _ = PInvoke.UnhookWinEvent(foregroundHook);
            _ = PInvoke.UnhookWinEvent(minimizeHook);
            _ = PInvoke.DestroyWindow(created);
            onThisThread = null;
            InputLoopLog.Stopped(logger);
        }
    }

    /// <summary>
    /// A message-only window of the system's Static class. It needs no class or window procedure of our own, because every
    /// message this thread cares about is posted, and <see cref="Pump"/> handles it before it would be dispatched.
    /// </summary>
    private static unsafe HWND CreateMessageWindow()
    {
        var created = PInvoke.CreateWindowEx(0, "STATIC", "", 0, 0, 0, 0, 0, HWND.HWND_MESSAGE, default, default, null);
        return created.IsNull ? throw new Win32Exception(Marshal.GetLastPInvokeError()) : created;
    }

    /// <summary>
    /// Events from every process, ours included, so RL Quick Chat's own window coming to the front is seen too. Never
    /// WINEVENT_INCONTEXT: that would load code into other programs (ADR 0005).
    /// </summary>
    private static unsafe HWINEVENTHOOK Follow(uint first, uint last) =>
        PInvoke.SetWinEventHook(first, last, default(HMODULE), &OnWinEvent, 0, 0, PInvoke.WINEVENT_OUTOFCONTEXT);

    private void Pump()
    {
        while (!stopping)
        {
            // 0 is WM_QUIT, which nothing here posts, and -1 is an error. Neither can be waited out.
            int result = PInvoke.GetMessage(out var message, default, 0, 0);
            if (result <= 0)
            {
                var errorCode = Marshal.GetLastPInvokeError();
                InputLoopLog.QueueFailed(logger, result, errorCode);
                return;
            }

            try
            {
                Handle(message);
            }
            catch (Exception exception)
            {
                var messageId = message.message;
                InputLoopLog.MessageFailed(logger, exception, messageId);
            }
        }
    }

    private void Handle(in MSG message)
    {
        switch (message.message)
        {
            case PInvoke.WM_HOTKEY:
                OnHotkey((int)message.wParam.Value, message.time);
                break;
            case WakeMessage:
                RunCommands();
                break;
            case PInvoke.WM_TIMER when message.hwnd == window:
                foregroundMoved = true;
                RunCommands();
                break;
            case var _ when message.hwnd == window:
                // Nothing else is ours. The Static class would act on it: a posted WM_CLOSE would destroy the window.
                break;
            default:
                // Windows may put a window of its own on any thread (input methods do); its messages go to it.
                _ = PInvoke.DispatchMessage(message);
                break;
        }
    }

    /// <summary>
    /// The time and Caps Lock are read first. Then the window in front is checked, so a press that beats the event about a
    /// window change is judged by the new window: leaving the game unregisters the keys, and the press is dropped.
    /// </summary>
    private void OnHotkey(int id, uint queuedAt)
    {
        var timestamp = TimestampOf(queuedAt);
        var capsLockOn = readCapsLock();
        if (foregroundMoved || classifier.HasMovedFrom(current))
        {
            RefreshForeground();
        }

        if (!hotkeys.TryGetBinding(id, out var binding))
        {
            InputLoopLog.StalePress(logger);
            return;
        }

        if (!hotkeys.IsNewPress(binding.Chord.Key))
        {
            InputLoopLog.RepeatIgnored(logger);
            return;
        }

        Raise(Pressed, new HotkeyPress(binding.ChatId, binding.Chord, capsLockOn, timestamp));
        FollowRelease();
    }

    /// <summary>
    /// When Windows queued a message, on the app's own clock, to about 16 ms. A press that waited while this thread or the
    /// PC was busy has to look as old as it is, so the typing thread turns it down when it's too late. GetTickCount is the
    /// clock a message's time is on; Environment.TickCount isn't any more, because .NET 11 leaves out time spent asleep.
    /// </summary>
    private long TimestampOf(uint messageTime)
    {
        var waitedMs = Math.Max(0, unchecked((int)(PInvoke.GetTickCount() - messageTime)));
        return time.GetTimestamp() - (waitedMs * time.TimestampFrequency / 1000);
    }

    private void RunCommands()
    {
        while (true)
        {
            if (foregroundMoved)
            {
                Attempt(RefreshForeground);
            }

            Action? command;
            lock (gate)
            {
                // Cleared only when the queue is seen empty under the lock, so no command is left without a wake.
                if (!commands.TryDequeue(out command))
                {
                    wakePosted = false;
                    return;
                }
            }

            Attempt(command);
        }
    }

    /// <summary>One failure must not keep the rest of the queue, or the stop in it, from running.</summary>
    private void Attempt(Action command)
    {
        try
        {
            command();
        }
        catch (Exception exception)
        {
            InputLoopLog.CommandFailed(logger, exception);
        }
    }

    /// <summary>
    /// Looks at the window in front. When the player left it and came back before this thread could look, the keys typed
    /// meanwhile may have gone elsewhere, so <see cref="ForegroundWindow.None"/> is published in between and a run in
    /// progress is cancelled.
    /// </summary>
    private void RefreshForeground()
    {
        foregroundMoved = false;
        var now = classifier.Read(current, detection);
        if (leftTheFront && now.Handle == current.Handle)
        {
            Publish(ForegroundWindow.None, lastOther);
        }

        leftTheFront = false;
        Publish(now, GameWindowClassifier.IsOtherWindow(now) ? now : lastOther);
        Reconcile();
    }

    /// <summary>
    /// Both windows are published before <see cref="Changed"/>, which goes out before the hotkeys are reconciled: a run
    /// typing into a window the player just left is cancelled first.
    /// </summary>
    private void Publish(ForegroundWindow now, ForegroundWindow other)
    {
        var isChanged = now != current || other != lastOther;
        lastOther = other;
        current = now;
        if (isChanged)
        {
            Raise(Changed, now);
        }
    }

    /// <summary>The status is published before any event, so a handler reads the new one.</summary>
    private void Reconcile()
    {
        var before = hotkeys.Status;
        var failures = hotkeys.Reconcile(current.IsGame, current.IsSelf);
        var after = hotkeys.Status;
        status = after;
        FollowRelease();
        foreach (var failure in failures)
        {
            Raise(RegistrationFailed, failure);
        }

        if (ReferenceEquals(before, after))
        {
            return;
        }

        if (before.Verdict != after.Verdict)
        {
            var verdict = after.Verdict;
            var registered = after.Registered;
            var refused = after.Failed.Count;
            InputLoopLog.VerdictChanged(logger, verdict, registered, refused);
        }

        Raise(StatusChanged, after);
    }

    /// <summary>Changes the pace of the tick. If Windows refuses, it stays at the one it had.</summary>
    private unsafe void FollowRelease()
    {
        if (hotkeys.IsWaitingForRelease == waitingForRelease)
        {
            return;
        }

        waitingForRelease = hotkeys.IsWaitingForRelease;
        _ = PInvoke.SetTimer(window, TickTimer, waitingForRelease ? ReleaseTickMilliseconds : TickMilliseconds, null);
        if (waitingForRelease)
        {
            InputLoopLog.WaitingForRelease(logger);
        }
    }

    private void Raise<T>(EventHandler<T>? handler, T args) =>
        EventRaiser.Raise(handler, this, args, exception => InputLoopLog.HandlerFailed(logger, exception));
}
