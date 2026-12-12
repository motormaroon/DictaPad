using System;
using System.Windows.Forms;

// The PrtSc key. With "Hide during screenshots" on: hide the keypad, wait for the screen to redraw
// without it, press Print Screen, then show the keypad again once the capture is over.
//
// "Over" is when the Snipping Tool's capture overlay (a window of class SnipOverlayRootWindow) has
// gone. It appears about 0.6 s after Print Screen; if none appears within 2 s (Print Screen set to
// copy the screen straight to the clipboard), the keypad comes back at once. It always comes back
// after 60 s, whatever happens.
internal sealed class ScreenshotHelper : IDisposable
{
    private const string OverlayClass = "SnipOverlayRootWindow";
    private const int RedrawDelay = 150, AppearTimeout = 2000, CaptureTimeout = 60000;

    private enum Phase { Idle, Hiding, WaitingForOverlay, Capturing }

    private readonly Keypad keypad;
    private readonly Timer timer = new Timer();
    private Phase phase = Phase.Idle;
    private DateTime phaseStart;

    internal ScreenshotHelper(Keypad keypad)
    {
        this.keypad = keypad;
        timer.Tick += OnTick;
    }

    internal bool Busy { get { return phase != Phase.Idle; } }

    internal void Capture(bool hide)
    {
        if (Busy)
            return;
        if (!hide)
        {
            KeySender.Tap(Mods.None, KeySender.VkPrintScreen);
            return;
        }
        keypad.HideForCapture();
        Start(Phase.Hiding, RedrawDelay);
    }

    private void Start(Phase next, int interval)
    {
        phase = next;
        phaseStart = DateTime.UtcNow;
        timer.Interval = interval;
        timer.Start();
    }

    private void OnTick(object sender, EventArgs e)
    {
        double elapsed = (DateTime.UtcNow - phaseStart).TotalMilliseconds;
        switch (phase)
        {
            case Phase.Hiding:
                if (!KeySender.Tap(Mods.None, KeySender.VkPrintScreen))
                {
                    Finish();
                    return;
                }
                Start(Phase.WaitingForOverlay, 100);
                break;

            case Phase.WaitingForOverlay:
                if (OverlayShowing())
                    Start(Phase.Capturing, 150);
                else if (elapsed > AppearTimeout)
                    Finish();
                break;

            case Phase.Capturing:
                if (!OverlayShowing() || elapsed > CaptureTimeout)
                    Finish();
                break;
        }
    }

    private static bool OverlayShowing()
    {
        IntPtr overlay = Native.FindWindow(OverlayClass, null);
        return overlay != IntPtr.Zero && Native.IsWindowVisible(overlay);
    }

    private void Finish()
    {
        timer.Stop();
        phase = Phase.Idle;
        keypad.ShowAfterCapture();
    }

    public void Dispose()
    {
        timer.Dispose();
    }
}
