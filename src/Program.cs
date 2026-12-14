// PrivacyScreen: turns off the physical monitor while a Chrome Remote Desktop client is connected.
// One exe: run it anywhere to install, run the installed copy to get the tray app.
//   --install [pid]   --uninstall [pid]   (elevate themselves)
//   --restore         bring the physical monitor back
//   --check           write the machine check to the log
using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

static class Program
{
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    [STAThread]
    static int Main(string[] args)
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();

        string command = args.Length > 0 ? args[0] : "";
        int launcher;
        if (args.Length < 2 || !int.TryParse(args[1], out launcher)) launcher = 0;

        if (command == "--install") return Installer.Install(launcher);
        if (command == "--uninstall") return Installer.Uninstall();
        if (command == "--restore")
        {
            VirtualDisplay.Off();
            Log.Write("manual restore [" + VirtualDisplay.Describe() + "]");
            return 0;
        }
        if (command == "--check")
        {
            Log.Write("check:\r\n" + Installer.Check());
            return 0;
        }

        if (!Installer.RunningInstalled)
        {
            Installer.InstallFromUser();
            return 0;
        }

        bool first;
        using (new Mutex(true, "PrivacyScreen.single", out first))
        {
            if (!first) return 0;
            var app = new TrayApp();
            Application.ApplicationExit += delegate { app.Shutdown(); };
            Application.Run(app);
        }
        return 0;
    }
}
