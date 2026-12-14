// PrivacyScreen: turns off the physical monitor while a Chrome Remote Desktop client is connected.
// Killing the app always restores the screen.
using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

static class Native
{
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("kernel32.dll")] public static extern ulong GetTickCount64();
}

static class Log
{
    static readonly string File_ = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app.log");
    public static void Write(string msg)
    {
        try
        {
            if (File.Exists(File_) && new FileInfo(File_).Length > 100000) File.Delete(File_);
            File.AppendAllText(File_, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + msg + Environment.NewLine);
        }
        catch (IOException) { }
    }
}

class App : Form
{
    const int WM_HOTKEY = 0x312;
    const int ConfirmSeconds = 15;
    static readonly string ConfirmedFlag = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "confirmed");

    readonly NotifyIcon tray = new NotifyIcon();
    readonly Overlay overlay = new Overlay();
    EventLogWatcher watcher;
    Form dialog;
    bool black, connected, suppressed;

    public App()
    {
        ShowInTaskbar = false;
        var menu = new ContextMenuStrip();
        menu.Items.Add("Bật / tắt che màn hình (Ctrl+Alt+F12)", null, delegate { Toggle(); });
        menu.Items.Add("Thoát", null, delegate { Application.Exit(); });
        tray.Icon = SystemIcons.Shield;
        tray.ContextMenuStrip = menu;
        tray.Visible = true;
        CreateHandle();
        // Ctrl+Alt+F12
        if (!Native.RegisterHotKey(Handle, 1, 0x1 | 0x2, 0x7B)) Log.Write("hotkey unavailable");

        watcher = new EventLogWatcher(new EventLogQuery("Application", PathType.LogName,
            "*[System[Provider[@Name='chromoting'] and (EventID=1 or EventID=2)]]"));
        watcher.EventRecordWritten += delegate { BeginInvoke((MethodInvoker)Refresh_); };
        watcher.Enabled = true;
        VirtualDisplay.Off(); // recover if a previous run died while the monitor was off
        Refresh_();
    }

    protected override void SetVisibleCore(bool value) { base.SetVisibleCore(false); }

    // Replays connect/disconnect events since boot, so a missed or reordered event cannot leave a wrong state.
    static bool AnyClientConnected()
    {
        var clients = new HashSet<string>();
        var query = new EventLogQuery("Application", PathType.LogName,
            "*[System[Provider[@Name='chromoting'] and (EventID=1 or EventID=2) and TimeCreated[timediff(@SystemTime) <= "
            + Native.GetTickCount64() + "]]]");
        using (var reader = new EventLogReader(query))
        {
            for (EventRecord e = reader.ReadEvent(); e != null; e = reader.ReadEvent())
            {
                using (e)
                {
                    string client = e.Properties.Count > 0 ? Convert.ToString(e.Properties[0].Value) : "";
                    if (e.Id == 1) clients.Add(client); else clients.Remove(client);
                }
            }
        }
        return clients.Count > 0;
    }

    void Refresh_()
    {
        bool now;
        try { now = AnyClientConnected(); }
        catch (EventLogException ex) { Log.Write("event log: " + ex.Message); return; }
        if (now == connected) return;
        connected = now;
        suppressed = false;
        Log.Write(now ? "remote connected" : "remote disconnected");
        Apply();
    }

    void Toggle()
    {
        if (black) { suppressed = true; SetBlack(false); }
        else { suppressed = false; SetBlack(true); AskIfUnconfirmed(); }
    }

    void Apply()
    {
        SetBlack(connected && !suppressed);
        if (black) AskIfUnconfirmed();
    }

    void SetBlack(bool on)
    {
        bool ok = true;
        if (on) { if (!black) ok = VirtualDisplay.On() || overlay.TurnOn(); } else { overlay.TurnOff(); VirtualDisplay.Off(); }
        black = on && ok;
        Log.Write((on ? "screen off" : "screen on") + (ok ? "" : " FAILED") + " [" + VirtualDisplay.Describe() + "]");
        tray.Text = black ? "PrivacyScreen: đang che" : "PrivacyScreen: chờ kết nối";
        if (!black && dialog != null) dialog.Close();
    }

    // Until the user proves once that the remote view still works, revert after 15 s of silence.
    void AskIfUnconfirmed()
    {
        if (File.Exists(ConfirmedFlag) || dialog != null) return;

        var answered = new ManualResetEvent(false);
        var guard = new Thread(delegate()
        {
            // Last resort if the UI thread hangs: process exit restores the screen.
            if (!answered.WaitOne((ConfirmSeconds + 3) * 1000)) { Log.Write("watchdog exit"); VirtualDisplay.Off(); Environment.Exit(1); }
        });
        guard.IsBackground = true;
        guard.Start();

        var f = new Form
        {
            Text = "PrivacyScreen - kiểm tra an toàn", TopMost = true, ClientSize = new Size(460, 170),
            StartPosition = FormStartPosition.CenterScreen, FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false, AutoScaleMode = AutoScaleMode.Dpi
        };
        var label = new Label { Dock = DockStyle.Top, Height = 100, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 11) };
        var keep = new Button { Text = "Tôi vẫn thấy - GIỮ", Bounds = new Rectangle(40, 110, 180, 40) };
        var undo = new Button { Text = "Hoàn tác", Bounds = new Rectangle(240, 110, 180, 40) };
        f.Controls.Add(label); f.Controls.Add(keep); f.Controls.Add(undo);

        int left = ConfirmSeconds;
        Action show = delegate { label.Text = "Màn hình thật đang được tắt.\nTự khôi phục sau " + left + " giây nếu bạn không bấm GIỮ."; };
        var timer = new System.Windows.Forms.Timer { Interval = 1000 };
        timer.Tick += delegate { if (--left <= 0) f.Close(); else show(); };
        bool kept = false;
        keep.Click += delegate
        {
            kept = true;
            File.WriteAllText(ConfirmedFlag, DateTime.Now.ToString("s"));
            f.Close();
        };
        undo.Click += delegate { f.Close(); };
        f.FormClosed += delegate
        {
            timer.Dispose();
            answered.Set();
            dialog = null;
            Log.Write(kept ? "confirmed by user" : "not confirmed, reverting");
            if (!kept && black) { suppressed = true; SetBlack(false); }
        };

        dialog = f;
        show();
        timer.Start();
        f.Show();
        f.Activate();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY) Toggle();
        base.WndProc(ref m);
    }

    void Shutdown()
    {
        watcher.Dispose();
        SetBlack(false);
        tray.Dispose();
    }

    [STAThread]
    static void Main(string[] args)
    {
        // --install-driver <inf> runs elevated; --restore brings the physical monitor back from outside the app.
        if (args.Length > 0 && args[0] == "--restore") { VirtualDisplay.Off(); Log.Write("manual restore [" + VirtualDisplay.Describe() + "]"); return; }
        if (args.Length > 1 && args[0] == "--install-driver")
        {
            string error = VirtualDisplay.Install(args[1]);
            Log.Write("install driver: " + (error ?? "ok"));
            Environment.Exit(error == null ? 0 : 1);
        }
        bool first;
        using (new Mutex(true, "PrivacyScreen.single", out first))
        {
            if (!first) return;
            Native.SetProcessDPIAware();
            Application.EnableVisualStyles();
            var app = new App();
            Application.ApplicationExit += delegate { app.Shutdown(); };
            Application.Run(app);
        }
    }
}
