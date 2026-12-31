using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace BoxBox
{
    /// A settings file that only this Windows account can open, because keys go inside. The window and the program near the clock both use it.
    sealed class Vault<T> where T : class, new()
    {
        readonly string name, turn; readonly object gate = new object(); string folder; T cache; DateTime stamp;
        public Vault(string file, string mutex) { name = file; turn = mutex; }
        public void Look(string f) { lock (gate) { folder = f; cache = null; } } internal string Home { get { lock (gate) return folder; } } string At { get { return folder == null ? null : Path.Combine(folder, name); } }
        /// When it last changed; the smallest date when there is nothing.
        public DateTime Stamp { get { string f = At; try { return f != null && File.Exists(f) ? File.GetLastWriteTimeUtc(f) : DateTime.MinValue; } catch (IOException) { return DateTime.MinValue; } catch (UnauthorizedAccessException) { return DateTime.MinValue; } } }
        /// What is saved. While something else holds the file, the last good reading.
        public T Now { get { T x; return Read(out x) ? x : x ?? new T(); } }
        /// False when the file could not be read at this moment, which is not the same as empty.
        public bool Read(out T x) { lock (gate) { try { x = Take(); return true; } catch (IOException) { } catch (UnauthorizedAccessException) { } x = cache; return false; } }
        T Take()
        {
            string f = At; if (f == null || !File.Exists(f)) { cache = null; return new T(); } DateTime t = File.GetLastWriteTimeUtc(f); if (cache != null && t == stamp) return cache; byte[] b = File.ReadAllBytes(f); T x = null; for (int k = 0; k < 3 && x == null && b.Length > 0; k++) try { if (k > 0) System.Threading.Thread.Sleep(60); x = Ai.Js().Deserialize<T>(Encoding.UTF8.GetString(ProtectedData.Unprotect(b, null, DataProtectionScope.CurrentUser))); } catch (CryptographicException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } if (x == null && b.Length > 0) try { File.Copy(f, f + ".invalido", true); } catch (IOException) { } catch (UnauthorizedAccessException) { } /* the next change writes over what did not open, and it may still be worth something */ cache = x ?? new T(); stamp = t; return cache;
        }
        public bool Edit(Action<T> change)
        {
            using (Mutex m = new Mutex(false, turn)) { bool mine = false; try { try { mine = m.WaitOne(4000); } catch (AbandonedMutexException) { mine = true; } if (!mine || At == null) return false; lock (gate) { T t = null; for (int i = 0; t == null; i++) try { cache = null; t = Take(); } catch (IOException) { if (i == 20) return false; Thread.Sleep(50); } /* never writes over what it could not read */ change(t); string f = At; DateTime was = Stamp; byte[] b = ProtectedData.Protect(Encoding.UTF8.GetBytes(Ai.Js().Serialize(t)), null, DataProtectionScope.CurrentUser); for (int i = 0; ; i++) try { Store.Put(f, b, false); break; } catch (IOException) { if (i == 2) return false; Thread.Sleep(50); } /* no copy of before stays: who was sent away must not come back with it */ if (File.GetLastWriteTimeUtc(f) <= was) File.SetLastWriteTimeUtc(f, was.AddTicks(10)); /* two changes in the same instant still look like two */ cache = null; return true; } } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } finally { if (mine) m.ReleaseMutex(); } }
        }
    }
}
