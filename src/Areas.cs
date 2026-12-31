using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// A part of the program that can be left out. What is left out does not run and does not appear.
    public sealed class Area
    {
        public readonly string Id, Name, About, More, Glyph; Area(string id, string name, string glyph, string about, string more) { Id = id; Name = name; Glyph = glyph; About = about; More = more; }
        public static readonly Area[] All = {
            new Area("agent", Lang.T("Agente"), "\uE99A", Lang.T("Usa programas e sites por você, conversa e ouve"), Lang.T("Atalho Ctrl + Shift + Espaço. Voz e chave de IA são opcionais e ficam desligadas até você ligar.")),
            new Area("games", Lang.T("Jogos"), "\uE7FC", Lang.T("FPS, biblioteca, benchmark e monitores sobre o jogo"), Lang.T("Reconhece o jogo aberto, guarda as partidas e aplica o modo de jogo.")),
            new Area("pc", Lang.T("Computador"), "\uE7F8", Lang.T("Temperaturas, energia, ventoinhas e quedas"), Lang.T("Controla o que este computador permitir e guarda o histórico de falhas.")),
            new Area("keys", Lang.T("Luz do teclado"), "\uE765", Lang.T("Cores e efeitos por zona"), Lang.T("Só funciona no Gigabyte G5 MF e em modelos com o mesmo teclado.")),
            new Area("day", Lang.T("Dia a dia"), "\uE787", Lang.T("Agenda, compras, gastos, notas e receitas"), Lang.T("Lembretes tocam mesmo com um jogo aberto.")) };
        public static Area Get(string id) { return Array.Find(All, delegate(Area a) { return a.Id == id; }); }

        /// A tab at the top, and the pages under it in order: page, name, and the area each one belongs to.
        public sealed class Tab { public string Id, Name, Glyph; public string[][] Pages; public Tab(string id, string name, string glyph, params string[][] pages) { Id = id; Name = name; Glyph = glyph; Pages = pages; } }
        static string[] P(string page, string name, string area) { return new string[] { page, name, area }; }
        public static readonly Tab[] Tabs = {
            new Tab("agent", Lang.T("Agente"), "\uE99A", P("talk", Lang.T("Conversa"), "agent"), P("tasks", Lang.T("Tarefas"), "agent"), P("mind", Lang.T("Memórias"), "agent"), P("models", Lang.T("Modelos"), "agent"), P("trial", Lang.T("Testes"), "agent")),
            new Tab("games", Lang.T("Jogos"), "\uE7FC", P("now", Lang.T("Ao vivo"), "games"), P("alerts", Lang.T("Avisos"), "games"), P("player", Lang.T("Perfil"), "games"), P("games", Lang.T("Biblioteca"), "games"), P("loads", "Downloads", "games"), P("friends", Lang.T("Amigos"), "games"), P("free", Lang.T("Grátis"), "games"), P("bench", "Benchmark", "games"), P("reels", Lang.T("Galeria"), "games"), P("hud", "Overlay", "games")),
            new Tab("pc", Lang.T("Computador"), "\uE7F8", P("now", Lang.T("Ao vivo"), "pc"), P("alerts", Lang.T("Avisos"), "pc"), P("machine", Lang.T("Desempenho"), "pc"), P("controls", Lang.T("Controles"), "pc"), P("cloak", Lang.T("Capa de privacidade"), "pc"), P("desk", Lang.T("Sua mesa"), "pc"), P("advice", Lang.T("Conselhos"), "pc"), P("memory", Lang.T("Diagnóstico"), "pc")),
            new Tab("day", Lang.T("Dia a dia"), "\uE787", P("day", Lang.T("Hoje"), "day"), P("net", Lang.T("Rede de casa"), "day"), P("cams", Lang.T("Câmeras"), "day")) };
        /// Whether there is a measurement to watch, or a folder chosen for them. Without it the page of the tests is not anywhere: who never measures would only find it empty.
        internal static bool Film; static bool Out(string page) { return page == "trial" && !Film; }
        /// The pages of an area that are out of the menu now, by name. One that another area still shows is not out.
        internal static List<string> Pages(string area, Config c, bool keys) { List<string> l = new List<string>(); foreach (Tab t in Tabs) foreach (string[] p in t.Pages) { string id = p[0]; if (!Out(id) && p[2] == area && !l.Contains(p[1]) && !Array.Exists(Tabs, delegate(Tab x) { return Open(x, c, keys).Exists(delegate(string[] y) { return y[0] == id; }); })) l.Add(p[1]); } return l; }
        /// The same ones, page and name, for who draws them.
        internal static List<string[]> Away(string area, Config c, bool keys) { List<string> names = Pages(area, c, keys); List<string[]> l = new List<string[]>(); foreach (Tab t in Tabs) foreach (string[] p in t.Pages) { string id = p[0]; if (p[2] == area && names.Contains(p[1]) && !l.Exists(delegate(string[] y) { return y[0] == id; })) l.Add(p); } return l; }
        /// The pages that are in the menu because of this area, each one once: page and name.
        internal static List<string[]> Shown(string area, Config c, bool keys) { List<string[]> l = new List<string[]>(); if (c.Has(area)) foreach (Tab t in Tabs) foreach (string[] p in Open(t, c, keys)) { string id = p[0]; if ((p[2] == area || area == "keys" && keys && id == "desk") && !l.Exists(delegate(string[] y) { return y[0] == id; })) l.Add(p); } return l; }
        /// The pages of a tab that exist with these areas. The desk belongs to the computer, and also to the light of the keyboard when there is one. The live one goes with the games and only shows under the computer without them.
        public static List<string[]> Open(Tab t, Config c, bool keys) { List<string[]> l = new List<string[]>(); foreach (string[] p in t.Pages) if (!Out(p[0]) && (c.Has(p[2]) || p[0] == "desk" && keys && c.Has("keys")) && !((p[0] == "now" || p[0] == "alerts") && t.Id == "pc" && c.Has("games"))) l.Add(p); return l; }
        public static Tab Of(string page, Config c, bool keys) { foreach (Tab t in Tabs) if (Open(t, c, keys).Exists(delegate(string[] p) { return p[0] == page; })) return t; return null; }
        /// Where the window opens: the last tab that still exists, or the first one.
        public static string First(Config c, bool keys) { foreach (Tab t in Tabs) { List<string[]> l = Open(t, c, keys); if (l.Count > 0) return l[0][0]; } return "settings"; }
    }

    /// How the agent behaves. It lives with the settings because the program near the clock needs the shortcut.
    public sealed class AgentSetup
    {
        public int Key { get; set; } public bool Eyes { get; set; } public bool Ready { get; set; } public bool Halo { get; set; } public int Pace { get; set; } /* 0 normal, 1 slower, to be followed with the eyes, 2 as fast as it goes */ public List<string> Never { get; set; } // Ready: stays open to answer the shortcut at once; Never: words of the windows and sites it must leave alone
        public const int Usual = 0x620; public AgentSetup() { Key = Usual; Halo = true; Never = new List<string>(); }
        public void Repair() { Pace = Math.Max(0, Math.Min(2, Pace)); if (Never == null) Never = new List<string>(); Never.RemoveAll(delegate(string s) { return string.IsNullOrEmpty(s) || s.Trim().Length < 2 || s.Length > 60; }); if (Never.Count > 60) Never.RemoveRange(60, Never.Count - 60); if (Key != 0 && ((Key & 255) == 0 || (Key >> 8 & 11) == 0 || Key >> 12 != 0)) Key = Usual; }
    }
}
