// DesktopBunny: behavior. No dependency on Windows, so it can be tested on its own.
using System;

namespace DesktopBunny
{
    internal struct Area
    {
        public double Left, Top, Right, Bottom;
        public Area(double left, double top, double right, double bottom) { Left = left; Top = top; Right = right; Bottom = bottom; }
    }

    internal enum State { Idle, Run, Scratch, Pat, Sniff, StandUp, Sit, Wash, Ears, Stretch, Nibble, Flop, Binky, Petted, Sleep }

    internal sealed class Behavior
    {
        public const double SleepAfter = 12.0; // seconds without mouse movement
        const double RadiusX = 50, RadiusY = 44;   // distance to the cursor, for a 160-pixel sprite
        const double Margin = 14;                 // keeps a tiny mouse movement from starting a run
        const double StrideLength = 115;               // distance covered by one run cycle

        readonly Random random;
        public State State { get; private set; }
        /// <summary>Point on the ground under the bunny, in screen pixels.</summary>
        public double X { get; private set; }
        public double Y { get; private set; }
        /// <summary>Body direction in degrees: 0 is right, 90 is down.</summary>
        public double Heading { get; private set; }
        public int Pose { get; private set; }
        /// <summary>Sleep time for the Zzz, 0 when not deeply asleep.</summary>
        public double Zzz { get; private set; }
        /// <summary>Time spent being petted, otherwise 0.</summary>
        public double Hearts { get; private set; }
        public bool Pause { get; set; }
        /// <summary>True while the menu is open, so the bunny does not sit on the options.</summary>
        public bool Waiting { get; set; }

        double time, stateTime, lastMove, mouseX = double.NaN, mouseY, speed, phase, nextGesture = 0.5, nextBlink = 2, waking, hover;
        int glance;
        bool sprawled;
        State lastGesture, previousGesture;

        public Behavior(double x, double y, int seed)
        {
            random = new Random(seed);
            X = x; Y = y; Heading = 90; Pose = Poses.Idle;
        }

        /// <summary>Delay before the next frame, in milliseconds: short when running, long at rest.</summary>
        public int FrameDelay
        {
            get
            {
                switch (State)
                {
                    case State.Run: return 15;
                    case State.Sleep: return 80;
                    case State.Binky:
                    case State.Petted: return 25;
                    default: return 33;
                }
            }
        }

        void Enter(State e) { State = e; stateTime = 0; }
        static double Clamp(double v, double min, double max) { return max < min ? (min + max) / 2 : Math.Max(min, Math.Min(max, v)); }
        static double AngleDelta(double a, double b) { return ((b - a) % 360 + 540) % 360 - 180; }

        void Turn(double target, double maxSpeed, double dt)
        {
            double e = AngleDelta(Heading, target);
            Heading = (Heading + Clamp(e, -maxSpeed * dt, maxSpeed * dt) + 360) % 360;
        }

