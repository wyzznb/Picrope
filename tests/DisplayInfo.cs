using System;
using System.Runtime.InteropServices;
using System.Text;

// 显示模式探针：列出每块显示器的当前位置、分辨率与实际刷新率。
internal static class DisplayInfo
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    struct DISPLAY_DEVICE
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    [DllImport("user32.dll", CharSet = CharSet.Ansi)]
    static extern bool EnumDisplayDevices(string device, int index, ref DISPLAY_DEVICE info, int flags);
    [DllImport("user32.dll", CharSet = CharSet.Ansi)]
    static extern bool EnumDisplaySettings(string device, int mode, ref DEVMODE settings);

    [STAThread]
    public static void Main()
    {
        var output = new StringBuilder();
        for (int i = 0; ; i++)
        {
            var adapter = new DISPLAY_DEVICE { cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE)) };
            if (!EnumDisplayDevices(null, i, ref adapter, 0)) break;
            if ((adapter.StateFlags & 1) == 0) continue; // ATTACHED_TO_DESKTOP
            var mode = new DEVMODE { dmSize = (short)Marshal.SizeOf(typeof(DEVMODE)) };
            string name = adapter.DeviceName;
            bool ok = EnumDisplaySettings(name, -1, ref mode);
            output.AppendLine(name.Trim() + " | " + mode.dmPelsWidth + "x" + mode.dmPelsHeight
                + " @ " + (ok ? mode.dmDisplayFrequency : -1) + "Hz"
                + " | 位置=(" + mode.dmPositionX + "," + mode.dmPositionY + ")"
                + (mode.dmPositionX == 0 && mode.dmPositionY == 0 ? " | 主屏" : ""));
            // 该显示器支持的所有刷新率
            var rates = new StringBuilder();
            var probe = new DEVMODE { dmSize = (short)Marshal.SizeOf(typeof(DEVMODE)) };
            int last = -1;
            for (int m = 0; EnumDisplaySettings(name, m, ref probe); m++)
            {
                if (probe.dmPelsWidth == mode.dmPelsWidth && probe.dmPelsHeight == mode.dmPelsHeight
                    && probe.dmBitsPerPel == mode.dmBitsPerPel && probe.dmDisplayFrequency != last)
                {
                    rates.Append(probe.dmDisplayFrequency + " ");
                    last = probe.dmDisplayFrequency;
                }
            }
            output.AppendLine("  支持刷新率: " + rates);
        }
        Console.Write(output.ToString());
    }
}
