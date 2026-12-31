using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace BoxBox
{
    static partial class Tests
    {
        /// The page that says where the things of the person are: it counts what is there and says how each thing is kept, with invented files.
        static void Trove_()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); Directory.CreateDirectory(Path.Combine(dir, "ocorrencias")); try
            {
                Action<string, string> closed = delegate(string n, string text) { byte[] c = ProtectedData.Protect(Encoding.UTF8.GetBytes(text), null, DataProtectionScope.CurrentUser), h = Encoding.ASCII.GetBytes("BOXBOX-COFRE-1\n"), b = new byte[h.Length + c.Length]; h.CopyTo(b, 0); c.CopyTo(b, h.Length); File.WriteAllBytes(Path.Combine(dir, n), b); }; closed("conversa.json", "{}"); File.WriteAllText(Path.Combine(dir, "conversas-antigas.txt"), "BOXBOX-COFRE-1 " + Convert.ToBase64String(ProtectedData.Protect(new byte[] { 1 }, null, DataProtectionScope.CurrentUser)) + "\n"); closed("casa.json", "{}"); byte[] odd = File.ReadAllBytes(Path.Combine(dir, "casa.json")); for (int i = 60; i < odd.Length; i++) odd[i] ^= 0x5a; File.WriteAllBytes(Path.Combine(dir, "casa.json"), odd);
                File.WriteAllText(Path.Combine(dir, "passos.json"), "[]"); File.WriteAllText(Path.Combine(dir, "partidas.json"), "[]"); File.WriteAllBytes(Path.Combine(dir, "chave.dat"), ProtectedData.Protect(new byte[] { 1 }, null, DataProtectionScope.CurrentUser)); File.WriteAllText(Path.Combine(dir, @"ocorrencias\20260520-120000-0a0a0a0a.mp4"), "BOXBOX-FILME-1\n..."); File.WriteAllText(Path.Combine(dir, "leia.md"), "x");
                List<Trove.Group> l = Trove.Read(dir); Func<string, Trove.Group> of = delegate(string id) { return l.Find(delegate(Trove.Group g) { return g.Id == id; }); }; Check("cada coisa no seu grupo", l.Count == 6 && of("talk").Files.Count == 2 && of("keys").Files.Count == 1 && of("films").Files.Count == 1 && of("measures").Files.Count == 1 && of("home").Files.Count == 1); Check("cifrado, faltando cifrar e texto comum são ditos como estão", of("talk").Bare == 0 && of("talk").Bad.Count == 0 && of("keys").Bare == 0 && of("films").Bare == 0 && of("steps").Bare == 1 && of("measures").Plain && of("measures").Bare == 0); Check("o que outra conta fechou é dito, e o arquivo fica igual", of("home").Bad.Count == 1 && of("home").Bad[0] == "casa.json" && Convert.ToBase64String(File.ReadAllBytes(Path.Combine(dir, "casa.json"))) == Convert.ToBase64String(odd));
                foreach (string x in Directory.GetFiles(dir, "*", SearchOption.AllDirectories)) File.Delete(x); Check("pasta vazia não inventa nada", Trove.Read(dir).TrueForAll(delegate(Trove.Group g) { return g.Files.Count == 0 && g.Bytes == 0; })); string[] whose = { "canais.dat|keys", "steam-cartas.json|home", "rotinas.json|steps", "ocorrencias.json|home", "consumo.json|measures", "conversa.json|talk", "boxbox.json|measures" }; foreach (string w in whose) if (Trove.Of(w.Split('|')[0]) != w.Split('|')[1]) Check("grupo errado: " + w, false);
            }
            finally { Directory.Delete(dir, true); }
        }
    }
}
