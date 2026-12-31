using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace BoxBox
{
    /// The ways of opening that belong to Windows. Neither the finger, nor the face, nor the PIN of Windows ever reach this program: it asks, and Windows answers yes or no.
    interface IDoors { string Hello(); bool AskHello(IntPtr window, string why); string Passkey(); bool AskPasskey(IntPtr window); }

    static class Hello_
    {
        /// The one Windows made for programs with ordinary windows. Its documented minimum is the build 22000.
        [ComImport, Guid("39E050C3-4E74-441A-8DC0-B81104DF949C"), InterfaceType(ComInterfaceType.InterfaceIsIInspectable)] interface IAsk { [return: MarshalAs(UnmanagedType.IUnknown)] object RequestVerificationForWindowAsync(IntPtr window, [MarshalAs(UnmanagedType.HString)] string message, ref Guid kind); }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Version_ { public int Size, Major, Minor, Build, Platform; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Pack; } [DllImport("ntdll")] static extern int RtlGetVersion(ref Version_ v);
        internal static int Build { get { Version_ v = new Version_(); v.Size = Marshal.SizeOf(typeof(Version_)); return RtlGetVersion(ref v) == 0 ? v.Build : 0; } }
        internal static readonly Guid Answer = new Guid("fd596ffd-2318-558f-9dbe-d21df43764a5"); const string Verifier = "Windows.Security.Credentials.UI.UserConsentVerifier";
        /// The number Windows gives, in one word. Asking this does not turn any reader on.
        internal static string Word(int n) { return n == 0 ? "ready" : n == 1 ? "none" : n == 2 ? "setup" : n == 3 ? "policy" : "busy"; }
        internal static string State()
        {
            if (Build < 22000) return "old"; try { Type t = Papers.Win(Verifier), r = Papers.Win(Verifier + "Availability"); return Word(Convert.ToInt32(Papers.Wait(t.GetMethod("CheckAvailabilityAsync").Invoke(null, null), r))); } catch (Exception) { return "none"; } // a Windows without it, as some servers are
        }
        /// Shows the dialog of Windows in front of this window and waits for the answer. Only "Verified" is a yes.
        internal static bool Ask(IntPtr window, string why)
        {
            try { Type t = Papers.Win(Verifier), r = Papers.Win("Windows.Security.Credentials.UI.UserConsentVerificationResult"); IAsk a = (IAsk)WindowsRuntimeMarshal.GetActivationFactory(t); Guid g = Answer; object doing = a.RequestVerificationForWindowAsync(window, why, ref g); return Convert.ToInt32(Papers.WaitLong(doing, r, 120000)) == 0; } catch (Exception) { return false; }
        }
    }

    /// The key that lives in the phone: the code on the screen is of Windows, and the phone answers by Bluetooth and internet. What comes back is a signature, checked here with the public half kept when the key was made.
    static class Passkey_
    {
        internal const string Rp = "nozila.github.io"; const string Dll = "webauthn.dll";
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] sealed class RpInfo { public int Ver = 1; public string Id, Name, Icon; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] sealed class UserInfo { public int Ver = 1, IdSize; public IntPtr Id; public string Name, Icon, Shown; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] sealed class Client { public int Ver = 1, Size; public IntPtr Json; public string Hash = "SHA-256"; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Param { public int Ver; public string Type; public int Alg; } [StructLayout(LayoutKind.Sequential)] sealed class Params { public int Count; public IntPtr All; }
        [StructLayout(LayoutKind.Sequential)] struct Many { public int Count; public IntPtr All; } [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Credential { public int Ver, IdSize; public IntPtr Id; public string Type; }
        [StructLayout(LayoutKind.Sequential)] sealed class MakeOptions { public int Ver = 1, Timeout; public Many Out, Extensions; public int Attachment, Resident, Verify, Attest, Flags; }
        [StructLayout(LayoutKind.Sequential)] sealed class GetOptions { public int Ver = 1, Timeout; public Many Allow, Extensions; public int Attachment, Verify, Flags; }
        [DllImport(Dll)] static extern int WebAuthNGetApiVersionNumber(); [DllImport(Dll)] static extern int WebAuthNAuthenticatorMakeCredential(IntPtr w, [In] RpInfo rp, [In] UserInfo user, [In] Params p, [In] Client c, [In] MakeOptions o, out IntPtr made); [DllImport(Dll)] static extern int WebAuthNAuthenticatorGetAssertion(IntPtr w, [MarshalAs(UnmanagedType.LPWStr)] string rp, [In] Client c, [In] GetOptions o, out IntPtr got); [DllImport(Dll)] static extern void WebAuthNFreeCredentialAttestation(IntPtr p); [DllImport(Dll)] static extern void WebAuthNFreeAssertion(IntPtr p);
        /// "old": this Windows does not show the code for the phone (that came with the version 6 of the library); "radio": there is no Bluetooth on. "ready" otherwise.
        internal static string State() { try { if (WebAuthNGetApiVersionNumber() < 6) return "old"; } catch (DllNotFoundException) { return "old"; } catch (EntryPointNotFoundException) { return "old"; } try { return Switches.Air("Bluetooth") == true ? "ready" : "radio"; } catch (Exception) { return "radio"; } }
        internal static string Url(byte[] b) { return Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_'); }
        /// What is signed: which question this is. A new one each time, so that an old answer serves for nothing.
        internal static byte[] Asked(string kind, byte[] challenge) { return Encoding.UTF8.GetBytes("{\"type\":\"webauthn." + kind + "\",\"challenge\":\"" + Url(challenge) + "\",\"origin\":\"https://" + Rp + "\",\"crossOrigin\":false}"); }
        static byte[] Chance(int n) { byte[] b = new byte[n]; using (RandomNumberGenerator r = RandomNumberGenerator.Create()) r.GetBytes(b); return b; }
        static byte[] Sha(byte[] b) { using (SHA256 h = SHA256.Create()) return h.ComputeHash(b); }
        static byte[] Bytes(IntPtr at, int size) { byte[] b = new byte[size]; if (size > 0) Marshal.Copy(at, b, 0, size); return b; }
        /// Makes the key, with the code of Windows on the screen. null: it was kept; otherwise why not.
        internal static string Make(IntPtr window)
        {
            byte[] json = Asked("create", Chance(32)), id = Chance(16); GCHandle j = GCHandle.Alloc(json, GCHandleType.Pinned), u = GCHandle.Alloc(id, GCHandleType.Pinned); IntPtr one = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Param))), made = IntPtr.Zero; Param es = new Param { Ver = 1, Type = "public-key", Alg = -7 }; Marshal.StructureToPtr(es, one, false); try
            {
                int r = WebAuthNAuthenticatorMakeCredential(window, new RpInfo { Id = Rp, Name = "Box Box" }, new UserInfo { IdSize = id.Length, Id = u.AddrOfPinnedObject(), Name = Lang.T("Capa de privacidade"), Shown = Lang.T("Capa de privacidade") }, new Params { Count = 1, All = one }, new Client { Size = json.Length, Json = j.AddrOfPinnedObject() }, new MakeOptions { Timeout = 120000, Attachment = 2, Verify = 1, Attest = 1 }, out made); if (r != 0 || made == IntPtr.Zero) return Lang.T("A chave não foi guardada. Se o código do Windows não apareceu, confira o Bluetooth.");
                // version, format, size and place of what the key says about itself
                int at = IntPtr.Size == 8 ? 16 : 8, size = Marshal.ReadInt32(made, at); byte[] told = Bytes(Marshal.ReadIntPtr(made, at + IntPtr.Size), size), key, kx, ky; if (!Read(told, out key, out kx, out ky)) return Lang.T("O celular devolveu uma chave de um tipo que eu não sei conferir."); CloakPin.Keep(Convert.ToBase64String(key), Convert.ToBase64String(kx), Convert.ToBase64String(ky)); return null;
            }
            catch (DllNotFoundException) { return Cloak.Missing("passkey", new CloakFacts { Passkey = "old" }); } finally { if (made != IntPtr.Zero) WebAuthNFreeCredentialAttestation(made); Marshal.DestroyStructure(one, typeof(Param)); Marshal.FreeHGlobal(one); j.Free(); u.Free(); }
        }
        internal static bool Ask(IntPtr window)
        {
            CloakSafe s = CloakPin.Now; if (string.IsNullOrEmpty(s.KeyId)) return false; byte[] json = Asked("get", Chance(32)), id = Convert.FromBase64String(s.KeyId); GCHandle j = GCHandle.Alloc(json, GCHandleType.Pinned), u = GCHandle.Alloc(id, GCHandleType.Pinned); IntPtr one = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(Credential))), got = IntPtr.Zero; Credential c = new Credential { Ver = 1, IdSize = id.Length, Id = u.AddrOfPinnedObject(), Type = "public-key" }; Marshal.StructureToPtr(c, one, false); try
            {
                int r = WebAuthNAuthenticatorGetAssertion(window, Rp, new Client { Size = json.Length, Json = j.AddrOfPinnedObject() }, new GetOptions { Timeout = 120000, Attachment = 2, Verify = 1, Allow = new Many { Count = 1, All = one } }, out got); if (r != 0 || got == IntPtr.Zero) return false;
                int size = Marshal.ReadInt32(got, 4); IntPtr p = Marshal.ReadIntPtr(got, 8); int sign = Marshal.ReadInt32(got, 8 + IntPtr.Size); IntPtr q = Marshal.ReadIntPtr(got, 8 + 2 * IntPtr.Size); return Valid(Bytes(p, size), Bytes(q, sign), json, Convert.FromBase64String(s.KeyX), Convert.FromBase64String(s.KeyY));
            }
            catch (DllNotFoundException) { return false; } finally { if (got != IntPtr.Zero) WebAuthNFreeAssertion(got); Marshal.DestroyStructure(one, typeof(Credential)); Marshal.FreeHGlobal(one); j.Free(); u.Free(); }
        }
        /// The name of the key and its public half, out of what the key says when it is made: 32 bytes of whom it is for, flags, counter, 16 of the maker, the name and the key in the short writing of COSE. Only the curve P-256, the one that was asked for.
        internal static bool Read(byte[] told, out byte[] id, out byte[] x, out byte[] y)
        {
            id = x = y = null; if (told == null || told.Length < 55 || (told[32] & 0x45) != 0x45 || !Same(told, Sha(Encoding.UTF8.GetBytes(Rp)))) return false; int n = told[53] << 8 | told[54], at = 55 + n; if (n < 1 || n > 1023 || told.Length < at + 77) return false; id = new byte[n]; Buffer.BlockCopy(told, 55, id, 0, n); byte[] head = { 0xA5, 1, 2, 3, 0x26, 0x20, 1, 0x21, 0x58, 0x20 }; for (int i = 0; i < head.Length; i++) if (told[at + i] != head[i]) return false; if (told[at + 42] != 0x22 || told[at + 43] != 0x58 || told[at + 44] != 0x20) return false; x = new byte[32]; y = new byte[32]; Buffer.BlockCopy(told, at + 10, x, 0, 32); Buffer.BlockCopy(told, at + 45, y, 0, 32); return true;
        }
        static bool Same(byte[] a, byte[] start) { for (int i = 0; i < start.Length; i++) if (a[i] != start[i]) return false; return true; }
        /// The signature is over what the key says now and over the question. The person has to have been recognised by the phone, and not only been near it.
        internal static bool Valid(byte[] told, byte[] sign, byte[] json, byte[] x, byte[] y)
        {
            if (told == null || told.Length < 37 || !Same(told, Sha(Encoding.UTF8.GetBytes(Rp))) || (told[32] & 5) != 5) return false; byte[] r = Plain(sign); if (r == null || x.Length != 32 || y.Length != 32) return false; byte[] all = new byte[told.Length + 32], blob = new byte[72]; Buffer.BlockCopy(told, 0, all, 0, told.Length); Buffer.BlockCopy(Sha(json), 0, all, told.Length, 32); BitConverter.GetBytes(0x31534345).CopyTo(blob, 0); BitConverter.GetBytes(32).CopyTo(blob, 4); x.CopyTo(blob, 8); y.CopyTo(blob, 40);
            try { using (CngKey k = CngKey.Import(blob, CngKeyBlobFormat.EccPublicBlob)) using (ECDsaCng e = new ECDsaCng(k)) { e.HashAlgorithm = CngAlgorithm.Sha256; return e.VerifyData(all, r); } } catch (CryptographicException) { return false; }
        }
        /// From the two numbers in a list, as they come, to the two side by side, as Windows checks them.
        internal static byte[] Plain(byte[] s)
        {
            if (s == null || s.Length < 8 || s[0] != 0x30 || s[1] != s.Length - 2) return null; byte[] r = new byte[64]; int at = 2; for (int n = 0; n < 2; n++) { if (at + 2 > s.Length || s[at] != 2) return null; int size = s[at + 1]; at += 2; if (size < 1 || size > 33 || at + size > s.Length) return null; int skip = size == 33 ? 1 : 0; if (skip == 1 && s[at] != 0) return null; Buffer.BlockCopy(s, at + skip, r, n * 32 + 32 - (size - skip), size - skip); at += size; } return at == s.Length ? r : null;
        }
    }

    sealed class Doors_W : IDoors { public string Hello() { return Hello_.State(); } public bool AskHello(IntPtr w, string why) { return Hello_.Ask(w, why); } public string Passkey() { return Passkey_.State(); } public bool AskPasskey(IntPtr w) { return Passkey_.Ask(w); } }
}
