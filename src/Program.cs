// DesktopBunny: window, menu and settings.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("DesktopBunny")]
[assembly: AssemblyProduct("DesktopBunny")]
[assembly: AssemblyDescription("A little bunny that follows your mouse. Offline, no installation.")]
[assembly: AssemblyCopyright("MIT License")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace DesktopBunny
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            Native.Harden();
            bool first;
            using (var mutex = new Mutex(true, @"Local\DesktopBunny-7f1c", out first))
            {
                if (!first) return; // already running
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate { Application.Exit(); };
                using (var bunny = new BunnyWindow())
                {
                    Application.Run();
                }
                GC.KeepAlive(mutex);
            }
        }
    }

    /// <summary>Small transparent window that moves with the bunny. Every click passes through it.</summary>
    internal sealed class BunnyWindow : NativeWindow, IDisposable
    {
        static readonly int[] Sizes = { 112, 160, 230 }; // sprite side at 100 % scaling
        static readonly string[] SizeNames = { "small", "medium", "large" };

        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly NotifyIcon trayIcon = new NotifyIcon();
        readonly MenuItem[] sizeItems = new MenuItem[3];
        MenuItem pauseItem, startupItem;
        readonly Behavior bunny;
        readonly Sprites sprites;

        int size = 1;
        double lastTime, nextCheck;
        bool visible, hidden;
        int lastFrame = -1, lastX, lastY;
        int errors;
        Native.Point mouse;

        IntPtr dc, dib, oldBitmap;
        Bitmap canvas;
        Graphics graphics;
        int side;

        public BunnyWindow()
        {
            sprites = new Sprites(Resource("sprites.bin"));
            size = Settings.Load(SizeNames, 1);
            Native.GetCursorPos(out mouse);
            Native.MonitorInfo e = MonitorAt(mouse);
            bunny = new Behavior((e.Monitor.Left + e.Monitor.Right) / 2.0, e.WorkArea.Bottom - 20, Environment.TickCount);

            CreateHandle(new CreateParams
            {
                Caption = "DesktopBunny",
                Style = unchecked((int)0x80000000),                       // WS_POPUP
                // layered, click-through, no taskbar button, topmost, never activated
                ExStyle = 0x80000 | 0x20 | 0x80 | 0x8 | 0x08000000
            });
            CreateMenu();
            timer.Tick += delegate
            {
                // A failed frame is skipped. If nothing works any more, the bunny says so and closes.
                try { Tick(); errors = 0; }
                catch (Exception error)
                {
                    Release();
                    if (++errors < 40) return;
                    timer.Stop();
                    MessageBox.Show(Texts.DisplayFailed + "\n\n" + error.GetType().Name, "DesktopBunny", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    Application.Exit();
                }
            };
            timer.Interval = 15;
            timer.Start();
        }

        static Stream Resource(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }

        static Native.MonitorInfo MonitorAt(Native.Point p)
        {
            var i = new Native.MonitorInfo { Bytes = Marshal.SizeOf(typeof(Native.MonitorInfo)) };
            Native.GetMonitorInfoW(Native.MonitorFromPoint(p, 2), ref i);
            return i;
        }

        static double Dpi(Native.Point p)
        {
            uint x, y;
            return Native.GetDpiForMonitor(Native.MonitorFromPoint(p, 2), 0, out x, out y) == 0 && x > 0 ? x / 96.0 : 1;
        }

        void Tick()
        {
            double now = clock.Elapsed.TotalSeconds, dt = now - lastTime;
            lastTime = now;

            Native.Point p;
            if (Native.GetCursorPos(out p)) mouse = p; // denied on the lock screen: keep the last position
            var here = new Native.Point { X = (int)bunny.X, Y = (int)bunny.Y - 1 };

            if (now >= nextCheck)
            {
                nextCheck = now + 0.5;
                hidden = IsFullscreen(here);
                if (visible && !hidden) Native.SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10); // stay on top
            }

            int pixels = (int)Math.Round(Sizes[size] * Dpi(here));
            Native.Rect r = MonitorAt(mouse).Monitor;
            bunny.Waiting = Native.MenuIsOpen();
            bunny.Step(dt, mouse.X, mouse.Y, new Area(r.Left, r.Top, r.Right, r.Bottom), pixels);

            if (hidden)
            {
                if (visible) { Native.ShowWindow(Handle, 0); visible = false; }
                SetDelay(bunny.State == State.Run ? 30 : 250);
                return;
            }
            Render(pixels);
            SetDelay(bunny.FrameDelay);
        }

        void SetDelay(int ms) { if (timer.Interval != ms) timer.Interval = ms; }

        void Render(int pixels)
        {
            int index = Poses.Frame(bunny.Pose, bunny.Heading);
            int x = (int)Math.Round(bunny.X - pixels / 2.0), y = (int)Math.Round(bunny.Y - Sprites.Ground * pixels);
            bool redraw = index != lastFrame || pixels != side || bunny.Zzz > 0 || bunny.Hearts > 0;
            if (!redraw && visible && x == lastX && y == lastY) return; // nothing changed: no work

            if (pixels != side) Prepare(pixels);
            if (redraw)
            {
                Bitmap b = sprites.Get(index, pixels);
                graphics.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                graphics.DrawImageUnscaled(b, 0, 0);
                graphics.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceOver;
                if (bunny.Zzz > 0) Sprites.Snore(graphics, pixels, bunny.Heading, bunny.Zzz);
                if (bunny.Hearts > 0) Sprites.Hearts(graphics, pixels, bunny.Hearts);
                graphics.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
            }

            var pos = new Native.Point { X = x, Y = y };
            var t = new Native.Size { Width = pixels, Height = pixels };
            var zero = new Native.Point();
            var blend = new Native.Blend { Alpha = 255, Format = 1 };
            Native.UpdateLayeredWindow(Handle, IntPtr.Zero, ref pos, ref t, dc, ref zero, 0, ref blend, 2);
            if (!visible) { Native.ShowWindow(Handle, 8); visible = true; } // show without taking focus
            // Zzz or hearts require a clean redraw afterwards.
            lastFrame = bunny.Zzz > 0 || bunny.Hearts > 0 ? -1 : index; lastX = x; lastY = y;
        }

        void Prepare(int pixels)
        {
            Release();
            var e = new Native.BitmapHeader { Bytes = 40, Width = pixels, Height = -pixels, Planes = 1, Bits = 32 };
            IntPtr bits;
            dc = Native.CreateCompatibleDC(IntPtr.Zero);
            dib = Native.CreateDIBSection(dc, ref e, 0, out bits, IntPtr.Zero, 0);
            if (dib == IntPtr.Zero) throw new OutOfMemoryException();
            oldBitmap = Native.SelectObject(dc, dib);
            canvas = new Bitmap(pixels, pixels, pixels * 4, PixelFormat.Format32bppPArgb, bits);
            graphics = Graphics.FromImage(canvas);
            side = pixels;
        }

        void Release()
        {
            if (graphics != null) graphics.Dispose();
            if (canvas != null) canvas.Dispose();
            if (dc != IntPtr.Zero) { Native.SelectObject(dc, oldBitmap); Native.DeleteObject(dib); Native.DeleteDC(dc); }
            graphics = null; canvas = null; dc = dib = IntPtr.Zero; side = 0; lastFrame = -1;
        }

        /// <summary>True if a borderless window covers the whole monitor the bunny is on.</summary>
        static bool IsFullscreen(Native.Point here)
        {
            Native.Rect e = MonitorAt(here).Monitor, r;
            IntPtr f = Native.GetAncestor(Native.WindowFromPoint(new Native.Point { X = (e.Left + e.Right) / 2, Y = (e.Top + e.Bottom) / 2 }), 2);
            if (f == IntPtr.Zero || !Native.GetWindowRect(f, out r)) return false;
            if (r.Left > e.Left || r.Top > e.Top || r.Right < e.Right || r.Bottom < e.Bottom) return false;
            if ((Native.GetWindowLongW(f, -16) & 0x00C00000) == 0x00C00000) return false; // title bar: just a maximized window
            var className = new StringBuilder(64);
            Native.GetClassNameW(f, className, className.Capacity);
            string c = className.ToString();
            return c != "Progman" && c != "WorkerW"; // the desktop itself
        }

        void CreateMenu()
        {
            pauseItem = new MenuItem(Texts.Pause, delegate
            {
                pauseItem.Checked = bunny.Pause = !bunny.Pause;
            });
            startupItem = new MenuItem(Texts.StartWithWindows, delegate
            {
                try { Startup.Toggle(); }
                catch (Exception)
                {
                    MessageBox.Show(Texts.StartupDenied, "DesktopBunny", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            });
            string[] names = { Texts.Small, Texts.Medium, Texts.Large };
            for (int i = 0; i < 3; i++)
            {
                int choice = i;
                sizeItems[i] = new MenuItem(names[i], delegate { size = choice; Settings.Save(SizeNames[choice]); }) { RadioCheck = true };
            }
            var menu = new ContextMenu(new[]
            {
                new MenuItem(Texts.Size, sizeItems), pauseItem, startupItem, new MenuItem("-"),
                new MenuItem(Texts.Quit, delegate { Application.Exit(); })
            });
            menu.Popup += delegate
            {
                for (int i = 0; i < 3; i++) sizeItems[i].Checked = i == size;
                startupItem.Checked = Startup.Enabled;
            };

            trayIcon.Icon = new Icon(Resource("bunny.ico"), SystemInformation.SmallIconSize);
            trayIcon.Text = Texts.TrayTip;
            trayIcon.ContextMenu = menu;
            trayIcon.Visible = true;
        }

        public void Dispose()
        {
            timer.Dispose();
            trayIcon.Visible = false;
            trayIcon.Dispose();
            DestroyHandle();
            Release();
            sprites.Dispose();
        }
    }

    /// <summary>The only file the bunny writes: DesktopBunny.ini, next to the program, when the size changes.</summary>
    internal static class Settings
    {
        static string FilePath { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DesktopBunny.ini"); } }

        public static int Load(string[] names, int fallback)
        {
            try
            {
                using (var f = new StreamReader(FilePath))
                {
                    var buffer = new char[64];
                    int n = f.Read(buffer, 0, buffer.Length);
                    int i = Array.IndexOf(names, new string(buffer, 0, n).Replace("size=", "").Trim());
                    return i < 0 ? fallback : i;
                }
            }
            catch (Exception) { return fallback; }
        }

        public static void Save(string name)
        {
            try { File.WriteAllText(FilePath, "size=" + name + "\r\n"); }
            catch (Exception) { } // read-only folder: the choice lasts until exit
        }
    }

    /// <summary>Optional shortcut in the user's Startup folder. Never the registry, never a scheduled task.</summary>
    internal static class Startup
    {
        static string LinkPath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "DesktopBunny.lnk"); } }
        static string ExePath { get { return Assembly.GetExecutingAssembly().Location; } }

        public static bool Enabled
        {
            get
            {
                if (!File.Exists(LinkPath)) return false;
                object o = null;
                try
                {
                    o = new Native.ShellLink();
                    ((IPersistFile)o).Load(LinkPath, 0);
                    var target = new StringBuilder(1024);
                    ((Native.IShellLink)o).GetPath(target, target.Capacity, IntPtr.Zero, 0);
                    return string.Equals(target.ToString(), ExePath, StringComparison.OrdinalIgnoreCase);
                }
                catch (Exception) { return false; }
                finally { if (o != null) Marshal.FinalReleaseComObject(o); }
            }
        }

        public static void Toggle()
        {
            if (Enabled) { File.Delete(LinkPath); return; }
            object o = new Native.ShellLink();
            try
            {
                var l = (Native.IShellLink)o;
                l.SetPath(ExePath);
                l.SetWorkingDirectory(Path.GetDirectoryName(ExePath));
                l.SetDescription("DesktopBunny");
                ((IPersistFile)o).Save(LinkPath, true);
            }
            finally { Marshal.FinalReleaseComObject(o); }
        }
    }
}
