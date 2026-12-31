// DesktopBunny: reads and scales the sprites (sprites.bin, embedded in the program).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace DesktopBunny
{
    /// <summary>Pose numbers in sprites.bin. Same order as art/render.py.</summary>
    internal static class Poses
    {
        public const int Run = 0, Idle = 8, Blink = 9,
            Scratch = 10, Pat = 13, Sniff = 16, StandUp = 18,
            Rise1 = 20, Rise2 = 21, Sit = 22, SitBlink = 23, LookLeft = 24, LookRight = 25, Wash = 26, Ears = 29,
            Nibble = 32, LieDown = 38, Stretch = 39, SleepStretched = 40, Curl1 = 42, Curl2 = 43, SleepCurled = 44, Binky = 47, Flop = 55, Count = 59;

        public static int Directions(int pose) { return pose < Scratch ? 16 : pose < Rise1 ? 8 : 5; }

        /// <summary>Frame number. Heading in degrees: 0 is right, 90 is down.</summary>
        public static int Frame(int pose, double heading)
        {
            int start = pose <= Scratch ? pose * 16 : pose <= Rise1 ? Scratch * 16 + (pose - Scratch) * 8 : Scratch * 16 + (Rise1 - Scratch) * 8 + (pose - Rise1) * 5;
            heading = ((heading % 360) + 360) % 360;
            int d = Directions(pose);
            if (d == 5) return start + (int)Math.Round(Face(heading) / 45);
            return start + (int)Math.Round(heading * d / 360) % d;
        }

        /// <summary>Closest heading that shows the face, from 0 to 180. Used when sitting and sleeping.</summary>
        public static double Face(double heading)
        {
            heading = ((heading % 360) + 360) % 360;
            if (heading > 180) heading = heading >= 270 ? 45 : 135;
            return Math.Round(heading / 45) * 45;
        }

        public static int Total { get { return Scratch * 16 + (Rise1 - Scratch) * 8 + (Count - Rise1) * 5; } }
    }

    internal sealed class Sprites : IDisposable
    {
        public const float Ground = 0.70f; // ground height in the sprite, from 0 to 1
        readonly byte[] data;
        readonly int count, side;
        readonly Dictionary<int, Bitmap> ready = new Dictionary<int, Bitmap>();
        int size;

        public Sprites(Stream stream)
        {
            data = new byte[stream.Length];
            for (int read = 0, n; read < data.Length; read += n)
                if ((n = stream.Read(data, read, data.Length - read)) <= 0) throw new EndOfStreamException();
            if (data.Length < 12 || BitConverter.ToInt32(data, 0) != 0x314E5542) throw new InvalidDataException();
            count = BitConverter.ToInt32(data, 4);
            side = BitConverter.ToInt32(data, 8);
            if (count != Poses.Total) throw new InvalidDataException();
        }

        /// <summary>Sprite at the requested size. Prepared sprites are kept in memory.</summary>
        public Bitmap Get(int index, int pixels)
        {
            if (pixels != size) { Clear(); size = pixels; }
            Bitmap b;
            if (ready.TryGetValue(index, out b)) return b;
            int start = BitConverter.ToInt32(data, 12 + 4 * index);
            int end = index + 1 < count ? BitConverter.ToInt32(data, 16 + 4 * index) : data.Length;
            b = new Bitmap(pixels, pixels, PixelFormat.Format32bppPArgb);
            using (var m = new MemoryStream(data, start, end - start, false))
            using (var source = new Bitmap(m))
            using (var g = Graphics.FromImage(b))
            using (var edges = new ImageAttributes())
            {
                edges.SetWrapMode(WrapMode.TileFlipXY);
                g.CompositingMode = CompositingMode.SourceCopy;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(source, new Rectangle(0, 0, pixels, pixels), 0, 0, side, side, GraphicsUnit.Pixel, edges);
            }
            ready[index] = b;
            return b;
        }

        void Clear()
        {
            foreach (var b in ready.Values) b.Dispose();
            ready.Clear();
        }

        public void Dispose() { Clear(); }

        /// <summary>Small hearts that rise while the mouse pets the bunny.</summary>
        public static void Hearts(Graphics g, float pixels, double t)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float k = pixels / 160f;
            for (int i = 0; i < 3; i++)
            {
                double age = t - i * 0.55;
                if (age < 0) continue;
                float u = (float)((age / 1.65) % 1.0), strength = u < 0.15f ? u / 0.15f : u > 0.65f ? (1 - u) / 0.35f : 1f;
                float c = (4.2f + 2.4f * u) * k, x = pixels / 2 + ((i - 1) * 15 + (float)Math.Sin(u * 6 + i * 2) * 3) * k, y = pixels * 0.38f - 34 * u * k;
                using (var shape = new GraphicsPath())
                using (var fill = new SolidBrush(Color.FromArgb((int)(255 * strength), 240, 104, 128)))
                using (var outline = new Pen(Color.FromArgb((int)(220 * strength), 255, 250, 242), 2.4f * k))
                {
                    shape.AddBezier(x, y + c, x - 1.9f * c, y - 0.2f * c, x - 0.9f * c, y - 1.5f * c, x, y - 0.45f * c);
                    shape.AddBezier(x, y - 0.45f * c, x + 0.9f * c, y - 1.5f * c, x + 1.9f * c, y - 0.2f * c, x, y + c);
                    shape.CloseFigure();
                    outline.LineJoin = LineJoin.Round;
                    g.DrawPath(outline, shape);
                    g.FillPath(fill, shape);
                }
            }
        }

        /// <summary>Two Zs that rise during sleep.</summary>
        public static void Snore(Graphics g, float pixels, double heading, double t)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float k = pixels / 160f, x = pixels / 2 + (Poses.Face(heading) > 90 ? -13 : 15) * k, y = pixels * 0.42f;
            for (int i = 0; i < 2; i++)
            {
                float u = (float)((t / 2.8 + i * 0.5) % 1.0), strength = u < 0.2f ? u / 0.2f : u > 0.7f ? (1 - u) / 0.3f : 1f;
                float c = (2.6f + 3.6f * u) * k, zx = x + (6 * u + (float)Math.Sin(u * 7) * 1.6f) * k, zy = y - 30 * u * k;
                var pts = new[] { new PointF(zx - c, zy - c), new PointF(zx + c, zy - c), new PointF(zx - c, zy + c), new PointF(zx + c, zy + c) };
                using (var outline = new Pen(Color.FromArgb((int)(215 * strength), 255, 250, 242), 4.2f * k))
                using (var stroke = new Pen(Color.FromArgb((int)(255 * strength), 72, 74, 98), 1.8f * k))
                {
                    outline.LineJoin = stroke.LineJoin = LineJoin.Round;
                    outline.StartCap = outline.EndCap = stroke.StartCap = stroke.EndCap = LineCap.Round;
                    g.DrawLines(outline, pts);
                    g.DrawLines(stroke, pts);
                }
            }
        }
    }
}
