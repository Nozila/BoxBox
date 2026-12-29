using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace BoxBox
{
    /// A picture or a file that the person picked to go with a request to an agent. Its content goes inside the message, in the forms of https://agentclientprotocol.com/protocol/v1/content; the agent gets no way to read anything else.
    sealed class Enclosure
    {
        internal const int Many = 8; internal const long Heavy = 10 << 20;
        public string Name, Mime, Uri, Text; public byte[] Data; public bool Picture;
        /// What it is by its first bytes, and not by the end of its name. null when it is not a picture that the agents know.
        static string Kind(byte[] b, int n)
        {
            if (n >= 8 && b[0] == 0x89 && b[1] == 'P' && b[2] == 'N' && b[3] == 'G') return "image/png"; if (n >= 3 && b[0] == 0xff && b[1] == 0xd8 && b[2] == 0xff) return "image/jpeg"; if (n >= 6 && b[0] == 'G' && b[1] == 'I' && b[2] == 'F' && b[3] == '8') return "image/gif"; return n >= 12 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P' ? "image/webp" : null;
        }
        /// Why these cannot go, or null. pictures and files: what the agent says it takes; null when it was never asked.
        internal static string Refused(List<Enclosure> l, bool? pictures, bool? files) { if (pictures == false && l.Exists(delegate(Enclosure e) { return e.Picture; })) return Lang.T("Este agente não aceita imagens."); return files == false && l.Exists(delegate(Enclosure e) { return !e.Picture; }) ? Lang.T("Este agente não aceita arquivos.") : null; }
        /// Looks at each one. whole: also brings the content. When one does not serve, none goes, and bad says which.
        internal static List<Enclosure> Take(List<string> paths, bool whole, out string bad)
        {
            List<Enclosure> l = new List<Enclosure>(); bad = null; long all = 0; if (paths == null) return l; if (paths.Count > Many) { bad = Lang.T("São no máximo 8 anexos por pedido."); return l; } foreach (string f in paths)
            {
                string name = f; try
                {
                    if (f == null || !Path.IsPathRooted(f) || f.StartsWith(@"\\") || f.StartsWith("//")) { bad = Lang.T("Só mando arquivos deste computador."); return l; } name = Path.GetFileName(f); Enclosure e = new Enclosure { Name = Peer.Row(name, 120), Uri = new Uri(f).AbsoluteUri };
                    using (FileStream s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        long size = s.Length; all += size; if (size == 0) { bad = Lang.T("Este arquivo está vazio: ") + e.Name; return l; } if (all > Heavy) { bad = Lang.T("Os anexos passam de 10 MB. Tire algum."); return l; }
                        byte[] b = new byte[whole ? (int)size : (int)Math.Min(size, 16)]; int n = 0; while (n < b.Length) { int k = s.Read(b, n, b.Length - n); if (k <= 0) break; n += k; } if (n < b.Length) Array.Resize(ref b, n); e.Mime = Kind(b, n); e.Picture = e.Mime != null; if (whole) { if (!e.Picture) e.Text = Words(b); if (e.Text == null) e.Data = b; if (!e.Picture) e.Mime = e.Text != null ? "text/plain" : n > 4 && b[0] == '%' && b[1] == 'P' && b[2] == 'D' && b[3] == 'F' ? "application/pdf" : "application/octet-stream"; }
                    }
                    l.Add(e);
                }
                catch (IOException) { bad = Lang.T("Não consegui ler este arquivo: ") + Peer.Row(name, 120); return l; } catch (UnauthorizedAccessException) { bad = Lang.T("Não consegui ler este arquivo: ") + Peer.Row(name, 120); return l; } catch (ArgumentException) { bad = Lang.T("Só mando arquivos deste computador."); return l; } catch (NotSupportedException) { bad = Lang.T("Só mando arquivos deste computador."); return l; } catch (UriFormatException) { bad = Lang.T("Só mando arquivos deste computador."); return l; }
            }
            return l;
        }
        /// The text of a file, or null when it is not text.
        static string Words(byte[] b)
        {
            try { if (b.Length > 1 && b[0] == 0xff && b[1] == 0xfe) return new UnicodeEncoding(false, true, true).GetString(b, 2, b.Length - 2); int at = b.Length > 2 && b[0] == 0xef && b[1] == 0xbb && b[2] == 0xbf ? 3 : 0; return Array.IndexOf(b, (byte)0) >= 0 ? null : new UTF8Encoding(false, true).GetString(b, at, b.Length - at); } catch (ArgumentException) { return null; }
        }
        internal Dictionary<string, object> Block() { if (Picture) return Ai.Map("type", "image", "mimeType", Mime, "data", Convert.ToBase64String(Data)); return Ai.Map("type", "resource", "resource", Text != null ? Ai.Map("uri", Uri, "mimeType", Mime, "text", Text) : Ai.Map("uri", Uri, "mimeType", Mime, "blob", Convert.ToBase64String(Data))); }
        /// How it is shown in the conversation.
        internal string Says { get { return Tag(Picture, Name); } } internal static string Tag(bool picture, string name) { return "[" + (picture ? Lang.T("Imagem") : Lang.T("Arquivo")) + (string.IsNullOrEmpty(name) ? "" : ": " + name) + "]"; }
    }
}
