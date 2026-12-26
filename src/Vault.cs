using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Cerne
{
    /// A settings file that only this Windows account can open, because keys go inside. The window and the program near the clock both use it.
    sealed class Vault<T> where T : class, new()
    {
        readonly string name, turn; readonly object gate = new object(); string folder; T cache; DateTime stamp;
        public Vault(string file, string mutex) { name = file; turn = mutex; }
        public void Look(string f) { lock (gate) { folder = f; cache = null; } } string At { get { return folder == null ? null : Path.Combine(folder, name); } }
        /// When it last changed; the smallest date when there is nothing.
        public DateTime Stamp { get { string f = At; try { return f != null && File.Exists(f) ? File.GetLastWriteTimeUtc(f) : DateTime.MinValue; } catch (IOException) { return DateTime.MinValue; } catch (UnauthorizedAccessException) { return DateTime.MinValue; } } }
        public T Now
        {
            get { lock (gate) { string f = At; try { if (f == null || !File.Exists(f)) { cache = null; return new T(); } DateTime t = File.GetLastWriteTimeUtc(f); if (cache == null || t != stamp) { cache = Ai.Js().Deserialize<T>(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(f), null, DataProtectionScope.CurrentUser))) ?? new T(); stamp = t; } return cache; } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (CryptographicException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return cache ?? new T(); } }
        }
        public bool Edit(Action<T> change)
        {
            using (Mutex m = new Mutex(false, turn)) { bool mine = false; try { try { mine = m.WaitOne(4000); } catch (AbandonedMutexException) { mine = true; } if (!mine || At == null) return false; lock (gate) { cache = null; T t = Now; change(t); string f = At; byte[] b = ProtectedData.Protect(Encoding.UTF8.GetBytes(Ai.Js().Serialize(t)), null, DataProtectionScope.CurrentUser); File.WriteAllBytes(f + ".novo", b); if (File.Exists(f)) File.Replace(f + ".novo", f, null); else File.Move(f + ".novo", f); cache = null; return true; } } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; } finally { if (mine) m.ReleaseMutex(); } }
        }
    }
}
