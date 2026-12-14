// "Can you still see?" - reverts unless the remote user answers in time.
using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

sealed class SafetyPrompt : Form
{
    const int Seconds = 15;

    public SafetyPrompt(Action revert)
    {
        Text = "PrivacyScreen - kiểm tra an toàn";
        TopMost = true;
        ClientSize = new Size(460, 170);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        AutoScaleMode = AutoScaleMode.Dpi;

        var label = new Label { Dock = DockStyle.Top, Height = 100, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 11) };
        var keep = new Button { Text = "Tôi vẫn thấy - GIỮ", Bounds = new Rectangle(40, 110, 180, 40) };
        var undo = new Button { Text = "Hoàn tác", Bounds = new Rectangle(240, 110, 180, 40) };
        Controls.AddRange(new Control[] { label, keep, undo });

        int left = Seconds;
        Action show = delegate { label.Text = "Màn hình thật đang được tắt.\nTự khôi phục sau " + left + " giây nếu bạn không bấm GIỮ."; };
        var timer = new System.Windows.Forms.Timer { Interval = 1000 };
        timer.Tick += delegate { if (--left <= 0) Close(); else show(); };

        // Last resort if the UI thread hangs.
        var answered = new ManualResetEvent(false);
        var watchdog = new Thread(delegate()
        {
            if (answered.WaitOne((Seconds + 3) * 1000)) return;
            Log.Write("watchdog exit");
            VirtualDisplay.Off();
            Environment.Exit(1);
        });
        watchdog.IsBackground = true;

        bool kept = false;
        keep.Click += delegate { kept = Settings.Confirmed = true; Close(); };
        undo.Click += delegate { Close(); };
        FormClosed += delegate
        {
            timer.Dispose();
            answered.Set();
            Log.Write(kept ? "confirmed by user" : "not confirmed");
            if (!kept) revert();
        };

        show();
        timer.Start();
        watchdog.Start();
    }
}
