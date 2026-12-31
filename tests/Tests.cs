// Automatic tests: behavior, sprites, texts and attack surface. Exit code 0 when everything passes.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace DesktopBunny
{
    internal static class Tests
    {
        static int failed;
        static readonly Area Screen = new Area(0, 0, 1920, 1080);

        static void Check(bool ok, string name)
        {
            Console.WriteLine((ok ? "PASS " : "FAIL ") + name);
            if (!ok) failed++;
        }

        static void Run(Behavior b, double seconds, double x, double y, Area area, double size = 160)
        {
            for (double t = 0; t < seconds; t += 0.016) b.Step(0.016, x, y, area, size);
        }

        static double Distance(Behavior b, double x, double y) { return Math.Sqrt(Math.Pow(b.X - x, 2) + Math.Pow(b.Y - y, 2)); }

        static int Main(string[] args)
        {
            Following();
            Resting();
            Monitors();
            Robustness();
            Drawing();
            Languages();
            if (args.Length > 0) AttackSurface(args[0]);
            Console.WriteLine(failed == 0 ? "ALL PASSED" : failed + " FAILED");
            return failed;
        }

        static void Following()
        {
            foreach (int size in new[] { 112, 160, 200, 240, 345 })
            {
                var b = new Behavior(960, 900, 1);
                Run(b, 5, 400, 400, Screen, size);
                double d = Distance(b, 400, 400);
                Check(d > 40 * size / 160 && d < 66 * size / 160, "stops next to the cursor, size " + size + " (" + d.ToString("0") + " px)");
            }

            var chaser = new Behavior(400, 500, 1);
            double worst = 0;
            for (int i = 0; i < 900; i++)
            {
                double x = 400 + i * 1.5, y = 500 + 200 * Math.Sin(i / 60.0);
                chaser.Step(0.016, x, y, Screen, 160);
                if (i > 60) worst = Math.Max(worst, Distance(chaser, x, y));
            }
            Check(worst < 80, "keeps up with a normal mouse (worst " + worst.ToString("0") + " px)");

            var fast = new Behavior(100, 900, 1);
            double elapsed = 0;
            while (Distance(fast, 1800, 200) > 70 && elapsed < 5) { fast.Step(0.016, 1800, 200, Screen, 160); elapsed += 0.016; }
            Check(elapsed < 1.3, "crosses the screen in under 1.3 s");
        }

        static void Resting()
        {
            var b = new Behavior(960, 900, 1);
            Run(b, 5, 400, 400, Screen);
            double x0 = b.X;
            Run(b, 6, 400, 400, Screen);
            Check(b.State != State.Sleep, "awake after 11 s");
            Run(b, 10, 400, 400, Screen);
            bool sleeping = b.Pose >= Poses.SleepCurled && b.Pose < Poses.Binky || b.Pose == Poses.SleepStretched || b.Pose == Poses.SleepStretched + 1;
            Check(b.State == State.Sleep && b.Zzz > 0 && sleeping, "asleep with Zzz after 21 s at most");
            Check(Math.Abs(b.X - x0) < 1, "does not move while sleeping");
            Run(b, 0.35, 900, 400, Screen);
            Check(b.State == State.Run, "wakes up and runs in under 0.35 s");
            Run(b, 3, 900, 400, Screen);
            Check(Distance(b, 900, 400) < 66, "reaches the cursor after waking up");

            var idle = new Behavior(300, 300, 3);
            var seen = new HashSet<int>();
            for (int i = 0; i < 200000; i++)
            {
                double p = 340 + (i / 300 % 2) * 6;
                idle.Step(0.016, p, p, Screen, 160);
                seen.Add(idle.Pose);
            }
            Check(Enumerable.Range(Poses.Idle, Poses.SleepStretched - Poses.Idle).Concat(Enumerable.Range(Poses.Binky, 12)).All(seen.Contains), "every resting gesture shows up");
            Check(Distance(idle, 340, 340) < 75, "a tiny mouse movement does not make it leave");

            var petted = new Behavior(600, 600, 4);
            bool hearts = false;
            for (int i = 0; i < 200; i++) { petted.Step(0.016, 600 + i % 5, 590, Screen, 160); hearts |= petted.Hearts > 0; }
            Check(hearts && Math.Abs(petted.X - 600) < 5, "petting shows hearts and it stays put");
            Run(petted, 0.3, 900, 590, Screen);
            Check(petted.Hearts == 0, "hearts stop when the mouse leaves");

            var positions = new HashSet<bool>();
            for (int seed = 0; seed < 12; seed++)
            {
                var n = new Behavior(600, 600, seed);
                Run(n, 26, 640, 600, Screen);
                positions.Add(n.Pose < Poses.Curl1);
            }
            Check(positions.Count == 2, "sleeps either curled up or stretched out");

            var paused = new Behavior(960, 900, 1) { Pause = true };
            Run(paused, 30, 100, 100, Screen);
            Check(paused.X == 960 && paused.State == State.Sit, "pause: sits still");
            paused.Pause = false;
            Run(paused, 6, 100, 100, Screen);
            Check(Distance(paused, 100, 100) < 66, "follows again after the pause");

            var waiting = new Behavior(960, 900, 1) { Waiting = true };
            Run(waiting, 5, 100, 100, Screen);
            Check(waiting.X == 960, "does not move while its menu is open");
        }

        static void Monitors()
        {
            foreach (var area in new[] { new Area(1920, 0, 4480, 1440), new Area(-1280, -200, 0, 824) })
            {
                var b = new Behavior(960, 900, 1);
                double x = (area.Left + area.Right) / 2, y = (area.Top + area.Bottom) / 2;
                Run(b, 6, x, y, area);
                Check(Distance(b, x, y) < 66, "reaches a second monitor (origin " + area.Left + ")");
            }
            foreach (int x in new[] { 0, 1919 })
                foreach (int y in new[] { 0, 1079 })
                {
                    var b = new Behavior(960, 600, 1);
                    Run(b, 5, x, y, Screen);
                    Check(b.X >= 38 && b.X <= 1882 && b.Y >= 59 && b.Y <= 1063, "stays visible in corner " + x + "," + y);
                }
        }

        static void Robustness()
        {
            var woken = new Behavior(960, 600, 1);
            woken.Step(3600, 100, 100, Screen, 160);
            Check(Distance(woken, 960, 600) < 330, "no teleporting after one hour of standby");

            var random = new Random(5);
            var b = new Behavior(960, 600, 9);
            var frames = new HashSet<int>();
            bool valid = true;
            double x = 0, y = 0;
            for (int i = 0; i < 400000; i++)
            {
                if (i % (i < 200000 ? 40 : 1500) == 0) { x = random.Next(1920); y = random.Next(1080); }
                b.Step(random.NextDouble() * 0.05, x, y, Screen, 160);
                int frame = Poses.Frame(b.Pose, b.Heading);
                frames.Add(frame);
                if (frame < 0 || frame >= Poses.Total || double.IsNaN(b.X) || double.IsNaN(b.Heading) || b.X < 0 || b.X > 1920 || b.Y < 0 || b.Y > 1080) valid = false;
            }
            Check(valid, "400,000 random steps without an invalid value or leaving the screen");
            Check(frames.Count > 380, frames.Count + " of " + Poses.Total + " frames used");
        }

        static void Drawing()
        {
            bool ordered = true;
            for (int pose = 0, k = 0; pose < Poses.Count; pose++)
                for (int d = 0; d < Poses.Directions(pose); d++, k++)
                    if (Poses.Frame(pose, Poses.Directions(pose) == 5 ? d * 45 : d * 360.0 / Poses.Directions(pose)) != k) ordered = false;
            Check(ordered, "poses and directions match the sprite order");

            string failure = null;
            int drawn = 0;
            using (var sprites = new Sprites(Assembly.GetExecutingAssembly().GetManifestResourceStream("sprites.bin")))
                foreach (int size in new[] { 112, 160, 240, 460 })
                    for (int k = 0; k < Poses.Total && failure == null; k++)
                        try
                        {
                            Bitmap bitmap = sprites.Get(k, size);
                            drawn++;
                            int opaque = 0;
                            for (int i = 0; i < 200; i++)
                                if (bitmap.GetPixel(size / 4 + (i * 37) % (size / 2), size / 4 + (i * 53) % (size / 2)).A > 200) opaque++;
                            if (opaque < 30 || bitmap.GetPixel(1, 1).A > 0) failure = "suspicious frame " + k;
                            if (k != 200) continue;
                            using (var g = Graphics.FromImage(bitmap))
                                for (double t = 0.01; t < 30; t += 0.07) { Sprites.Snore(g, size, t * 20, t); Sprites.Hearts(g, size, t); }
                        }
                        catch (Exception error) { failure = k + ": " + error; }
            Check(failure == null, drawn + " frames drawn without error" + (failure == null ? "" : ": " + failure));
        }

        static void Languages()
        {
            var texts = typeof(Texts).GetProperties(BindingFlags.Public | BindingFlags.Static);
            Texts.French = false;
            var english = texts.Select(p => (string)p.GetValue(null, null)).ToArray();
            Texts.French = true;
            var french = texts.Select(p => (string)p.GetValue(null, null)).ToArray();
            Check(texts.Length == 10 && english.Concat(french).All(s => !string.IsNullOrEmpty(s)), "every text exists in English and French");
            Check(english.All(s => s.All(c => c < 128)) && Texts.Quit == "Quitter", "each language shows its own texts");
            Check(Texts.TrayTip.Length < 64, "the tray tooltip fits the Windows limit");
        }

        static void AttackSurface(string path)
        {
            var references = Assembly.ReflectionOnlyLoadFrom(Path.GetFullPath(path)).GetReferencedAssemblies().Select(r => r.Name).OrderBy(r => r).ToArray();
            Console.WriteLine("     references: " + string.Join(", ", references));
            var allowed = new[] { "mscorlib", "System", "System.Core", "System.Drawing", "System.Windows.Forms" };
            Check(references.All(allowed.Contains), "only components that ship with Windows");

            Encoding latin = Encoding.GetEncoding(28591);
            string program = latin.GetString(File.ReadAllBytes(path));
            string[] forbidden =
            {
                "System.Net", "Socket", "WebClient", "HttpWeb", "WinHttp", "wininet", "ws2_32", "urlmon", "https://",
                "SetWindowsHookEx", "GetAsyncKeyState", "GetKeyState", "GetKeyboardState", "RegisterRawInput", "RegisterHotKey", "SendInput",
                "BitBlt", "CopyFromScreen", "PrintWindow", "GetWindowText", "Clipboard", "Microsoft.Win32", "RegistryKey",
                "ProcessStartInfo", "CreateProcess", "ShellExecute", "OpenProcess", "ReadProcessMemory", "WriteProcessMemory", "VirtualAlloc", "LoadLibrary"
            };
            foreach (string s in forbidden)
                Check(!program.Contains(s) && !program.Contains(latin.GetString(Encoding.Unicode.GetBytes(s))), "not in the program: " + s);
        }
    }
}
