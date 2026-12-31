using System;
using System.Collections.Generic;
using System.IO;

namespace BoxBox
{
    /// What a page can say of its own files: which one did not open, and what became of it. It only gives the words; how they look is of the page.
    internal static class Damaged
    {
        internal sealed class Note { public string File, Say; /* the sentence for the person */ public bool Kept; /* the damaged one is beside it, whole, with ".invalido" in the name */ public string At; /* where the damaged one is */ }
        /// The files each page is made of. What is only a copy of the internet, or can be read again from Windows, is not here.
        static readonly string[][] pages = {
            new string[] { "now", "partidas.json", "jogos.json" }, new string[] { "alerts", "falhas.json", "avisos.json" }, new string[] { "games", "jogos.json", "partidas.json", "aprendido.json", "mudancas.json", "ajustes-originais.json" }, new string[] { "loads", "steam-direto.json", "mudanca.json" }, new string[] { "player", "jogos.json", "partidas.json" }, new string[] { "friends", "amigos.json" }, new string[] { "free", "gratis.json", "desejos.json", "desejos-gog.json" },
            new string[] { "bench", "provas.json", "partidas.json" }, new string[] { "advice", "jogos.json", "partidas.json" }, new string[] { "machine", "placa-original.json", "driver-antes.json", "uso.json" }, new string[] { "memory", "falhas.json", "registros.json", "programas.json", "consumo.json" }, new string[] { "desk", "mesa.json" },
            new string[] { "talk", "conversa.json", "passos.json", "desenhos.json" }, new string[] { "tasks", "conversa.json", "rotinas.json" }, new string[] { "mind", "conversa.json", "rotinas.json" }, new string[] { "day", "conversa.json" }, new string[] { "net", "rede.json", "portas.json", "casa.json", "cenas.json" }, new string[] { "cams", "cameras.json", "ocorrencias.json" }, new string[] { "settings", "boxbox.json" }, new string[] { "assist", "boxbox.json", "ia.json" } };
        internal static string[] Files(string page) { string[] l = Array.Find(pages, delegate(string[] x) { return x[0] == page; }); if (l == null) return new string[0]; string[] r = new string[l.Length - 1]; Array.Copy(l, 1, r, 0, r.Length); return r; }
        /// Everything of this page that did not open. Empty when all is well, or when the files do not exist yet: an empty page is not a damaged one.
        internal static List<Note> Of(string folder, string page)
        {
            List<Note> l = new List<Note>(); if (folder != null) foreach (string n in Files(page)) { Note x = One(Path.Combine(folder, n)); if (x != null) l.Add(x); } return l;
        }
        internal static Note One(string file)
        {
            string name = Path.GetFileName(file), bad = file + ".invalido", why = Unread.Why(file); if (why != null) return new Note { File = name, Say = why + " " + Lang.T("Nada foi escrito por cima dele."), At = file }; bool torn = Store.Torn(file, true), kept = File.Exists(bad); if (!torn && !kept) return null;
            if (torn && !kept) return new Note { File = name, Say = Lang.T("O arquivo ") + name + Lang.T(" está danificado. Ele continua como estava, e nada foi escrito por cima."), At = file };
            return new Note { File = name, Kept = true, At = bad, Say = Lang.T("O arquivo ") + name + (File.Exists(file) && !torn ? Lang.T(" estava danificado. Segui com outro, e o danificado está guardado.") : Lang.T(" estava danificado, e está guardado.")) };
        }
    }
}