        /// <param name="dt">elapsed seconds</param>
        /// <param name="area">monitor the mouse is on</param>
        /// <param name="size">side of the bunny sprite, in pixels</param>
        public void Step(double dt, double cx, double cy, Area area, double size)
        {
            dt = Clamp(dt, 0, 0.1); // no teleporting after the PC wakes up
            time += dt; stateTime += dt;
            if (double.IsNaN(mouseX) || Math.Abs(cx - mouseX) > 2 || Math.Abs(cy - mouseY) > 2)
            {
                mouseX = cx; mouseY = cy; lastMove = time;
            }

            // Goal: right next to the cursor, inside the monitor the mouse is on.
            double k = size / 160, dx = cx - X, dy = cy - Y, angle = Math.Atan2(dy, dx), dist = Math.Sqrt(dx * dx + dy * dy);
            double c = Math.Cos(angle) / RadiusX, s = Math.Sin(angle) / RadiusY, radius = k / Math.Sqrt(c * c + s * s);
            double goalX = X, goalY = Y;
            if (dist > radius) { goalX = cx - Math.Cos(angle) * radius; goalY = cy - Math.Sin(angle) * radius; }
            goalX = Clamp(goalX, area.Left + size * 0.26, area.Right - size * 0.26);
            goalY = Clamp(goalY, area.Top + size * 0.40, area.Bottom - size * 0.12);
            double rx = goalX - X, ry = goalY - Y, remaining = Math.Sqrt(rx * rx + ry * ry);
            bool leaves = !Pause && !Waiting && remaining > Margin * k;
            double toCursor = angle * 180 / Math.PI;
            Zzz = 0; Hearts = 0;

            // Mouse resting on the bunny: petting starts after half a second.
            double hx = (cx - X) / (30 * k), hy = (cy - Y + 14 * k) / (26 * k);
            hover = hx * hx + hy * hy < 1 ? hover + dt : 0;
            bool petting = hover > 0.5 && State != State.Run && State != State.Sleep && State != State.Binky && !Pause && !Waiting;

            if (State == State.Run) RunStep(dt, rx, ry, remaining, k, toCursor);
            else if (State == State.Sleep)
            {
                if (Pause || time - lastMove < 0.5) { waking = 0.16; Enter(State.Idle); }
            }
            else if (petting && time - lastMove < SleepAfter) { if (State != State.Petted) Enter(State.Petted); }
            else if (State == State.Petted) { Enter(State.Idle); nextGesture = 2; }
            else if (leaves && waking <= 0 && State != State.Binky) { speed = 120 * k; Enter(State.Run); RunStep(dt, rx, ry, remaining, k, toCursor); }
            else if (!Pause && time - lastMove >= SleepAfter && (State == State.Idle || Done)) { sprawled = random.Next(2) == 0; Enter(State.Sleep); }
            else if (Pause && State != State.Sit) Enter(State.Sit);
            else if (State == State.Idle)
            {
                if (dist > radius * 0.5) Turn(toCursor, 420, dt);
                if (stateTime > nextGesture) PickGesture();
            }
            else if (!Pause && Done) { Enter(State.Idle); nextGesture = 4 + random.NextDouble() * 4; }

            if (waking > 0) waking -= dt;
            Animate(dt, dist > radius * 0.5 ? toCursor : Heading);
        }

        void RunStep(double dt, double rx, double ry, double remaining, double k, double toCursor)
        {
            if (Pause || Waiting || remaining < 1.5 * k)
            {
                speed = 0; Enter(State.Idle); nextGesture = 1.2 + random.NextDouble() * 2.5; return;
            }
            // The farther away, the faster it runs, so it never falls behind.
            double wanted = Clamp(remaining * 8.5, 70 * k, 3200 * k);
            speed += (wanted - speed) * (1 - Math.Exp(-14 * dt));
            double stride = Math.Min(remaining, speed * dt);
            X += rx / remaining * stride; Y += ry / remaining * stride;
            phase = (phase + Math.Min(speed / (StrideLength * k), 5.5) * dt) % 1;
            if (remaining > 5 * k) Turn(Math.Atan2(ry, rx) * 180 / Math.PI, 900, dt); else Turn(toCursor, 500, dt);
        }

        double Duration
        {
            get
            {
                switch (State)
                {
                    case State.Scratch: return 1.45;
                    case State.Pat: return 1.9;
                    case State.Sniff: return 1.7;
                    case State.StandUp: return 1.9;
                    case State.Wash: return 3.2;
                    case State.Ears: return 3.4;
                    case State.Sit: return 4.4;
                    case State.Stretch: return 5.0;
                    case State.Nibble: return 4.6;
                    case State.Flop: return 5.4;
                    case State.Binky: return 0.72;
                    default: return double.MaxValue;
                }
            }
        }
        bool Done { get { return stateTime > Duration; } }

        void PickGesture()
        {
            State g;
            do
            {
                int r = random.Next(100); // games and washing often, surprises now and then
                g = r < 14 ? State.Scratch : r < 26 ? State.Pat : r < 38 ? State.Sniff : r < 48 ? State.StandUp : r < 60 ? State.Sit
                    : r < 70 ? State.Wash : r < 79 ? State.Ears : r < 84 ? State.Stretch : r < 90 ? State.Flop : r < 95 ? State.Nibble : State.Binky;
            } while (g == lastGesture || g == previousGesture);
            previousGesture = lastGesture; lastGesture = g;
            glance = random.Next(2);
            Enter(g);
        }

        /// <summary>Three-quarter view, left or right: the best angle for ear cleaning and flops.</summary>
        double SideView() { return Poses.Face(Heading) > 90 ? 135 : 45; }

        static int PingPong(double t) { return new[] { 0, 1, 2, 1 }[(int)t % 4]; } // back and forth over three frames

