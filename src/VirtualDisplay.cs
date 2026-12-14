// Moves the whole desktop to a virtual monitor (Amyuni usbmmidd) so the physical monitor gets no signal.
// Nothing is saved to the Windows display database, so a reboot always returns to the physical monitor.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

static class VirtualDisplay
{
    const string HardwareId = "usbmmidd";
    const uint PlugIoctl = 2307084;
    static readonly Guid Interface = new Guid("b5ffd75f-da40-4353-8ff8-b6daf6f1d8ca");

    const uint SDC_TOPOLOGY_INTERNAL = 0x1, SDC_TOPOLOGY_EXTEND = 0x4, SDC_USE_SUPPLIED = 0x20,
        SDC_APPLY = 0x80, SDC_ALLOW_CHANGES = 0x400;
    const int PathSize = 72, ModeSize = 64;

    [StructLayout(LayoutKind.Sequential)] struct DevData { public int size; public Guid cls; public int inst; public IntPtr reserved; }
    [StructLayout(LayoutKind.Sequential)] struct IfData { public int size; public Guid cls; public int flags; public IntPtr reserved; }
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

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid g, string e, IntPtr h, int flags);
    [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr dev, ref Guid g, int i, ref IfData d);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref IfData d, IntPtr detail, int size, out int needed, IntPtr dev);
    [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetupDiGetINFClass(string inf, out Guid g, StringBuilder name, int size, IntPtr needed);
    [DllImport("setupapi.dll", SetLastError = true)] static extern IntPtr SetupDiCreateDeviceInfoList(ref Guid g, IntPtr h);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetupDiCreateDeviceInfo(IntPtr set, string name, ref Guid g, string desc, IntPtr h, int flags, ref DevData d);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetupDiSetDeviceRegistryProperty(IntPtr set, ref DevData d, int prop, byte[] buf, int size);
    [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiCallClassInstaller(int function, IntPtr set, ref DevData d);
    [DllImport("newdev.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool UpdateDriverForPlugAndPlayDevices(IntPtr h, string hwid, string inf, int flags, out bool reboot);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint disposition, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] input, int inSize, IntPtr output, int outSize, out int returned, IntPtr overlapped);

    [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
    [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags, ref uint np, byte[] paths, ref uint nm, byte[] modes, IntPtr topology);
    [DllImport("user32.dll")] static extern int SetDisplayConfig(uint np, byte[] paths, uint nm, byte[] modes, uint flags);
    [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(byte[] request);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string device, int mode, ref DevMode dm);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsEx(string device, ref DevMode dm, IntPtr h, uint flags, IntPtr p);

    static byte[] savedPaths, savedModes;

    public static bool Installed { get { return DevicePath() != null; } }

    static string DevicePath()
    {
        Guid g = Interface;
        IntPtr set = SetupDiGetClassDevs(ref g, null, IntPtr.Zero, 0x12);
        try
        {
            var data = new IfData { size = Marshal.SizeOf(typeof(IfData)) };
            if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref g, 0, ref data)) return null;
            int needed;
            SetupDiGetDeviceInterfaceDetail(set, ref data, IntPtr.Zero, 0, out needed, IntPtr.Zero);
            IntPtr detail = Marshal.AllocHGlobal(needed);
            try
            {
                Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                if (!SetupDiGetDeviceInterfaceDetail(set, ref data, detail, needed, out needed, IntPtr.Zero)) return null;
                return Marshal.PtrToStringUni(new IntPtr(detail.ToInt64() + 4));
            }
            finally { Marshal.FreeHGlobal(detail); }
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
    }

    static bool Plug(bool add)
    {
        string path = DevicePath();
        if (path == null) return false;
        using (var h = CreateFile(path, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
        {
            int returned;
            return !h.IsInvalid && DeviceIoControl(h, PlugIoctl, new byte[] { (byte)(add ? 0x10 : 0), 0, 0, 0 }, 4, IntPtr.Zero, 0, out returned, IntPtr.Zero);
        }
    }

    // Needs administrator rights. Returns null on success.
    public static string Install(string inf)
    {
        if (Installed) return null;
        Guid cls;
        var name = new StringBuilder(32);
        if (!SetupDiGetINFClass(inf, out cls, name, name.Capacity, IntPtr.Zero)) return "INF class " + Marshal.GetLastWin32Error();
        IntPtr set = SetupDiCreateDeviceInfoList(ref cls, IntPtr.Zero);
        try
        {
            var dev = new DevData { size = Marshal.SizeOf(typeof(DevData)) };
            byte[] id = Encoding.Unicode.GetBytes(HardwareId + "\0\0");
            bool reboot;
            if (!SetupDiCreateDeviceInfo(set, name.ToString(), ref cls, null, IntPtr.Zero, 1, ref dev)) return "create " + Marshal.GetLastWin32Error();
            if (!SetupDiSetDeviceRegistryProperty(set, ref dev, 1, id, id.Length)) return "hardware id " + Marshal.GetLastWin32Error();
            if (!SetupDiCallClassInstaller(0x19, set, ref dev)) return "register " + Marshal.GetLastWin32Error();
            if (!UpdateDriverForPlugAndPlayDevices(IntPtr.Zero, HardwareId, inf, 1, out reboot))
            {
                int error = Marshal.GetLastWin32Error();
                SetupDiCallClassInstaller(0x05, set, ref dev); // DIF_REMOVE
                return "driver " + error;
            }
            return null;
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
    }

    class Config { public byte[] paths, modes; public uint np, nm; }

    static Config Active()
    {
        var c = new Config();
        GetDisplayConfigBufferSizes(2, out c.np, out c.nm);
        c.paths = new byte[c.np * PathSize];
        c.modes = new byte[c.nm * ModeSize];
        if (QueryDisplayConfig(2, ref c.np, c.paths, ref c.nm, c.modes, IntPtr.Zero) != 0) c.np = 0;
        return c;
    }

    // Virtual adapters are root-enumerated; real graphics cards sit on PCI.
    static bool IsVirtual(byte[] paths, int i)
    {
        var request = new byte[276];
        BitConverter.GetBytes(4).CopyTo(request, 0); // GET_ADAPTER_NAME
        BitConverter.GetBytes(request.Length).CopyTo(request, 4);
        Array.Copy(paths, i * PathSize + 20, request, 8, 8);
        if (DisplayConfigGetDeviceInfo(request) != 0) return false;
        return Encoding.Unicode.GetString(request, 20, 256).IndexOf("ROOT#", StringComparison.OrdinalIgnoreCase) >= 0;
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

    public static bool On()
    {
        if (!Installed) return false;
        Config before = Active();
        if (Count(before, false) == 0) return false;
        savedPaths = before.paths;
        savedModes = before.modes;

        if (!Plug(true)) { Log.Write("virtual monitor plug failed"); return false; }
        if (!WaitFor(delegate { return Count(Active(), true) > 0; }))
        {
            SetDisplayConfig(0, null, 0, null, SDC_APPLY | SDC_TOPOLOGY_EXTEND);
            if (!WaitFor(delegate { return Count(Active(), true) > 0; })) { Log.Write("virtual monitor did not appear"); Off(); return false; }
        }

        Config now = Active();
        var only = new List<byte>();
        uint n = 0;
        for (int i = 0; i < now.np; i++)
        {
            if (!IsVirtual(now.paths, i)) continue;
            var p = new byte[PathSize];
            Array.Copy(now.paths, i * PathSize, p, 0, PathSize);
            BitConverter.GetBytes(uint.MaxValue).CopyTo(p, 12); // let Windows pick modes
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
        SetResolution(1920, 1080);
        return true;
    }

    static void SetResolution(int width, int height)
    {
        string device = new Displays().Primary;
        var dm = new DevMode();
        dm.size = (ushort)Marshal.SizeOf(typeof(DevMode));
        if (!EnumDisplaySettings(device, -1, ref dm)) return;
        dm.width = (uint)width;
        dm.height = (uint)height;
        dm.fields = 0x80000 | 0x100000;
        ChangeDisplaySettingsEx(device, ref dm, IntPtr.Zero, 0, IntPtr.Zero); // dynamic, not saved
    }

    // Screen.PrimaryScreen is cached until a message is processed, so ask Windows directly.
    class Displays
    {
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
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string device, int i, ref DisplayDevice d, int flags);

        public string Primary
        {
            get
            {
                var d = new DisplayDevice();
                d.size = Marshal.SizeOf(typeof(DisplayDevice));
                for (int i = 0; EnumDisplayDevices(null, i, ref d, 0); i++)
                    if ((d.flags & 4) != 0) return d.name;
                return null;
            }
        }
    }

    // Safe to call at any time, also from the watchdog thread.
    public static void Off()
    {
        if (savedPaths != null)
        {
            int result = SetDisplayConfig((uint)(savedPaths.Length / PathSize), savedPaths, (uint)(savedModes.Length / ModeSize),
                savedModes, SDC_APPLY | SDC_USE_SUPPLIED | SDC_ALLOW_CHANGES);
            if (result != 0) Log.Write("restore layout " + result);
            savedPaths = null;
        }
        Plug(false);
        if (!WaitFor(delegate { return Count(Active(), false) > 0; }))
        {
            Log.Write("physical monitor still off, forcing");
            SetDisplayConfig(0, null, 0, null, SDC_APPLY | SDC_TOPOLOGY_INTERNAL);
        }
    }

    public static string Describe()
    {
        Config c = Active();
        return "physical=" + Count(c, false) + " virtual=" + Count(c, true);
    }
}
