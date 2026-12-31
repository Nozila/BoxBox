using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace BoxBox
{
    /// What Windows closes only opens in this account of this computer. To take it to another one, or to come back after Windows is installed again, there has to be a copy that opens with a password of the person.
    /// The password is not kept anywhere: who forgets it loses the copy. Copies.Pack and Copies.Unpack use it; the screen waits for the person to approve it.
    static class Chest
    {
        const string Mark = "BOXBOX-COPIA-1\n"; internal const int Shortest = 10; internal static int Rounds = 600000; const int Most = 5000000, Top = 15 + 4 + 16 + 16 + 32;
        [DllImport("bcrypt", CharSet = CharSet.Unicode)] static extern int BCryptOpenAlgorithmProvider(out IntPtr alg, string name, string by, uint flags); [DllImport("bcrypt")] static extern int BCryptCloseAlgorithmProvider(IntPtr alg, uint flags);
        [DllImport("bcrypt")] static extern int BCryptDeriveKeyPBKDF2(IntPtr alg, byte[] pass, int passLen, byte[] salt, int saltLen, ulong rounds, byte[] key, int keyLen, uint flags);
        /// PBKDF2 with SHA-256, the one Windows brings. The first half closes and the second proves that nobody changed it.
        internal static byte[] Key(string pass, byte[] salt, int rounds, int size)
        {
            IntPtr alg; int bad = BCryptOpenAlgorithmProvider(out alg, "SHA256", null, 8 /* HMAC */); if (bad != 0) throw new CryptographicException(bad); try { byte[] p = Encoding.UTF8.GetBytes((pass ?? "").Normalize(NormalizationForm.FormC)), k = new byte[size]; bad = BCryptDeriveKeyPBKDF2(alg, p, p.Length, salt, salt.Length, (ulong)rounds, k, k.Length, 0); Array.Clear(p, 0, p.Length); if (bad != 0) throw new CryptographicException(bad); return k; } finally { BCryptCloseAlgorithmProvider(alg, 0); }
        }
        internal static bool Is(byte[] o) { return o != null && o.Length > 15 && Encoding.ASCII.GetString(o, 0, 15) == Mark; }
        static byte[] Half(byte[] k, int from) { byte[] b = new byte[32]; Buffer.BlockCopy(k, from, b, 0, 32); return b; }
        internal static byte[] Shut(byte[] data, string pass)
        {
            if (string.IsNullOrEmpty(pass) || pass.Length < Shortest) throw new ArgumentException("pass"); byte[] salt = new byte[16], iv = new byte[16]; using (RNGCryptoServiceProvider r = new RNGCryptoServiceProvider()) { r.GetBytes(salt); r.GetBytes(iv); } byte[] k = Key(pass, salt, Rounds, 64), c; using (AesCryptoServiceProvider a = new AesCryptoServiceProvider { KeySize = 256, Mode = CipherMode.CBC, Padding = PaddingMode.PKCS7, Key = Half(k, 0), IV = iv }) using (ICryptoTransform t = a.CreateEncryptor()) c = t.TransformFinalBlock(data, 0, data.Length);
            byte[] o = new byte[Top + c.Length]; Buffer.BlockCopy(Encoding.ASCII.GetBytes(Mark), 0, o, 0, 15); Buffer.BlockCopy(BitConverter.GetBytes(Rounds), 0, o, 15, 4); Buffer.BlockCopy(salt, 0, o, 19, 16); Buffer.BlockCopy(iv, 0, o, 35, 16); Buffer.BlockCopy(c, 0, o, Top, c.Length); Buffer.BlockCopy(Proof(o, Half(k, 32)), 0, o, 51, 32); return o;
        }
        /// Everything but the place of the proof itself.
        static byte[] Proof(byte[] o, byte[] key) { using (HMACSHA256 h = new HMACSHA256(key)) { h.TransformBlock(o, 0, 51, null, 0); h.TransformFinalBlock(o, Top, o.Length - Top); return h.Hash; } }
        /// null: the password is another one, or the file was changed or cut. It is not possible to tell one from the other, and nothing of what is inside is given.
        internal static byte[] Open(byte[] o, string pass)
        {
            if (o == null || o.Length < Top + 16 || Encoding.ASCII.GetString(o, 0, 15) != Mark || string.IsNullOrEmpty(pass)) return null; int rounds = BitConverter.ToInt32(o, 15); if (rounds < 1 || rounds > Most) return null; byte[] salt = new byte[16], iv = new byte[16]; Buffer.BlockCopy(o, 19, salt, 0, 16); Buffer.BlockCopy(o, 35, iv, 0, 16); byte[] k = Key(pass, salt, rounds, 64), sum = Proof(o, Half(k, 32)); int odd = 0; for (int i = 0; i < 32; i++) odd |= sum[i] ^ o[51 + i]; if (odd != 0) return null;
            using (AesCryptoServiceProvider a = new AesCryptoServiceProvider { KeySize = 256, Mode = CipherMode.CBC, Padding = PaddingMode.PKCS7, Key = Half(k, 0), IV = iv }) using (ICryptoTransform t = a.CreateDecryptor()) return t.TransformFinalBlock(o, Top, o.Length - Top);
        }
    }
}
