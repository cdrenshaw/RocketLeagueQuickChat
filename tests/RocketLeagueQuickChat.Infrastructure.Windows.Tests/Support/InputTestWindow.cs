using System.Windows.Forms;
using Windows.Win32;
using FormsApplication = System.Windows.Forms.Application;

namespace RocketLeagueQuickChat.Infrastructure.Windows.Tests.Support;

/// <summary>
/// A text box of this test process, on a thread of its own: the only window a typing test types into. It asks Windows not
/// to activate it, and no test presses a key until somebody has clicked in the box. A test that isn't clicked in time skips.
/// </summary>
internal sealed class InputTestWindow : IDisposable
{
    private static readonly TimeSpan ClickTimeout = TimeSpan.FromSeconds(30);

    private readonly Thread thread;
    private QuietForm form = null!;
    private TextBox box = null!;
    private volatile bool boxHasFocus;
    private volatile bool clicked;
    private volatile bool closed;

    public InputTestWindow(string name)
    {
        using var shown = new ManualResetEventSlim();
        thread = new Thread(() =>
        {
            box = new TextBox { Multiline = true, AcceptsReturn = true, Dock = DockStyle.Fill, MaxLength = 0 };
            box.GotFocus += (_, _) => boxHasFocus = true;
            box.LostFocus += (_, _) =>
            {
                // Whoever left the window hasn't agreed to more keys when it comes back to the front.
                boxHasFocus = false;
                clicked = false;
            };

            // Not MouseDown: a text box ignores every character while the button is held.
            box.MouseUp += (_, e) => clicked |= e.Button == MouseButtons.Left;
            form = new QuietForm { Text = $"RL Quick Chat test {name}: click in this box, then leave the keyboard and mouse alone", Width = 900, Height = 200 };
            form.Controls.Add(box);
            form.FormClosed += (_, _) => closed = true;
            form.Shown += (_, _) =>
            {
                Handle = form.Handle;
                ThreadId = Interop.CurrentThreadId();
                shown.Set();
            };
            FormsApplication.Run(form);
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        Assert.True(shown.Wait(TimeSpan.FromSeconds(10)));
    }

    public nint Handle { get; private set; }

    public uint ThreadId { get; private set; }

    /// <summary>In front, with the caret in the box, right now.</summary>
    public bool IsInFront => boxHasFocus && (nint)PInvoke.GetForegroundWindow() == Handle;

    public string Text => Do(() => box.Text);

    /// <summary>Caps Lock as the window's own thread sees it.</summary>
    public bool CapsLockOn => Do(() => Control.IsKeyLocked(Keys.CapsLock));

    /// <summary>
    /// Waits until somebody has clicked in the box, which is the go-ahead to press keys until the box loses the focus. Then
    /// empties it. Skips the test when nobody does in time, or when the window is closed.
    /// </summary>
    public void WaitForClick()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var isReady = false;
        _ = SpinWait.SpinUntil(() => (isReady = clicked && IsInFront) || closed || cancellation.IsCancellationRequested, ClickTimeout);
        cancellation.ThrowIfCancellationRequested();
        Assert.SkipUnless(isReady, "Nobody clicked in the test window in time, or it was closed, so this test proved nothing.");
        _ = Do(() => box.Text = "");
    }

    public void PutCaretAtStart() => Do(() =>
    {
        box.Select(0, 0);
        return true;
    });

    /// <summary>Brings this window to the front. Windows may refuse unless a window of this process is already in front.</summary>
    public void Activate() => Do(() =>
    {
        form.Activate();
        return box.Focus();
    });

    /// <summary>Waits until the box holds the text, and returns what it holds.</summary>
    public string TextOnceItIs(string expected)
    {
        _ = SpinWait.SpinUntil(() => Text == expected, TimeSpan.FromSeconds(2));
        return Text;
    }

    public void Dispose()
    {
        if (!closed)
        {
            _ = form.BeginInvoke(form.Close);
        }

        thread.Join(TimeSpan.FromSeconds(5));
    }

    private T Do<T>(Func<T> action) => form.Invoke(action);

    private sealed class QuietForm : Form
    {
        private const int TopMostWindow = 0x8;

        protected override bool ShowWithoutActivation => true;

        // Not Form.TopMost: Windows Forms focuses a TopMost form as it's shown, whatever ShowWithoutActivation says.
        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                parameters.ExStyle |= TopMostWindow;
                return parameters;
            }
        }
    }
}
