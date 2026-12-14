// Tray icon: follows the remote sessions and covers or restores the physical screen.
using System;
using System.Diagnostics.Eventing.Reader;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

sealed class TrayApp : Form
{
    const int WM_HOTKEY = 0x312;

    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] static extern bool LockWorkStation();

    readonly NotifyIcon icon = new NotifyIcon();
    readonly Overlay overlay = new Overlay();
    readonly RemoteSessions sessions;
    SafetyPrompt prompt;
    bool covered, connected, suppressed;

    public TrayApp()
    {
        ShowInTaskbar = false;
        icon.Icon = SystemIcons.Shield;
        icon.ContextMenuStrip = BuildMenu();
        icon.Visible = true;
        CreateHandle();

        // Ctrl+Alt+F12
        if (!RegisterHotKey(Handle, 1, 0x1 | 0x2, 0x7B)) Log.Write("hotkey unavailable");
        VirtualDisplay.Off(); // recover if a previous run died while the screen was off
        sessions = new RemoteSessions(delegate { BeginInvoke((MethodInvoker)Sync); });
        ShowState();
        Sync();
    }

    protected override void SetVisibleCore(bool value) { base.SetVisibleCore(false); }

    ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Tắt / bật màn hình thật (Ctrl+Alt+F12)", null, delegate { Toggle(); });
        menu.Items.Add(new ToolStripSeparator());

        var autostart = new ToolStripMenuItem("Chạy cùng Windows");
        autostart.Click += delegate { Settings.SetAutostart(Settings.Autostart ? null : Application.ExecutablePath); };
        var lockPc = new ToolStripMenuItem("Khoá máy khi ngắt remote");
        lockPc.Click += delegate { Settings.LockOnDisconnect = !Settings.LockOnDisconnect; };
        menu.Items.Add(autostart);
        menu.Items.Add(lockPc);
        menu.Opening += delegate { autostart.Checked = Settings.Autostart; lockPc.Checked = Settings.LockOnDisconnect; };

        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Mở nhật ký", null, delegate { System.Diagnostics.Process.Start("notepad.exe", "\"" + Settings.LogFile + "\""); });
        menu.Items.Add("Gỡ cài đặt", null, delegate { Installer.UninstallFromUser(); });
        menu.Items.Add("Thoát", null, delegate { Application.Exit(); });
        return menu;
    }

    void Sync()
    {
        bool now;
        try { now = RemoteSessions.AnyConnected(); }
        catch (EventLogException ex) { Log.Write("event log: " + ex.Message); return; }
        if (now == connected) return;

        connected = now;
        suppressed = false;
        Log.Write(now ? "remote connected" : "remote disconnected");
        SetCovered(now);
        if (!now && Settings.LockOnDisconnect) LockWorkStation();
    }

    void Toggle()
    {
        suppressed = covered;
        SetCovered(!covered);
    }

    void Revert()
    {
        if (!covered) return;
        suppressed = true;
        SetCovered(false);
    }

    void SetCovered(bool on)
    {
        if (on == covered) return;
        if (on)
        {
            covered = VirtualDisplay.On() || overlay.TurnOn();
        }
        else
        {
            covered = false;
            overlay.TurnOff();
            VirtualDisplay.Off();
            if (prompt != null) prompt.Close();
        }
        Log.Write((on ? (covered ? "screen off" : "screen off FAILED") : "screen on") + " [" + VirtualDisplay.Describe() + "]");
        ShowState();

        if (covered && !Settings.Confirmed && !suppressed)
        {
            prompt = new SafetyPrompt(Revert);
            prompt.FormClosed += delegate { prompt = null; };
            prompt.Show();
            prompt.Activate();
        }
    }

    void ShowState() { icon.Text = covered ? "PrivacyScreen: màn hình thật đang tắt" : "PrivacyScreen: chờ kết nối remote"; }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY) Toggle();
        base.WndProc(ref m);
    }

    public void Shutdown()
    {
        sessions.Dispose();
        SetCovered(false);
        icon.Dispose();
    }
}
