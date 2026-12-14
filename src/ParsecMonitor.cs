// Parsec Virtual Display driver protocol (nomi-san/parsec-vdd): 32-byte input, DWORD output.
// The driver drops the monitor when pings stop, so a killed or crashed app gives the screen back by itself.
using System;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

static class ParsecMonitor
{
    const uint IoctlAdd = 0x0022e004, IoctlRemove = 0x0022a008, IoctlPing = 0x0022a00c;
    static readonly Guid Interface = new Guid("00b41627-04c4-429e-a26e-0265cf50c8fa");

    [StructLayout(LayoutKind.Sequential)] struct IfData { public int size; public Guid cls; public int flags; public IntPtr reserved; }

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid g, string e, IntPtr h, int flags);
    [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr dev, ref Guid g, int i, ref IfData d);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref IfData d, IntPtr detail, int size, out int needed, IntPtr dev);
    [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint disposition, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] input, int inSize, IntPtr output, int outSize, out int returned, IntPtr overlapped);

    static SafeFileHandle device;
    static Thread pinger;
    static volatile bool added;
    static int index;

    public static bool Installed { get { return DevicePath() != null; } }

    static string DevicePath()
    {
        Guid g = Interface;
        IntPtr set = SetupDiGetClassDevs(ref g, null, IntPtr.Zero, 0x12); // present | device interface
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

    static int Control(uint code, int displayIndex)
    {
        var input = new byte[32];
        input[1] = (byte)displayIndex; // 16-bit big endian
        IntPtr output = Marshal.AllocHGlobal(4);
        try
        {
            int returned;
            return DeviceIoControl(device, code, input, input.Length, output, 4, out returned, IntPtr.Zero) ? Marshal.ReadInt32(output) : -1;
        }
        finally { Marshal.FreeHGlobal(output); }
    }

    public static bool Add()
    {
        if (added) return true;
        string path = DevicePath();
        if (path == null) return false;
        device = CreateFile(path, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
        if (device.IsInvalid) return false;
        index = Control(IoctlAdd, 0);
        if (index < 0) { device.Dispose(); return false; }

        added = true;
        pinger = new Thread(delegate() { while (added) { Control(IoctlPing, 0); Thread.Sleep(60); } });
        pinger.IsBackground = true;
        pinger.Start();
        return true;
    }

    public static void Remove()
    {
        if (!added) return;
        added = false;
        pinger.Join(1000);
        Control(IoctlRemove, index);
        device.Dispose();
    }
}
