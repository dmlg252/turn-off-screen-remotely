// Moves the whole desktop to the virtual monitor so every physical monitor gets no signal.
// Nothing is saved to the Windows display database, so a reboot always returns to the physical monitors.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

static class VirtualDisplay
{
    const uint SDC_TOPOLOGY_INTERNAL = 0x1, SDC_TOPOLOGY_EXTEND = 0x4, SDC_USE_SUPPLIED = 0x20,
        SDC_APPLY = 0x80, SDC_ALLOW_CHANGES = 0x400;
    const int PathSize = 72, ModeSize = 64;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DevMode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string name;
        public ushort spec, driver, size, extra;
        public uint fields;
        public int x, y, orientation, fixedOutput;
        public short color, duplex, yres, tt, collate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string form;
        public ushort logPixels;
        public uint bits, width, height, flags, frequency, icm, intent, media, dither, r1, r2, panW, panH;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DisplayDevice
    {
        public int size;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string text;
        public int flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string key;
    }

    [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
    [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags, ref uint np, byte[] paths, ref uint nm, byte[] modes, IntPtr topology);
    [DllImport("user32.dll")] static extern int SetDisplayConfig(uint np, byte[] paths, uint nm, byte[] modes, uint flags);
    [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(byte[] request);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string device, int i, ref DisplayDevice d, int flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string device, int mode, ref DevMode dm);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsEx(string device, ref DevMode dm, IntPtr h, uint flags, IntPtr p);

    class Config { public byte[] paths, modes; public uint np, nm; }

    static Config saved;

    static Config Active()
    {
        var c = new Config();
        GetDisplayConfigBufferSizes(2, out c.np, out c.nm);
        c.paths = new byte[c.np * PathSize];
        c.modes = new byte[c.nm * ModeSize];
        if (QueryDisplayConfig(2, ref c.np, c.paths, ref c.nm, c.modes, IntPtr.Zero) != 0) c.np = 0;
        return c;
    }

    // Recognised by the monitor id, so other virtual adapters are treated like real monitors.
    static bool IsVirtual(byte[] paths, int i)
    {
        var request = new byte[420];
        BitConverter.GetBytes(2).CopyTo(request, 0); // GET_TARGET_NAME
        BitConverter.GetBytes(request.Length).CopyTo(request, 4);
        Array.Copy(paths, i * PathSize + 20, request, 8, 12); // target adapter id + target id
        if (DisplayConfigGetDeviceInfo(request) != 0) return false;
        return Encoding.Unicode.GetString(request, 164, 256).IndexOf("PSCCDD0", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static int Count(Config c, bool isVirtual)
    {
        int n = 0;
        for (int i = 0; i < c.np; i++) if (IsVirtual(c.paths, i) == isVirtual) n++;
        return n;
    }

    static bool WaitFor(Func<bool> done)
    {
        for (int i = 0; i < 25; i++)
        {
            if (done()) return true;
            Thread.Sleep(200);
        }
        return false;
    }

    static bool VirtualShown() { return Count(Active(), true) > 0; }

    public static bool On()
    {
        if (!ParsecMonitor.Installed) return false;
        Config before = Active();
        if (Count(before, false) == 0) return false;
        DevMode physical = new DevMode();
        bool havePhysical = ReadMode(PrimaryDevice(), ref physical);
        saved = before;

        if (!ParsecMonitor.Add()) { Log.Write("virtual monitor plug failed"); return false; }
        if (!WaitFor(VirtualShown))
        {
            SetDisplayConfig(0, null, 0, null, SDC_APPLY | SDC_TOPOLOGY_EXTEND);
            if (!WaitFor(VirtualShown)) { Log.Write("virtual monitor did not appear"); Off(); return false; }
        }

        Config now = Active();
        var only = new List<byte>();
        uint n = 0;
        for (int i = 0; i < now.np; i++)
        {
            if (!IsVirtual(now.paths, i)) continue;
            var p = new byte[PathSize];
            Array.Copy(now.paths, i * PathSize, p, 0, PathSize);
            BitConverter.GetBytes(uint.MaxValue).CopyTo(p, 12); // let Windows pick the modes
            BitConverter.GetBytes(uint.MaxValue).CopyTo(p, 32);
            only.AddRange(p);
            n++;
        }
        int result = SetDisplayConfig(n, only.ToArray(), 0, null, SDC_APPLY | SDC_USE_SUPPLIED | SDC_ALLOW_CHANGES);
        if (result != 0 || !WaitFor(delegate { return Count(Active(), false) == 0; }))
        {
            Log.Write("switch to virtual monitor failed " + result);
            Off();
            return false;
        }
        if (havePhysical) SetResolution(physical.width, physical.height);
        return true;
    }

    // Safe to call at any time, also from the watchdog thread.
    public static void Off()
    {
        if (saved != null)
        {
            int result = SetDisplayConfig(saved.np, saved.paths, saved.nm, saved.modes, SDC_APPLY | SDC_USE_SUPPLIED | SDC_ALLOW_CHANGES);
            if (result != 0) Log.Write("restore layout " + result);
            saved = null;
        }
        ParsecMonitor.Remove();
        if (!WaitFor(delegate { return Count(Active(), false) > 0; }))
        {
            Log.Write("physical monitor still off, forcing");
            SetDisplayConfig(0, null, 0, null, SDC_APPLY | SDC_TOPOLOGY_INTERNAL);
        }
    }

    // Screen.PrimaryScreen is cached until messages are processed, so ask Windows directly.
    static string PrimaryDevice()
    {
        var d = new DisplayDevice();
        d.size = Marshal.SizeOf(typeof(DisplayDevice));
        for (int i = 0; EnumDisplayDevices(null, i, ref d, 0); i++)
            if ((d.flags & 4) != 0) return d.name;
        return null;
    }

    static bool ReadMode(string device, ref DevMode dm)
    {
        dm.size = (ushort)Marshal.SizeOf(typeof(DevMode));
        return EnumDisplaySettings(device, -1, ref dm);
    }

    // Same resolution as the physical monitor; dynamic change, not saved.
    static void SetResolution(uint width, uint height)
    {
        string device = PrimaryDevice();
        var dm = new DevMode();
        if (!ReadMode(device, ref dm)) return;
        dm.width = width;
        dm.height = height;
        dm.fields = 0x80000 | 0x100000;
        ChangeDisplaySettingsEx(device, ref dm, IntPtr.Zero, 0, IntPtr.Zero);
    }

    public static string Describe()
    {
        Config c = Active();
        return "physical=" + Count(c, false) + " virtual=" + Count(c, true);
    }
}
