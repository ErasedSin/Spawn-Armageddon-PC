using System;
using System.Runtime.InteropServices;

namespace SpawnNative
{
    [StructLayout(LayoutKind.Sequential)]
    struct XInputGamepad
    {
        public ushort Buttons;
        public byte LeftTrigger, RightTrigger;
        public short ThumbLX, ThumbLY, ThumbRX, ThumbRY;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct XInputState
    {
        public uint PacketNumber;
        public XInputGamepad Gamepad;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct XInputVibration
    {
        public ushort Left, Right;
    }

    // The XInput controllers, read the way the game reads them.
    static class Pad
    {
        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
        static extern uint GetState14(uint index, out XInputState state);

        [DllImport("xinput1_4.dll", EntryPoint = "XInputSetState")]
        static extern uint SetState14(uint index, ref XInputVibration vib);

        [DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState")]
        static extern uint GetState910(uint index, out XInputState state);

        [DllImport("xinput9_1_0.dll", EntryPoint = "XInputSetState")]
        static extern uint SetState910(uint index, ref XInputVibration vib);

        static bool old;

        public static bool Read(int slot, out XInputGamepad pad)
        {
            XInputState s;
            uint r;
            try { r = old ? GetState910((uint)slot, out s) : GetState14((uint)slot, out s); }
            catch (DllNotFoundException)
            {
                if (old) { pad = new XInputGamepad(); return false; }
                old = true;
                return Read(slot, out pad);
            }
            catch (EntryPointNotFoundException)
            {
                pad = new XInputGamepad();
                return false;
            }
            pad = s.Gamepad;
            return r == 0;
        }

        public static void Rumble(int slot, double left, double right)
        {
            var v = new XInputVibration();
            v.Left = (ushort)Math.Max(0, Math.Min(65535, left * 65535));
            v.Right = (ushort)Math.Max(0, Math.Min(65535, right * 65535));
            try
            {
                if (old) SetState910((uint)slot, ref v);
                else SetState14((uint)slot, ref v);
            }
            catch { }
        }

        // Button names as spawn.ini writes them.
        public static readonly string[] ButtonNames =
            { "A", "B", "X", "Y", "LB", "RB", "LT", "RT", "Back", "Start", "LS", "RS", "DUp", "DDown", "DLeft", "DRight" };

        static readonly ushort[] ButtonBits =
            { 0x1000, 0x2000, 0x4000, 0x8000, 0x0100, 0x0200, 0, 0, 0x0020, 0x0010, 0x0040, 0x0080, 0x0001, 0x0002, 0x0004, 0x0008 };

        public static bool Held(XInputGamepad p, string name, double triggerThreshold)
        {
            int i = Array.FindIndex(ButtonNames, n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
            if (i < 0) return false;
            int limit = (int)Math.Round(triggerThreshold * 255);
            if (ButtonNames[i] == "LT") return p.LeftTrigger >= limit;
            if (ButtonNames[i] == "RT") return p.RightTrigger >= limit;
            return (p.Buttons & ButtonBits[i]) != 0;
        }

        // The first button pressed in now that was not pressed in before
        // (triggers count past half travel), or null.
        public static string NewPress(XInputGamepad before, XInputGamepad now)
        {
            for (int i = 0; i < ButtonNames.Length; i++)
            {
                if (Held(now, ButtonNames[i], 0.5) && !Held(before, ButtonNames[i], 0.5)) return ButtonNames[i];
            }
            return null;
        }

        public const double MainGate = 0.7937125, CGate = 0.7221375;

        // The same mapping as gcrecomp's input_system.cpp, for the live
        // test: dead zone, curve, sensitivity and the gate's octagon.
        public static void Stick(short sx, short sy, double deadzone, double sensitivity, double curve, double gate,
                                 bool invX, bool invY, out double ox, out double oy)
        {
            double x = sx / 32767.0, y = sy / 32767.0;
            double m = Math.Sqrt(x * x + y * y);
            ox = oy = 0;
            if (m <= deadzone) return;
            double t = Math.Min(1.0, (m - deadzone) / (1.0 - deadzone));
            t = Math.Pow(t, curve);
            double r = gate * 127;
            double k = t * r * sensitivity / m;
            x *= k;
            y *= k;
            if (invX) x = -x;
            if (invY) y = -y;
            OctagonClamp(ref x, ref y, Math.Min(127.0, r * Math.Max(1.0, sensitivity)));
            ox = Math.Max(-127, Math.Min(127, Math.Round(x)));
            oy = Math.Max(-127, Math.Min(127, Math.Round(y)));
        }

        public static void OctagonClamp(ref double x, ref double y, double r)
        {
            double m = Math.Sqrt(x * x + y * y);
            if (m <= 0) return;
            double step = Math.PI / 4;
            double a = Math.Atan2(y, x);
            double phi = (Math.Abs(a) % step) - step / 2;
            double edge = r * Math.Cos(step / 2) / Math.Cos(phi);
            if (m > edge)
            {
                x *= edge / m;
                y *= edge / m;
            }
        }
    }
}
