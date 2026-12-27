using System;
using System.Runtime.InteropServices;

namespace BoxBox
{
    /// Reads only what the active effect needs. Nothing here is stored or leaves the process.
    public sealed class Sensors
    {
        readonly Inputs now = new Inputs();
        int pressed; double screenWait, cpuWait, heatWait, meterWait; ulong idle0, total0; IAudioMeterInformation meter;

        /// Called by the window for each key press. It is told that a key went down, never which one.
        public void KeyPressed() { System.Threading.Interlocked.Increment(ref pressed); if (Wake != null) Wake(); }
        public Action Wake; public Func<double> Temperature;

        public Inputs Read(string effect, double dt, double rate)
        {
            now.Key *= Math.Exp(-dt * 3 * rate);
            int count = System.Threading.Interlocked.Exchange(ref pressed, 0);
            if (count > 0) { now.Key = 1; now.Presses += count; }
            if (effect == "audio") ReadAudio(dt); else if (meter != null) { Marshal.ReleaseComObject(meter); meter = null; meterWait = 0; }
            if (effect == "screen" && (screenWait -= dt) <= 0) { screenWait = .25; ReadScreen(); }
            if (effect == "cpu" && (cpuWait -= dt) <= 0) { cpuWait = .5; ReadCpu(); }
            if (effect == "heat" && Temperature != null && (heatWait -= dt) <= 0) { heatWait = 1; double t = Temperature(); if (t >= 0) now.Heat = Rgb.Clamp((t - 50) / 45); }
            return now;
        }

        // ---- processor
        [DllImport("kernel32")] static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
        void ReadCpu()
        {
            ulong idle, kernel, user;
            if (!GetSystemTimes(out idle, out kernel, out user)) return;
            ulong total = kernel + user; // kernel time already includes idle time
            if (total0 != 0 && total > total0) now.Cpu = Rgb.Clamp(1 - (double)(idle - idle0) / (total - total0));
            idle0 = idle; total0 = total;
        }

        // ---- idle time
        [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint Size, Time; }
        [DllImport("user32")] static extern bool GetLastInputInfo(ref LastInput i);
        public static double IdleSeconds()
        {
            LastInput i = new LastInput(); i.Size = 8;
            return GetLastInputInfo(ref i) ? unchecked((uint)Environment.TickCount - i.Time) / 1000.0 : 0;
        }

        // ---- screen
        [DllImport("user32")] static extern IntPtr GetDC(IntPtr w);
        [DllImport("user32")] static extern int ReleaseDC(IntPtr w, IntPtr dc);
        [DllImport("user32")] static extern int GetSystemMetrics(int i);
        [DllImport("gdi32")] static extern int SetStretchBltMode(IntPtr dc, int mode);
        [DllImport("gdi32")] static extern bool StretchBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, int sw, int sh, uint rop);
        System.Drawing.Bitmap small; readonly int[] pixels = new int[48 * 27];
        void ReadScreen()
        {
            const int W = 48, H = 27; // a sparse grid of single pixels: averaging the full image cost 20% of a core
            if (small == null) small = new System.Drawing.Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
            using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(small))
            {
                IntPtr source = GetDC(IntPtr.Zero), target = g.GetHdc();
                try
                {
                    SetStretchBltMode(target, 3);
                    if (!StretchBlt(target, 0, 0, W, H, source, 0, 0, GetSystemMetrics(0), GetSystemMetrics(1), 0x00CC0020)) return;
                }
                finally { g.ReleaseHdc(target); ReleaseDC(IntPtr.Zero, source); }
            }
            System.Drawing.Imaging.BitmapData data = small.LockBits(new System.Drawing.Rectangle(0, 0, W, H), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
            Marshal.Copy(data.Scan0, pixels, 0, pixels.Length); small.UnlockBits(data);
            for (int z = 0; z < 3; z++)
            {
                // Colorful pixels weigh more, otherwise most screens average out to gray.
                double r = 0, gr = 0, b = 0, sum = 0; bool all = z == 1;
                for (int x = all ? 0 : z * 16; x < (all ? W : z * 16 + 16); x++)
                    for (int y = 0; y < H; y++)
                    {
                        int p = pixels[y * W + x], cr = p >> 16 & 255, cg = p >> 8 & 255, cb = p & 255;
                        double w = .05 + (Math.Max(cr, Math.Max(cg, cb)) - Math.Min(cr, Math.Min(cg, cb))) / 255.0;
                        r += cr * w; gr += cg * w; b += cb * w; sum += w * 255;
                    }
                double h, s, v; new Rgb(r / sum, gr / sum, b / sum).ToHsv(out h, out s, out v);
                now.Screen[z] = Rgb.Hsv(h, Math.Min(1, s * 1.6), v);
            }
        }

        // ---- volume of whatever is playing (peak level only, no recording)
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumerator { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator { [PreserveSig] int EnumAudioEndpoints(int flow, int state, out IntPtr list); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice { [PreserveSig] int Activate(ref Guid iid, int context, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioMeterInformation { [PreserveSig] int GetPeakValue(out float peak); }

        void ReadAudio(double dt)
        {
            if ((meterWait -= dt) <= 0) // look again every few seconds so headphones being plugged in are followed
            {
                meterWait = 3;
                if (meter != null) { Marshal.ReleaseComObject(meter); meter = null; }
                object enumerator = null; IMMDevice device = null;
                try
                {
                    enumerator = new DeviceEnumerator();
                    if (((IMMDeviceEnumerator)enumerator).GetDefaultAudioEndpoint(0, 1, out device) == 0)
                    {
                        Guid id = typeof(IAudioMeterInformation).GUID; object o;
                        if (device.Activate(ref id, 23, IntPtr.Zero, out o) == 0) meter = (IAudioMeterInformation)o;
                    }
                }
                catch (COMException) { }
                finally { if (device != null) Marshal.ReleaseComObject(device); if (enumerator != null) Marshal.ReleaseComObject(enumerator); }
            }
            float peak = 0;
            now.Audio = meter != null && meter.GetPeakValue(out peak) == 0 ? Rgb.Clamp(peak) : 0;
        }
    }
}