        void Animate(double dt, double toCursor)
        {
            bool blink = time > nextBlink;
            if (time > nextBlink + 0.13) { nextBlink = time + 2.2 + random.NextDouble() * 3.4; blink = false; }

            switch (State)
            {
                case State.Run:
                    Pose = Poses.Run + (int)(phase * 8) % 8;
                    return;
                case State.Scratch:
                    Turn(toCursor, 420, dt);
                    Pose = Poses.Scratch + PingPong(stateTime / 0.085);
                    return;
                case State.Pat: // two light pats, a pause, two more
                    Turn(toCursor, 420, dt);
                    double f = stateTime % 0.95;
                    Pose = Poses.Pat + (f < 0.6 ? PingPong(f / 0.075) : 0);
                    return;
                case State.Sniff:
                    Turn(toCursor, 420, dt);
                    Pose = Poses.Sniff + (int)(stateTime / 0.11) % 2;
                    return;
                case State.StandUp:
                    Turn(toCursor, 420, dt);
                    Pose = stateTime < 0.1 || Duration - stateTime < 0.1 ? Poses.Sniff : Poses.StandUp + (int)(stateTime / 0.2) % 2;
                    return;
                case State.Binky:
                    Pose = Poses.Binky + Math.Min(7, (int)(stateTime / 0.09));
                    return;
                case State.Flop: // drops onto its side at once, then enjoys it
                    double r = Duration - stateTime;
                    Turn(SideView(), 700, dt);
                    Pose = Poses.Flop + (stateTime < 0.08 || r < 0.12 ? 0 : stateTime < 0.17 || r < 0.24 ? 1 : 2 + (Math.Cos(stateTime * 2) < 0 ? 1 : 0));
                    return;
                case State.Petted:
                    Pose = Poses.Blink;
                    Hearts = stateTime + 0.001;
                    return;
                case State.Stretch:
                    Turn(Poses.Face(Heading), 300, dt);
                    Pose = stateTime < 0.16 || Duration - stateTime < 0.16 ? Poses.LieDown : blink ? Poses.SleepStretched : Poses.Stretch;
                    return;
                case State.Sleep:
                    Turn(Poses.Face(Heading), 200, dt);
                    if (sprawled && stateTime >= 0.18)
                    {
                        Pose = stateTime < 0.5 ? Poses.Stretch : Poses.SleepStretched + (Math.Cos((stateTime - 0.5) * 2) < 0 ? 1 : 0);
                        if (stateTime > 1.2) Zzz = stateTime - 1.2 + 0.001;
                    }
                    else if (stateTime < 0.18) Pose = sprawled ? Poses.LieDown : Poses.Curl1;
                    else if (stateTime < 0.36) Pose = Poses.Curl2;
                    else
                    {
                        Pose = Poses.SleepCurled + (int)Math.Round((1 - Math.Cos((stateTime - 0.36) * 2)) );
                        if (stateTime > 1.2) Zzz = stateTime - 1.2 + 0.001;
                    }
                    return;
                case State.Sit:
                case State.Wash:
                case State.Ears:
                case State.Nibble:
                    Turn(State == State.Ears ? SideView() : Poses.Face(Heading), 300, dt);
                    double t = stateTime, end = Duration - t;
                    if (Pause) { end = 9; if (t > 4.4) t = 0.3 + (t - 0.3) % 7.0; }
                    if (t < 0.12 || end < 0.12) Pose = Poses.Rise1;
                    else if (t < 0.24 || end < 0.24) Pose = Poses.Rise2;
                    else if (State == State.Wash) Pose = Poses.Wash + PingPong(t / 0.12);
                    else if (State == State.Ears) Pose = Poses.Ears + PingPong(t / 0.16);
                    else if (State == State.Nibble) Pose = Poses.Nibble + 2 * Math.Min(2, (int)((t - 0.24) / 1.38)) + (int)(t / 0.1) % 2;
                    else if (t > 1.2 && t < 2.2) Pose = glance == 0 ? Poses.LookLeft : Poses.LookRight;
                    else if (t > 2.6 && t < 3.6) Pose = glance == 0 ? Poses.LookRight : Poses.LookLeft;
                    else Pose = blink ? Poses.SitBlink : Poses.Sit;
                    return;
                default:
                    Pose = waking > 0 ? Poses.Curl1 : blink ? Poses.Blink : Poses.Idle;
                    return;
            }
        }
    }
}
