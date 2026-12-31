using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// The camera, only for one picture and only when the person turned this on. Name does not turn it on; Take does, and the light of the camera comes on as always, because it belongs to the camera.
    interface ICam { string Name(); Bitmap Take(); }

    sealed class Cam_W : ICam
    {
        [ComImport, Guid("70ae66f2-c809-4e4f-8915-bdcb406b7993"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IReader { void a0(); [PreserveSig] int SetStreamSelection(int i, bool on); void a2(); [PreserveSig] int GetCurrentMediaType(int i, out Mf.IType t); [PreserveSig] int SetCurrentMediaType(int i, IntPtr no, Mf.IType t); void a5(); [PreserveSig] int ReadSample(int i, int how, out int which, out int flags, out long at, out Mf.ISample s); }
        [ComImport, Guid("279a808d-aec7-40c8-9c6b-a6b492c78a66"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISource { void a0(); void a1(); void a2(); void a3(); void a4(); void a5(); void a6(); void a7(); [PreserveSig] int Shutdown(); }
        [DllImport("mf")] static extern int MFEnumDeviceSources(Mf.IAttr a, out IntPtr list, out int n); [DllImport("mfreadwrite")] static extern int MFCreateSourceReaderFromMediaSource([MarshalAs(UnmanagedType.IUnknown)] object source, Mf.IAttr a, out IReader r);
        static readonly Guid Kind = Mf.G("c60ac5fe-252a-478f-a0ef-bc8fa5f7cad3"), Camera = Mf.G("8ac3587a-4ae7-42d8-99e0-0a6013eef90f"), Called = Mf.G("60d0e559-52f8-4fa2-bbce-acdb34a8ec01"), Convert_ = Mf.G("fb394f3d-ccf1-42ee-bbb3-f9b845d5681d"), Rgb = new Guid(22, 0, 16, 128, 0, 0, 170, 0, 56, 155, 113); const int Picture = unchecked((int)0xFFFFFFFC);
        static Mf.IActivate First(out string name)
        {
            name = null; Mf.Start(); Mf.IAttr a; Mf.MFCreateAttributes(out a, 1); Mf.Put(a, Kind, Camera); IntPtr list; int n; try { if (MFEnumDeviceSources(a, out list, out n) != 0) return null; } finally { Mf.Free(a); } Mf.IActivate first = null; for (int i = 0; i < n; i++) { IntPtr p = Marshal.ReadIntPtr(list, i * IntPtr.Size); if (i == 0) first = (Mf.IActivate)Marshal.GetObjectForIUnknown(p); Marshal.Release(p); } Marshal.FreeCoTaskMem(list); if (first != null) { string s; int m; Guid k = Called; if (((Mf.IAttr)first).GetAllocatedString(ref k, out s, out m) == 0) name = s; if (string.IsNullOrEmpty(name)) name = "Webcam"; } return first;
        }
        public string Name() { try { string s; Mf.Free(First(out s)); return s; } catch (Exception) { return null; } } // an edition of Windows without the media part has no camera for us
        /// Waits a moment for the light to settle, because the first pictures of a camera are dark. null when it did not let us.
        public Bitmap Take()
        {
            string name; Mf.IActivate one = null; object source = null; IReader r = null; Mf.IAttr a = null; Mf.IType want = null; try
            {
                one = First(out name); if (one == null) return null; Guid id = typeof(ISource).GUID; if (one.ActivateObject(ref id, out source) != 0) return null; Mf.MFCreateAttributes(out a, 1); Mf.Put(a, Convert_, 1); if (MFCreateSourceReaderFromMediaSource(source, a, out r) != 0) return null; r.SetStreamSelection(unchecked((int)0xFFFFFFFE), false); r.SetStreamSelection(Picture, true); Mf.MFCreateMediaType(out want); Mf.Put(want, Mf.Major, Mf.Video); Mf.Put(want, Mf.Sub, Rgb); if (r.SetCurrentMediaType(Picture, IntPtr.Zero, want) != 0) return null;
                System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew(); byte[] last = null; while (w.ElapsedMilliseconds < 5000) { int which, flags; long at; Mf.ISample s; if (r.ReadSample(Picture, 0, out which, out flags, out at, out s) != 0 || (flags & 3) != 0) break; if (s == null) continue; try { if (w.ElapsedMilliseconds > 900) { last = Mf.Unwrap(s); break; } } finally { Mf.Free(s); } }
                if (last == null) return null; Mf.IType now; if (r.GetCurrentMediaType(Picture, out now) != 0) return null; try { long size; Guid k = Mf.Size; ((Mf.IAttr)now).GetUINT64(ref k, out size); int wide = (int)(size >> 32), high = (int)size, step = Mf.Of(now, Mf.Stride, wide * 4); return Of(last, wide, high, step); } finally { Mf.Free(now); }
            }
            catch (Exception) { return null; } finally { Mf.Free(want); Mf.Free(a); Mf.Free(r); if (source is ISource) ((ISource)source).Shutdown(); Mf.Free(source); if (one != null) one.ShutdownObject(); Mf.Free(one); }
        }
        internal static Bitmap Of(byte[] b, int w, int h, int step) { if (w < 1 || h < 1 || Math.Abs(step) < w * 4 || b.Length < Math.Abs(step) * h) return null; Bitmap p = new Bitmap(w, h, PixelFormat.Format32bppRgb); BitmapData d = p.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb); for (int y = 0; y < h; y++) Marshal.Copy(b, (step < 0 ? h - 1 - y : y) * Math.Abs(step), new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), w * 4); p.UnlockBits(d); return p; }
    }

    /// Where the pictures stay. Only what this program put there, by its name, is ever counted or thrown away.
    static class CloakAlbum
    {
        static readonly Regex Ours = new Regex(@"^capa-(\d{8}-\d{6})(?:-\d+)?\.jpg$", RegexOptions.IgnoreCase);
        internal static DateTime? When(string file) { Match m = Ours.Match(Path.GetFileName(file) ?? ""); DateTime t; return m.Success && DateTime.TryParseExact(m.Groups[1].Value, "yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out t) ? t : (DateTime?)null; }
        /// Writes the picture and says where. null when there was none, or the disk refused.
        internal static string Keep(string folder, Bitmap b, DateTime now) { if (b == null) return null; try { Directory.CreateDirectory(folder); string at = Path.Combine(folder, "capa-" + now.ToString("yyyyMMdd-HHmmss")), f = at + ".jpg"; for (int i = 2; File.Exists(f); i++) f = at + "-" + i + ".jpg"; b.Save(f, ImageFormat.Jpeg); return f; } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } catch (ExternalException) { return null; } catch (ArgumentException) { return null; } catch (NotSupportedException) { return null; } }
        internal static List<string> All(string folder) { List<string> l = new List<string>(); try { if (Directory.Exists(folder)) foreach (string f in Directory.GetFiles(folder, "capa-*.jpg")) if (When(f) != null) l.Add(f); } catch (IOException) { } catch (UnauthorizedAccessException) { } l.Sort(StringComparer.OrdinalIgnoreCase); l.Reverse(); return l; }
        /// Throws away the ones past their day, by the hour in the name. Returns how many went.
        internal static int Sweep(string folder, int days, DateTime now) { int n = 0; foreach (string f in All(folder)) if ((now - When(f).Value).TotalDays >= days) try { File.Delete(f); n++; } catch (IOException) { } catch (UnauthorizedAccessException) { } return n; }
        internal static int Empty(string folder) { return Sweep(folder, -36500, DateTime.Now); }
    }
}
