// Self-install: machine check, virtual display driver, copy to Program Files, Apps list entry.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Windows.Forms;
using Microsoft.Win32;

static class Installer
{
    const string DriverFile = "parsec-vdd-0.45.0.0.exe";
    const string DriverUrl = "https://builds.parsec.app/vdd/" + DriverFile;
    const string DriverSha256 = "E23332448FDAF5AA017CB308DB5EF6855FAC526A7DED05D80C039404126D5362";
    const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\" + Settings.AppName;
    const int MinimumBuild = 19041; // Windows 10 2004, needed by the fallback overlay

    static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Settings.AppName);
    static readonly string Exe = Path.Combine(Dir, Settings.AppName + ".exe");

    public static bool RunningInstalled { get { return string.Equals(Application.ExecutablePath, Exe, StringComparison.OrdinalIgnoreCase); } }

    static bool Elevated { get { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); } }

    static int WindowsBuild
    {
        get
        {
            using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                return int.Parse((string)key.GetValue("CurrentBuildNumber"));
        }
    }

    public static string Check()
    {
        bool remote;
        using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\chromoting")) remote = key != null;
        return "- Windows build " + WindowsBuild + (WindowsBuild >= MinimumBuild ? ": đạt" : ": quá cũ (cần " + MinimumBuild + ")") + "\r\n"
            + "- Chrome Remote Desktop: " + (remote ? "đã cài" : "CHƯA cài, cần cài thì phần mềm mới hoạt động") + "\r\n"
            + "- Số màn hình đang bật: " + Screen.AllScreens.Length + "\r\n"
            + "- Driver màn hình ảo: " + (ParsecMonitor.Installed ? "đã có" : "chưa có (sẽ tự cài)");
    }

    // Returns the exit code of an elevated copy of this exe, or -1 if the user refused the UAC prompt.
    static int RunElevated(string command)
    {
        try
        {
            var start = new ProcessStartInfo(Application.ExecutablePath, command + " " + Process.GetCurrentProcess().Id)
            {
                UseShellExecute = true,
                Verb = "runas"
            };
            using (var process = Process.Start(start))
            {
                process.WaitForExit();
                return process.ExitCode;
            }
        }
        catch (Win32Exception) { return -1; }
    }

    public static void InstallFromUser()
    {
        if (!Ask("Kiểm tra máy:\r\n" + Check() + "\r\n\r\nCài PrivacyScreen và cho chạy cùng Windows?")) return;
        if (RunElevated("--install") != 0) return;
        Settings.SetAutostart(Exe);
        Process.Start(Exe);
        Info("Đã cài xong.\r\n" + Check() + "\r\n\r\nBiểu tượng khiên ở khay hệ thống. Lần đầu remote vào, bấm GIỮ trong 15 giây.");
    }

    public static void UninstallFromUser()
    {
        if (Ask("Gỡ PrivacyScreen?")) RunElevated("--uninstall");
    }

    public static int Install(int launcher)
    {
        if (!Elevated)
        {
            int code = RunElevated("--install");
            if (code == 0) Settings.SetAutostart(Exe);
            return code;
        }
        try
        {
            if (WindowsBuild < MinimumBuild) throw new InvalidOperationException("Windows quá cũ, cần Windows 10 2004 trở lên.");
            StopOthers(launcher);
            Directory.CreateDirectory(Dir);
            if (!RunningInstalled) File.Copy(Application.ExecutablePath, Exe, true);

            // The app still works without the driver (black overlay), so a failure here only warns.
            try { if (!ParsecMonitor.Installed) InstallDriver(); }
            catch (Exception e)
            {
                Log.Write("driver: " + e);
                Info("Không cài được driver màn hình ảo, tạm dùng lớp đen.\r\n" + e.Message);
            }

            using (var key = Registry.LocalMachine.CreateSubKey(UninstallKey))
            {
                key.SetValue("DisplayName", Settings.AppName);
                key.SetValue("DisplayVersion", Application.ProductVersion);
                key.SetValue("InstallLocation", Dir);
                key.SetValue("UninstallString", "\"" + Exe + "\" --uninstall");
                key.SetValue("NoModify", 1);
                key.SetValue("NoRepair", 1);
            }
            // Started straight from an admin shell (no launcher): finish the per-user part here.
            if (launcher == 0) Settings.SetAutostart(Exe);
            Log.Write("installed");
            return 0;
        }
        catch (Exception e)
        {
            Log.Write("install failed: " + e);
            Info("Cài không thành công: " + e.Message);
            return 1;
        }
    }

    // The driver is downloaded into the admin-only install folder, or taken from next to the setup exe (offline).
    static void InstallDriver()
    {
        string target = Path.Combine(Dir, DriverFile);
        string local = Path.Combine(Application.StartupPath, DriverFile);
        if (File.Exists(local)) File.Copy(local, target, true);
        else
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            using (var web = new WebClient()) web.DownloadFile(DriverUrl, target);
        }
        try
        {
            string hash;
            using (var sha = SHA256.Create())
            using (var file = File.OpenRead(target))
                hash = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
            if (hash != DriverSha256) throw new InvalidDataException("File driver không đúng (sai mã kiểm tra).");

            using (var setup = Process.Start(new ProcessStartInfo(target, "/S") { UseShellExecute = false })) setup.WaitForExit();
            if (!ParsecMonitor.Installed) throw new InvalidOperationException("Driver chưa hoạt động, thử khởi động lại máy.");
        }
        finally { File.Delete(target); }
    }

    public static int Uninstall()
    {
        if (!Elevated) return RunElevated("--uninstall");
        StopOthers(0); // including the copy that launched us: it would keep the exe locked
        VirtualDisplay.Off();
        Settings.SetAutostart(null);
        Registry.LocalMachine.DeleteSubKey(UninstallKey, false);
        Info("Đã gỡ PrivacyScreen. Driver màn hình ảo (Parsec) vẫn giữ lại, gỡ trong Settings > Apps nếu không cần.");
        // A running exe cannot delete itself, so a delayed command removes the folder after we exit.
        Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & rmdir /s /q \"" + Dir + "\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetTempPath()
        });
        return 0;
    }

    static void StopOthers(int launcher)
    {
        int self = Process.GetCurrentProcess().Id;
        foreach (var other in Process.GetProcessesByName(Settings.AppName))
        {
            if (other.Id == self || other.Id == launcher) continue;
            try
            {
                other.Kill();
                other.WaitForExit(5000);
            }
            catch (Win32Exception) { }
            catch (InvalidOperationException) { }
        }
    }

    static bool Ask(string text)
    {
        return MessageBox.Show(text, Settings.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
    }

    static void Info(string text) { MessageBox.Show(text, Settings.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information); }
}
