using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// A part of the program that can be left out. What is left out does not run and does not appear.
    public sealed class Area
    {
        public readonly string Id, Name, About, More, Glyph; Area(string id, string name, string glyph, string about, string more) { Id = id; Name = name; Glyph = glyph; About = about; More = more; }
        public static readonly Area[] All = {
            new Area("agent", "Agente", "\uE99A", "Usa programas e sites por você, conversa e ouve", "Atalho Ctrl + Shift + Espaço. Voz e chave de IA são opcionais e ficam desligadas até você ligar."),
            new Area("games", "Jogos", "\uE7FC", "FPS, biblioteca, benchmark e monitores sobre o jogo", "Reconhece o jogo aberto, guarda as partidas e aplica o modo de jogo."),
            new Area("pc", "Computador", "\uE7F8", "Temperaturas, energia, ventoinhas e quedas", "Controla o que este computador permitir e guarda o histórico de falhas."),
            new Area("keys", "Luz do teclado", "\uE765", "Cores e efeitos por zona", "Só funciona no Gigabyte G5 MF e em modelos com o mesmo teclado."),
            new Area("day", "Dia a dia", "\uE787", "Agenda, compras, gastos, notas e receitas", "Lembretes tocam mesmo com um jogo aberto.") };
        public static Area Get(string id) { return Array.Find(All, delegate(Area a) { return a.Id == id; }); }

        /// A tab at the top, and the pages under it in order: page, name, and the area each one belongs to.
        public sealed class Tab { public string Id, Name, Glyph; public string[][] Pages; public Tab(string id, string name, string glyph, params string[][] pages) { Id = id; Name = name; Glyph = glyph; Pages = pages; } }
        static string[] P(string page, string name, string area) { return new string[] { page, name, area }; }
        public static readonly Tab[] Tabs = {
            new Tab("agent", "Agente", "\uE99A", P("talk", "Conversa", "agent"), P("tasks", "Tarefas", "agent")),
            new Tab("games", "Jogos", "\uE7FC", P("now", "Ao vivo", "games"), P("alerts", "Avisos", "games"), P("games", "Biblioteca", "games"), P("free", "Grátis", "games"), P("bench", "Benchmark", "games"), P("hud", "Overlay", "games")),
            new Tab("pc", "Computador", "\uE7F8", P("now", "Ao vivo", "pc"), P("alerts", "Avisos", "pc"), P("machine", "Desempenho", "pc"), P("advice", "Conselhos", "pc"), P("memory", "Diagnóstico", "pc"), P("keys", "Teclado", "keys")),
            new Tab("day", "Dia a dia", "\uE787", P("day", "Dia a dia", "day")) };
        /// The pages of a tab that exist with these areas. The live one goes with the games and only shows under the computer without them.
        public static List<string[]> Open(Tab t, Config c, bool keys) { List<string[]> l = new List<string[]>(); foreach (string[] p in t.Pages) if (c.Has(p[2]) && !((p[0] == "now" || p[0] == "alerts") && t.Id == "pc" && c.Has("games")) && (p[0] != "keys" || keys)) l.Add(p); return l; }
        public static Tab Of(string page, Config c, bool keys) { foreach (Tab t in Tabs) if (Open(t, c, keys).Exists(delegate(string[] p) { return p[0] == page; })) return t; return null; }
        /// Where the window opens: the last tab that still exists, or the first one.
        public static string First(Config c, bool keys) { foreach (Tab t in Tabs) { List<string[]> l = Open(t, c, keys); if (l.Count > 0) return l[0][0]; } return "settings"; }
    }

    /// How the agent behaves. It lives with the settings because the program near the clock needs the shortcut.
    public sealed class AgentSetup
    {
        public int Key { get; set; } public bool Eyes { get; set; } public bool Ready { get; set; } public bool Halo { get; set; } public List<string> Never { get; set; } // Ready: stays open to answer the shortcut at once; Never: words of the windows and sites it must leave alone
        public const int Usual = 0x620; public AgentSetup() { Key = Usual; Halo = true; Never = new List<string>(); }
        public void Repair() { if (Never == null) Never = new List<string>(); Never.RemoveAll(delegate(string s) { return string.IsNullOrEmpty(s) || s.Trim().Length < 2 || s.Length > 60; }); if (Never.Count > 60) Never.RemoveRange(60, Never.Count - 60); if (Key != 0 && ((Key & 255) == 0 || (Key >> 8 & 11) == 0 || Key >> 12 != 0)) Key = Usual; }
    }
}
