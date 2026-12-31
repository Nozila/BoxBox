using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

/// Films a piece of the screen as it is composed, from before the program starts, and keeps only the pictures that differ from the one before.
/// The name of each one is the time since what was asked for. It also tells how often it managed to look, so that a slow camera is not taken for a slow program.
public static class Filme
{
    [DllImport("user32")] static extern IntPtr GetDC(IntPtr h); [DllImport("gdi32")] static extern IntPtr CreateCompatibleDC(IntPtr d); [DllImport("gdi32")] static extern IntPtr SelectObject(IntPtr d, IntPtr o);
    [DllImport("gdi32")] static extern IntPtr CreateDIBSection(IntPtr d, ref Head h, uint use, out IntPtr bits, IntPtr s, uint at); [DllImport("gdi32")] static extern bool BitBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fx, int fy, int how); [DllImport("gdi32")] static extern bool GdiFlush();
    [DllImport("dwmapi")] static extern int DwmFlush(); [DllImport("msvcrt", CallingConvention = CallingConvention.Cdecl)] static extern int memcmp(IntPtr a, byte[] b, UIntPtr n);
    [DllImport("user32", EntryPoint = "SystemParametersInfoW")] static extern bool Set(int what, int a, IntPtr b, int how); [DllImport("user32", EntryPoint = "SystemParametersInfoW")] static extern bool Get(int what, int a, out int b, int how);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string d, int n, ref Mode m); [DllImport("user32", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsW(ref Mode m, int how); [DllImport("user32")] static extern bool SetProcessDPIAware(); [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowW(string c, string t); [DllImport("user32")] static extern bool PostMessageW(IntPtr h, int m, IntPtr a, IntPtr b); [DllImport("user32")] static extern int GetSystemMetrics(int n); [DllImport("user32")] static extern bool SetCursorPos(int x, int y);
    [StructLayout(LayoutKind.Sequential)] struct Head { public int Size, W, H; public short Planes, Bits; public int Pack, Bytes, X, Y, Used, Main; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Mode { [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; public short A, B, Size, C; public int Fields, X, Y, D, E; public short F, G, I, J, K; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Form; public short L; public int Bits, W, H, Flags, Hz, M, N, O, P, Q, R, S, T; }

    /// The screen as a person has it: big enough, with the movements of Windows on, and the mouse out of the way.
    public static string Prepara()
    {
        SetProcessDPIAware(); Mode m = new Mode(), best = new Mode(); for (int i = 0; ; i++) { m.Size = (short)Marshal.SizeOf(typeof(Mode)); if (!EnumDisplaySettingsW(null, i, ref m)) break; if (m.Bits == 32 && m.W <= 1920 && m.H <= 1080 && (long)m.W * m.H >= (long)best.W * best.H) best = m; }
        int r = best.W == 0 ? -9 : ChangeDisplaySettingsW(ref best, 0); Set(0x1043, 0, new IntPtr(1), 3); int on; Get(0x1042, 0, out on, 0); SetCursorPos(2, 2); for (int i = 0; i < 8; i++) { foreach (string t in new string[] { "System Properties", "Performance Options" }) { IntPtr box = FindWindowW("#32770", t); if (box != IntPtr.Zero) PostMessageW(box, 0x10, IntPtr.Zero, IntPtr.Zero); } Thread.Sleep(250); } /* notices of the borrowed computer itself, one behind the other */ Thread.Sleep(1500);
        return "tela " + GetSystemMetrics(0) + " x " + GetSystemMetrics(1) + " a " + best.Hz + " Hz (" + r + "), animações do Windows " + (on != 0 ? "ligadas" : "desligadas");
    }
    /// marks: the file where the program tells when it did each thing, or null to count from the start of the program.
    public static string Grava(string exe, string args, string to, string marks, int seconds, int w, int h)
    {
        Directory.CreateDirectory(to); int sw = GetSystemMetrics(0), sh = GetSystemMetrics(1); w = Math.Min(w, sw); h = Math.Min(h, sh); int x = (sw - w) / 2, y = (sh - h) / 2; IntPtr screen = GetDC(IntPtr.Zero), dc = CreateCompatibleDC(screen), bits; Head head = new Head { Size = 40, W = w, H = -h, Planes = 1, Bits = 32 }; SelectObject(dc, CreateDIBSection(dc, ref head, 0, out bits, IntPtr.Zero, 0));
        List<byte[]> kept = new List<byte[]>(); List<long> when = new List<long>(), looked = new List<long>(); bool over = false; Exception bad = null; ManualResetEvent rolling = new ManualResetEvent(false);
        Thread eye = new Thread(delegate() { try { byte[] last = new byte[w * h * 4]; while (!over) { long at = Stopwatch.GetTimestamp(); BitBlt(dc, 0, 0, w, h, screen, x, y, 0x40CC0020); GdiFlush(); looked.Add(at); if (kept.Count == 0 || memcmp(bits, last, new UIntPtr((uint)last.Length)) != 0) { last = new byte[w * h * 4]; Marshal.Copy(bits, last, 0, last.Length); if (kept.Count < 900) { kept.Add(last); when.Add(at); } } rolling.Set(); if (Stopwatch.GetTimestamp() - at < Stopwatch.Frequency / 200) Thread.Sleep(2); } } catch (Exception e) { bad = e; rolling.Set(); } }); eye.Priority = ThreadPriority.AboveNormal; eye.IsBackground = true; eye.Start(); rolling.WaitOne();
        Thread.Sleep(300); long start = Stopwatch.GetTimestamp(); Process p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false }); if (marks == null) Thread.Sleep(seconds * 1000); else p.WaitForExit(seconds * 1000); over = true; eye.Join(5000); if (bad != null) return "falhou: " + bad.Message;
        List<KeyValuePair<string, long>> from = new List<KeyValuePair<string, long>>(); from.Add(new KeyValuePair<string, long>("inicio", start)); if (marks != null && File.Exists(marks)) foreach (string s in File.ReadAllLines(marks)) { string[] q = s.Split(' '); from.Add(new KeyValuePair<string, long>(q[0], long.Parse(q[1]))); }
        double ms = 1000.0 / Stopwatch.Frequency; List<string> said = new List<string>(); int n = 0; double worst = 0; for (int i = 1; i < looked.Count; i++) worst = Math.Max(worst, (looked[i] - looked[i - 1]) * ms); said.Add("olhou " + looked.Count + " vezes, a cada " + ((looked[looked.Count - 1] - looked[0]) * ms / Math.Max(1, looked.Count - 1)).ToString("0.0", CultureInfo.InvariantCulture) + " ms, no pior caso " + worst.ToString("0") + " ms; quadros diferentes: " + kept.Count);
        ImageCodecInfo jpg = Array.Find(ImageCodecInfo.GetImageEncoders(), delegate(ImageCodecInfo c) { return c.MimeType == "image/jpeg"; }); EncoderParameters good = new EncoderParameters(1); good.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 94L);
        for (int i = 0; i < kept.Count; i++)
        {
            int k = 0; while (k + 1 < from.Count && from[k + 1].Value <= when[i]) k++; double at = (when[i] - from[k].Value) * ms, gap = i == 0 ? 0 : (when[i] - when[i - 1]) * ms, blind = 0; for (int j = 1; j < looked.Count; j++) if (looked[j] <= when[i] && i > 0 && looked[j - 1] >= when[i - 1]) blind = Math.Max(blind, (looked[j] - looked[j - 1]) * ms);
            string name = k + "-" + from[k].Key + "-" + (at < 0 ? "antes" : at.ToString("00000")) + "-" + (n++).ToString("000") + ".jpg"; GCHandle hold = GCHandle.Alloc(kept[i], GCHandleType.Pinned); using (Bitmap b = new Bitmap(w, h, w * 4, PixelFormat.Format32bppRgb, hold.AddrOfPinnedObject())) b.Save(Path.Combine(to, name), jpg, good); hold.Free(); said.Add(name + " depois de " + gap.ToString("0") + " ms (a câmera ficou até " + blind.ToString("0") + " ms sem olhar)");
        }
        if (marks != null && File.Exists(marks)) said.AddRange(File.ReadAllLines(marks)); File.WriteAllLines(Path.Combine(to, "tempos.txt"), said.ToArray(), System.Text.Encoding.UTF8); return Path.GetFileName(to) + ": " + said[0];
    }
}
