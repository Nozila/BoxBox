using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// What the drivers of AMD and Intel do with the picture of a game: the counterpart of the settings page of NVIDIA. Written from the public headers of each maker (ADLX and IGCL), and not yet proven on a real card.
    static class CardLook
    {
        /// Name, what it does, and the names of the choices when they are not a number nor a yes or no: "value=name".
        static Dictionary<string, string[]> known; static bool english; static Dictionary<string, string[]> Known { get { if (known == null || english != Lang.En) { english = Lang.En; known = All_(); } return known; } }
        static Dictionary<string, string[]> All_()
        {
            return new Dictionary<string, string[]> {
            { "lag", new string[] { "Anti-Lag", Lang.T("A placa espera menos quadros na fila, e a resposta fica mais rápida.") } }, { "chill", new string[] { "Radeon Chill", Lang.T("Baixa o FPS quando nada se mexe na tela. Menos calor e menos ruído.") } }, { "chillmin", new string[] { Lang.T("FPS parado"), Lang.T("O menor que ele usa, com a cena parada.") } }, { "chillmax", new string[] { Lang.T("FPS em movimento"), Lang.T("O maior que ele usa, com a cena em movimento.") } },
            { "boost", new string[] { "Radeon Boost", Lang.T("Diminui a resolução só enquanto você vira rápido.") } }, { "boostat", new string[] { Lang.T("Resolução mínima"), Lang.T("Até onde ela pode cair no movimento.") } }, { "sharp", new string[] { Lang.T("Nitidez da imagem"), Lang.T("Realça o detalhe que o jogo suavizou.") } }, { "sharpat", new string[] { Lang.T("Força da nitidez"), Lang.T("Demais deixa contornos claros nas bordas.") } },
            { "esync", new string[] { "Enhanced Sync", Lang.T("Menos corte na imagem que sem V-Sync, e menos atraso que com ele.") } }, { "vsync", new string[] { "V-Sync", Lang.T("Evita imagem cortada, mas soma atraso."), "0=" + Lang.T("Sempre desligado"), "1=" + Lang.T("Desligado, a não ser que o jogo peça"), "2=" + Lang.T("Ligado, a não ser que o jogo recuse"), "3=" + Lang.T("Sempre ligado") } },
            { "frtc", new string[] { Lang.T("Limite de FPS"), Lang.T("Segura o jogo mesmo quando ele não tem essa opção.") } }, { "frtcat", new string[] { Lang.T("FPS máximo"), Lang.T("Um pouco abaixo da taxa da tela costuma dar a resposta mais lisa.") } }, { "mlaa", new string[] { Lang.T("Suavização da imagem inteira"), Lang.T("Alisa as bordas depois do quadro pronto. Também embaça textos.") } },
            { "aniso", new string[] { Lang.T("Filtro anisotrópico"), Lang.T("Deixa o chão nítido ao longe. Custa pouco.") } }, { "anisoat", new string[] { Lang.T("Força do filtro"), Lang.T("Em jogos novos, prefira a opção do próprio jogo."), "2=2x", "4=4x", "8=8x", "16=16x" } }, { "tess", new string[] { Lang.T("Detalhe das superfícies"), Lang.T("Quanto o driver divide cada superfície em jogos com tesselação."), "0=" + Lang.T("O driver escolhe"), "1=" + Lang.T("O jogo escolhe"), "2=" + Lang.T("Eu escolho") } }, { "tessat", new string[] { Lang.T("Máximo de divisões"), Lang.T("Menos divisões, menos trabalho para a placa."), "1=" + Lang.T("Desligado"), "2=2x", "4=4x", "6=6x", "8=8x", "16=16x", "32=32x", "64=64x" } },
            { "rsr", new string[] { "Radeon Super Resolution", Lang.T("Escolha no jogo uma resolução menor, em tela cheia: o driver aumenta a imagem até a da tela.") } }, { "rsrat", new string[] { Lang.T("Nitidez da imagem aumentada"), Lang.T("Demais deixa contornos claros nas bordas.") } }, { "fluid", new string[] { "Fluid Motion Frames", Lang.T("O driver cria quadros no meio. A imagem fica mais lisa, a resposta não.") } }, { "zero", new string[] { Lang.T("Ventoinhas paradas no frio"), Lang.T("A placa desliga as ventoinhas com pouco trabalho.") } },
            { "latency", new string[] { Lang.T("Baixa latência"), Lang.T("Diminui a fila de quadros antes da tela."), "0=" + Lang.T("Desligado"), "1=" + Lang.T("Ligado"), "2=" + Lang.T("Ligado, com clock alto") } }, { "flip", new string[] { Lang.T("Sincronia com a tela"), Lang.T("Quem espera quem: o jogo ou a tela."), "1=" + Lang.T("O jogo escolhe"), "2=" + Lang.T("V-Sync desligado"), "4=" + Lang.T("V-Sync ligado"), "8=" + Lang.T("Corte disfarçado"), "16=" + Lang.T("Quadro mais novo"), "32=" + Lang.T("Até a taxa da tela") } },
            { "pacing", new string[] { Lang.T("Ritmo dos quadros"), Lang.T("Deixa o intervalo entre os quadros mais igual."), "0=" + Lang.T("Desligado"), "1=" + Lang.T("Ligado, sem suavizar"), "2=" + Lang.T("Mais liso"), "3=" + Lang.T("Para disputa") } }, { "af", new string[] { Lang.T("Filtro anisotrópico"), Lang.T("Deixa o chão nítido ao longe. Custa pouco."), "0=" + Lang.T("O jogo escolhe"), "2=2x", "4=4x", "8=8x", "16=16x" } }, { "texture", new string[] { Lang.T("Qualidade das texturas"), Lang.T("Quanto o driver simplifica o filtro."), "0=" + Lang.T("Desempenho"), "1=" + Lang.T("Equilibrado"), "2=" + Lang.T("Qualidade") } },
            { "freesync", new string[] { "FreeSync", Lang.T("A tela acompanha o ritmo do jogo. Vale em todas as telas da placa que têm isso.") } }, { "wholepixels", new string[] { Lang.T("Escala por pixels inteiros"), Lang.T("Aumenta jogos antigos sem borrar.") } }, { "colorat", new string[] { Lang.T("Cor da tela"), Lang.T("Mais viva ou mais apagada, pelo próprio driver.") } },
            { "arcsync", new string[] { "Arc Sync", Lang.T("A tela acompanha o ritmo do jogo. As opções com limite servem para tela que pisca."), "1=" + Lang.T("O driver escolhe"), "2=" + Lang.T("Faixa inteira da tela"), "3=" + Lang.T("Pouco limitada"), "4=" + Lang.T("Bem limitada"), "5=" + Lang.T("Desligado"), "6=" + Lang.T("Como a tela pede") } },
            { "cmaa", new string[] { Lang.T("Suavização de bordas"), Lang.T("A da Intel, mais leve que o MSAA."), "0=" + Lang.T("Desligado"), "1=" + Lang.T("No lugar do MSAA"), "2=" + Lang.T("Junto com a do jogo") } }, { "made", new string[] { Lang.T("Quadros criados"), Lang.T("Só em jogos com geração de quadros da Intel. A resposta não melhora."), "0=" + Lang.T("O jogo escolhe"), "1=2x", "2=3x", "3=4x" } } };
        }
        public static bool Has(string id) { return Known.ContainsKey(id); } public static string Name(string id) { return Known[id][0]; } public static string Says(string id) { return Known[id][1]; }
        /// The choices this card accepts, among the ones that have a name here. null when there is nothing to choose.
        internal static Dial_ Pick(string id, int now, Predicate<int> may) { List<int> v = new List<int>(); List<string> n = new List<string>(); string[] k = Known[id]; for (int i = 2; i < k.Length; i++) { int cut = k[i].IndexOf('='), value = int.Parse(k[i].Substring(0, cut)); if (!may(value)) continue; v.Add(value); n.Add(k[i].Substring(cut + 1)); } if (v.Count < 2 || !v.Contains(now)) return null; return new Dial_ { Id = id, Look = true, Values = v.ToArray(), Names = n.ToArray(), Now = now, Max = v[v.Count - 1] }; }
        internal static Dial_ Turn(string id, bool now) { return new Dial_ { Id = id, Look = id != "zero", Switch = true, Max = 1, Now = now ? 1 : 0 }; }
        internal static Dial_ Level(string id, string under, int now, int min, int max, int step) { return max <= min || max - min > 100000 || now < min || now > max ? null : new Dial_ { Id = id, Look = true, Under = under, Min = min, Max = max, Step = Math.Max(1, step), Now = now, Unit = id == "frtcat" || id.StartsWith("chillm") ? " FPS" : "%" }; }
        /// The ones AMD says cannot be on at the same time. Turning one on turns the others off here too, so that the screen never promises both.
        internal static string[] Against(string id) { return id == "chill" ? new string[] { "lag", "boost" } : id == "lag" || id == "boost" ? new string[] { "chill" } : new string[0]; }
        /// How a choice reads in a sentence.
        public static string Say(string id, int v) { if (id == "curve") return Lang.T("própria"); /* the number is only the name of the drawing */ string[] k; if (!Known.TryGetValue(id, out k)) return v.ToString(Lang.Culture); if (k.Length == 2 && !id.EndsWith("at") && !id.StartsWith("chillm")) return v > 0 ? Lang.T("ligado") : Lang.T("desligado"); for (int i = 2; i < k.Length; i++) if (k[i].StartsWith(v + "=")) return k[i].Substring(k[i].IndexOf('=') + 1); return v.ToString(Lang.Culture); }
    }

    /// Radeon: the settings of the picture, through the services that ADLX gives for them. The number of each function is its place in the public header.
    sealed class RadeonLook
    {
        internal delegate int Whole(IntPtr me, out IntPtr o); internal delegate int Each(IntPtr me, IntPtr gpu, out IntPtr o); internal delegate int Ask(IntPtr me, [MarshalAs(UnmanagedType.LPWStr)] string id, out IntPtr o); internal delegate int Yes(IntPtr me, out byte v); internal delegate int Turn(IntPtr me, byte v); internal delegate int Get_(IntPtr me, out int v); internal delegate int Put(IntPtr me, int v); internal delegate int Range(IntPtr me, out Span s); [StructLayout(LayoutKind.Sequential)] internal struct Span { public int Min, Max, Step; }
        /// id|place in the services|is it on|turn it|levels: name,range,read,write
        static readonly string[] Table = { "lag|3|4|5", "chill|4|4|8|chillmin,5,6,9|chillmax,5,7,10", "boost|5|4|7|boostat,5,6,8", "sharp|6|4|7|sharpat,5,6,8", "esync|7|4|5", "vsync|8|5|6", "frtc|9|4|7|frtcat,5,6,8", "mlaa|11|4|5", "aniso|12|4|6|anisoat,0,5,7", "tess|13|4|6|tessat,0,5,7", "rsr|14|4|5|rsrat,6,7,8", "fluid|17|4|5" };
        readonly Dictionary<string, IntPtr> parts = new Dictionary<string, IntPtr>(); readonly Dictionary<string, int[]> slots = new Dictionary<string, int[]>(); readonly List<IntPtr> held;
        static T At<T>(IntPtr o, int slot) where T : class { return RadeonTune.At<T>(o, slot); } static bool Good(int r) { return RadeonTune.Good(r); }
        /// services: what the system gave for these settings; held: where every object taken goes, to be given back at the end.
        public RadeonLook(IntPtr services, IntPtr gpu, List<IntPtr> held)
        {
            this.held = held; if (services == IntPtr.Zero || gpu == IntPtr.Zero) return; IntPtr newer; if (!Good(At<Ask>(services, 2)(services, "IADLX3DSettingsServices1", out newer))) newer = IntPtr.Zero; Keep(newer);
            foreach (string t in Table)
            {
                string[] p = t.Split('|'); int at = int.Parse(p[1]); IntPtr from = at > 16 ? newer : services, o = IntPtr.Zero; if (from == IntPtr.Zero) continue; int r = at == 14 || at == 17 ? At<Whole>(from, at)(from, out o) : At<Each>(from, at)(from, gpu, out o); if (!Good(r) || Keep(o) == IntPtr.Zero) continue; byte may; if (!Good(At<Yes>(o, 3)(o, out may)) || may == 0) continue;
                parts[p[0]] = o; slots[p[0]] = new int[] { 0, int.Parse(p[2]), int.Parse(p[3]) }; for (int i = 4; i < p.Length; i++) { string[] l = p[i].Split(','); parts[l[0]] = o; slots[l[0]] = new int[] { int.Parse(l[1]), int.Parse(l[2]), int.Parse(l[3]) }; }
            }
        }
        IntPtr Keep(IntPtr p) { if (p != IntPtr.Zero) held.Add(p); return p; }
        static bool Many(string id) { return id == "vsync" || id == "tess" || id == "anisoat" || id == "tessat"; } static bool Leveled(string id) { return id.EndsWith("at") || id.StartsWith("chillm"); }
        public bool Has(string id) { return parts.ContainsKey(id); }
        public void Add(List<Dial_> l)
        {
            foreach (string t in Table)
            {
                string[] p = t.Split('|'); int? now = Get(p[0]); if (now == null) continue; Dial_ d = Many(p[0]) ? CardLook.Pick(p[0], now.Value, delegate { return true; }) : CardLook.Turn(p[0], now.Value > 0); if (d == null) continue; l.Add(d);
                for (int i = 4; i < p.Length; i++) { string id = p[i].Split(',')[0]; int? v = Get(id); if (v == null) continue; Dial_ x; if (Many(id)) { x = CardLook.Pick(id, v.Value, delegate { return true; }); if (x != null) x.Under = p[0]; } else { Span s; IntPtr o = parts[id]; x = !Good(At<Range>(o, slots[id][0])(o, out s)) ? null : CardLook.Level(id, p[0], v.Value, s.Min, s.Max, s.Step); } if (x != null) { if (id == "tessat") x.UnderAt = 2; l.Add(x); } }
            }
        }
        public int? Get(string id) { IntPtr o; if (!parts.TryGetValue(id, out o)) return null; if (Many(id) || Leveled(id)) { int v; return Good(At<Get_>(o, slots[id][1])(o, out v)) ? v : (int?)null; } byte on; return Good(At<Yes>(o, slots[id][1])(o, out on)) ? on != 0 ? 1 : 0 : (int?)null; }
        public int Set(string id, int v) { IntPtr o; if (!parts.TryGetValue(id, out o)) return -1; int r = Many(id) || Leveled(id) ? At<Put>(o, slots[id][2])(o, v) : At<Turn>(o, slots[id][2])(o, (byte)(v > 0 ? 1 : 0)); return Good(r) ? 0 : r; }
    }

    /// Arc and the chips inside Intel's processors: the same through IGCL, where every setting goes by one function and says itself what it accepts.
    sealed class ArcLook
    {
        internal delegate int Pass(IntPtr device, IntPtr data); internal const int Details = 72, Room = 56; readonly IntPtr device; readonly Pass set; readonly Dictionary<string, int[]> have = new Dictionary<string, int[]>(); readonly List<Dial_> found = new List<Dial_>();
        /// id|number of the setting|id of its level. For the ones of a level, on or off comes first.
        static readonly string[] Table = { "latency|16|", "frtc|2|frtcat", "flip|9|", "pacing|0|", "sharp|7|sharpat", "af|3|", "texture|5|", "cmaa|4|", "made|17|" };
        public ArcLook(IntPtr device, Pass can, Pass set)
        {
            this.device = device; this.set = set; if (device == IntPtr.Zero || can == null || set == null) return; IntPtr caps = Clean(24), list = IntPtr.Zero; try
            {
                Marshal.WriteInt32(caps, 0, 24); if (can(device, caps) != 0) return; int n = Marshal.ReadInt32(caps, 8); if (n <= 0 || n > 64) return; list = Clean(n * Details); Marshal.WriteIntPtr(caps, 16, list); if (can(device, caps) != 0) return; n = Math.Min(n, Marshal.ReadInt32(caps, 8));
                foreach (string t in Table) for (int i = 0; i < n; i++) { string[] p = t.Split('|'); IntPtr d = IntPtr.Add(list, i * Details); if (Marshal.ReadInt32(d, 0) != int.Parse(p[1])) continue; Take(p[0], p[2], int.Parse(p[1]), Marshal.ReadInt32(d, 4), d); break; }
            }
            finally { Marshal.FreeHGlobal(caps); if (list != IntPtr.Zero) Marshal.FreeHGlobal(list); }
        }
        static IntPtr Clean(int size) { IntPtr p = Marshal.AllocHGlobal(size); for (int i = 0; i < size; i += 4) Marshal.WriteInt32(p, i, 0); return p; }
        void Take(string id, string level, int number, int kind, IntPtr d)
        {
            have[id] = new int[] { number, kind }; int? now = Get(id); if (now == null) { have.Remove(id); return; } Dial_ x = null, y = null; if (kind == 4) { long mask = Marshal.ReadInt64(d, 8); x = CardLook.Has(id) ? CardLook.Pick(id, now.Value, delegate(int v) { return id == "flip" ? (mask & v) != 0 : v < 63 && (mask >> v & 1) != 0; }) : null; if (x == null && (id == "sharp" || id == "frtc")) x = CardLook.Turn(id, now.Value > 0); }
            else if (kind == 0) x = CardLook.Turn(id, now.Value > 0); else if ((kind == 2 || kind == 3) && level != "") { have[level] = new int[] { number, kind }; int? v = Get(level); x = CardLook.Turn(id, now.Value > 0); int min = Marshal.ReadInt32(d, 12), max = Marshal.ReadInt32(d, 16); if (v != null) { have[level] = new int[] { number, kind, min, max }; y = CardLook.Level(level, id, Math.Max(min, Math.Min(max, v.Value)), min, max, Marshal.ReadInt32(d, 20)); } if (y == null) { have.Remove(level); x = null; } else have[id] = have[level]; }
            if (x == null) { have.Remove(id); return; } found.Add(x); if (y != null) found.Add(y);
        }
        public bool Has(string id) { return have.ContainsKey(id); } public void Add(List<Dial_> l) { foreach (Dial_ d in found) { int? v = Get(d.Id); if (v == null) continue; d.Now = v.Value; l.Add(d); } }
        /// The whole computer, and not one program: the name goes empty.
        IntPtr Letter(int number, int kind, bool write, IntPtr empty) { IntPtr b = Clean(Room); Marshal.WriteInt32(b, 0, Room); Marshal.WriteInt32(b, 8, number); Marshal.WriteIntPtr(b, 16, empty); Marshal.WriteByte(b, 25, (byte)(write ? 1 : 0)); Marshal.WriteInt32(b, 28, kind); return b; }
        /// On or off in the first four bytes, and the level after them. A choice of a list is the first number alone.
        bool Read(int[] k, out int first, out int second) { first = second = 0; IntPtr none = Clean(4), b = Letter(k[0], k[1], false, none); try { if (set(device, b) != 0) return false; first = k[1] == 4 ? Marshal.ReadInt32(b, 32) : Marshal.ReadByte(b, 32) != 0 ? 1 : 0; second = Marshal.ReadInt32(b, 36); return true; } finally { Marshal.FreeHGlobal(b); Marshal.FreeHGlobal(none); } }
        static bool Leveled(string id) { return id.EndsWith("at"); }
        public int? Get(string id) { int[] k; int a, b; if (!have.TryGetValue(id, out k) || !Read(k, out a, out b)) return null; return !Leveled(id) ? a : k.Length > 3 ? Math.Max(k[2], Math.Min(k[3], b)) : b; } // with the setting off, the driver may answer a level that it would refuse
        public int Set(string id, int v)
        {
            int[] k; int a, c; if (!have.TryGetValue(id, out k)) return -1; if (!Read(k, out a, out c)) return -1; if (Leveled(id)) c = v; else a = v; if (k.Length > 3) c = Math.Max(k[2], Math.Min(k[3], c)); IntPtr none = Clean(4), b = Letter(k[0], k[1], true, none); try { if (k[1] == 4) Marshal.WriteInt32(b, 32, a); else { Marshal.WriteByte(b, 32, (byte)(a > 0 ? 1 : 0)); if (k[1] != 0) Marshal.WriteInt32(b, 36, c); } return set(device, b); } finally { Marshal.FreeHGlobal(b); Marshal.FreeHGlobal(none); }
        }
    }
}
