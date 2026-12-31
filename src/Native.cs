// DesktopBunny: the full list of Windows functions called directly.
// No network function, no keyboard or mouse hook, no screen capture.
using System;
using System.Runtime.InteropServices;
using System.Text;

// DLLs are only looked up in System32, never in the program folder.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace DesktopBunny
{
    internal static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct Point { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] public struct Size { public int Width, Height; }
        [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] public struct MonitorInfo { public int Bytes; public Rect Monitor, WorkArea; public uint Flags; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct Blend { public byte Op, Flags, Alpha, Format; }
        [StructLayout(LayoutKind.Sequential)]
        public struct BitmapHeader
        {
            public int Bytes, Width, Height; public short Planes, Bits;
            public int Compression, SizeImage, PpmX, PpmY, Colors, Important;
        }

        // Drawing the small transparent window
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UpdateLayeredWindow(IntPtr f, IntPtr screenDc, ref Point pos, ref Size t, IntPtr dc, ref Point src, int key, ref Blend blend, int mode);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr f, int mode);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr f, IntPtr after, int x, int y, int l, int h, uint flags);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapHeader e, uint usage, out IntPtr bits, IntPtr section, uint offset);

        // Mouse position (read only) and monitors
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out Point p);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(Point p, uint fallback);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfoW(IntPtr monitor, ref MonitorInfo info);
        [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);

        // Fullscreen detection: size and class of the window at the center of the monitor, never its title
        [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr f, uint type);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr f, out Rect r);
        [DllImport("user32.dll")] public static extern int GetWindowLongW(IntPtr f, int index);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassNameW(IntPtr f, StringBuilder s, int max);

        // Is the bunny's own menu open? (its own thread only)
        [StructLayout(LayoutKind.Sequential)] public struct ThreadInfo { public int Bytes, Flags; public IntPtr Active, Focus, Capture, Menu, MoveSize, Caret; public Rect Area; }
        [DllImport("user32.dll")] public static extern bool GetGUIThreadInfo(uint thread, ref ThreadInfo info);
        [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
        public static bool MenuIsOpen()
        {
            var i = new ThreadInfo { Bytes = Marshal.SizeOf(typeof(ThreadInfo)) };
            return GetGUIThreadInfo(GetCurrentThreadId(), ref i) && (i.Flags & 0x14) != 0;
        }

        // Process hardening
        [DllImport("kernel32.dll")] public static extern bool SetDefaultDllDirectories(uint flags);
        [DllImport("kernel32.dll")] public static extern bool SetProcessMitigationPolicy(int policy, ref uint flags, IntPtr bytes);

        /// <summary>Irreversible restrictions the program applies to itself at startup.</summary>
        public static void Harden()
        {
            SetDefaultDllDirectories(0x800);              // DLLs loaded from now on come from System32, never from the program folder
            uint v = 1;                                   // no child process
            SetProcessMitigationPolicy(13, ref v, (IntPtr)4);
            v = 1;                                        // no legacy extension-point plug-ins
            SetProcessMitigationPolicy(6, ref v, (IntPtr)4);
            v = 1 | 2 | 4;                                // no remote or low-integrity DLL, System32 first
            SetProcessMitigationPolicy(10, ref v, (IntPtr)4);
        }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")] public class ShellLink { }

        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        public interface IShellLink
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int max, IntPtr found, uint mode);
            void GetIDList(out IntPtr id);
            void SetIDList(IntPtr id);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int max);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int max);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int max);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetHotkey(out short t);
            void SetHotkey(short t);
            void GetShowCmd(out int m);
            void SetShowCmd(int m);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int max, out int i);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string s, int i);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string s, uint r);
            void Resolve(IntPtr f, uint mode);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string s);
        }
    }
}
