// Per-user state: log, flags and the run-with-Windows entry.
using System;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

static class Settings
{
    public const string AppName = "PrivacyScreen";
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static readonly string DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppName);
    public static string LogFile { get { return Path.Combine(DataDir, "app.log"); } }

    // Set once the user has proved the remote view still works.
    public static bool Confirmed { get { return HasFlag("confirmed"); } set { SetFlag("confirmed", value); } }
    public static bool LockOnDisconnect { get { return HasFlag("lock-on-disconnect"); } set { SetFlag("lock-on-disconnect", value); } }

    public static bool Autostart
    {
        get
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                return key != null && key.GetValue(AppName) != null;
        }
    }

    public static void SetAutostart(string exe)
    {
        using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            if (exe == null) key.DeleteValue(AppName, false);
            else key.SetValue(AppName, "\"" + exe + "\"");
        }
    }

    static bool HasFlag(string name) { return File.Exists(Path.Combine(DataDir, name)); }

    static void SetFlag(string name, bool on)
    {
        Directory.CreateDirectory(DataDir);
        string path = Path.Combine(DataDir, name);
        if (on) File.WriteAllText(path, "");
        else File.Delete(path);
    }
}

static class Log
{
    public static void Write(string message)
    {
        try
        {
            Directory.CreateDirectory(Settings.DataDir);
            var file = new FileInfo(Settings.LogFile);
            if (file.Exists && file.Length > 100000) file.Delete();
            File.AppendAllText(Settings.LogFile, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + message + Environment.NewLine);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
