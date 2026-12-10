using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace UniversalDisplay.Capture;

internal static class CaptureTargets
{
    private const int ExtendedWindowStyle = -20;
    private const int ToolWindowStyle = 0x80;
    private const int AppWindowStyle = 0x40000;
    private const int CloakedAttribute = 14;
    private const uint PrimaryDisplayFlag = 1;

    public static IReadOnlyList<CaptureTarget> EnumerateWindows()
    {
        var windows = new List<CaptureTarget>();
        nint shell = GetShellWindow();
        if (!EnumWindows((window, _) =>
        {
            if (window == shell || !IsWindowVisible(window)) return true;
            int extendedStyle = GetWindowLong(window, ExtendedWindowStyle);
            if ((extendedStyle & ToolWindowStyle) != 0 && (extendedStyle & AppWindowStyle) == 0) return true;
            if (DwmGetWindowAttribute(window, CloakedAttribute, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return true;

            int titleLength = GetWindowTextLength(window);
            if (titleLength == 0 || GetWindowThreadProcessId(window, out int processId) == 0) return true;
            var title = new StringBuilder(titleLength + 1);
            if (GetWindowText(window, title, title.Capacity) == 0) return true;
            string label = title.ToString().Trim();
            if (label.Length != 0) windows.Add(new CaptureTarget(window, label, processId, false));
            return true;
        }, 0)) throw new Win32Exception();

        return windows.OrderBy(window => window.Title, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    public static IReadOnlyList<CaptureTarget> EnumerateMonitors()
    {
        var monitors = new List<(CaptureTarget Target, bool Primary)>();
        if (!EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
        {
            var information = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfo(monitor, ref information)) return true;
            bool primary = (information.Flags & PrimaryDisplayFlag) != 0;
            int width = information.Monitor.Right - information.Monitor.Left;
            int height = information.Monitor.Bottom - information.Monitor.Top;
            string title = $"{information.DeviceName} ({width} × {height}{(primary ? ", primary" : "")})";
            monitors.Add((new CaptureTarget(monitor, title, 0, true), primary));
            return true;
        }, 0)) throw new Win32Exception();

        return monitors.OrderByDescending(monitor => monitor.Primary)
            .ThenBy(monitor => monitor.Target.Title, StringComparer.OrdinalIgnoreCase)
            .Select(monitor => monitor.Target).ToArray();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect Monitor;
        public Rect Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private delegate bool WindowCallback(nint window, nint context);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private delegate bool MonitorCallback(nint monitor, nint deviceContext, nint bounds, nint context);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(WindowCallback callback, nint context);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumDisplayMonitors(nint deviceContext, nint clip, MonitorCallback callback, nint context);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo information);

    [DllImport("user32.dll")]
    private static extern nint GetShellWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW", ExactSpelling = true)]
    private static extern int GetWindowLong(nint window, int index);

    [DllImport("dwmapi.dll")]
    private static extern int DwmGetWindowAttribute(nint window, int attribute, out int value, int size);

    [DllImport("user32.dll", EntryPoint = "GetWindowTextLengthW", ExactSpelling = true)]
    private static extern int GetWindowTextLength(nint window);

    [DllImport("user32.dll", EntryPoint = "GetWindowTextW", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int GetWindowText(nint window, StringBuilder text, int length);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out int processId);
}
