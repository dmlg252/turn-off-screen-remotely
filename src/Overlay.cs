// Click-through black window over all monitors, excluded from screen capture (Windows 10 2004+),
// so the local screen is black while the remote side still sees the desktop.
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

class Overlay : Form
{
    const uint WDA_EXCLUDEFROMCAPTURE = 0x11;

    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint affinity);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

    // Re-covers windows that went topmost later, and follows resolution changes made by the remote client.
    readonly Timer keepOnTop = new Timer { Interval = 500 };

    public Overlay()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        BackColor = Color.Black;
        StartPosition = FormStartPosition.Manual;
        keepOnTop.Tick += delegate { Cover(); };
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            // topmost | transparent (click-through) | toolwindow | layered | noactivate
            p.ExStyle |= 0x8 | 0x20 | 0x80 | 0x80000 | 0x08000000;
            return p;
        }
    }

    void Cover()
    {
        Rectangle r = SystemInformation.VirtualScreen;
        // HWND_TOPMOST, SWP_NOACTIVATE
        SetWindowPos(Handle, new IntPtr(-1), r.X, r.Y, r.Width, r.Height, 0x10);
    }

    // Returns false, leaving the screen untouched, if the window cannot be hidden from capture.
    public bool TurnOn()
    {
        SetLayeredWindowAttributes(Handle, 0, 255, 2);
        if (!SetWindowDisplayAffinity(Handle, WDA_EXCLUDEFROMCAPTURE)) return false;
        Show();
        Cover();
        keepOnTop.Start();
        return true;
    }

    public void TurnOff()
    {
        keepOnTop.Stop();
        Hide();
    }
}
