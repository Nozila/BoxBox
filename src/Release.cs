using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace BoxBox
{
    /// What NVIDIA wrote about one version of the driver. Texts from outside: only shown, never obeyed or opened.
    public sealed class DriverRelease
    {
        public string Version, Date, Size, Page; public List<string> Games = new List<string>(), Fixes = new List<string>(); // Fixes: "Game: what was wrong" or only what was wrong
        const int Most = 60, Long = 320;
        static string Plain(string html) { string s = WebUtility.HtmlDecode(Regex.Replace(html ?? "", "<[^>]*>", " ")); s = Regex.Replace(s, @"[\s\u0000-\u001F]+", " ").Trim(); return s.Length > Long ? s.Substring(0, Long).TrimEnd() + "…" : s; }
        /// notes: as the service sends them, HTML with its signs written as %3C.
        public void Read(string notes)
        {
            if (string.IsNullOrEmpty(notes)) return; if (notes.Length > 200000) notes = notes.Substring(0, 200000); string h; try { h = Uri.UnescapeDataString(notes); } catch (UriFormatException) { h = notes; }
            foreach (Match m in Regex.Matches(h, @"<li[^>]*>(.*?)</li>", RegexOptions.IgnoreCase | RegexOptions.Singleline)) { string f = Regex.Replace(Plain(m.Groups[1].Value), @"\s*\[\d+(?:\s*[/,]\s*\d+)*\]\s*\.?$", ""); if (f.Length > 8 && Fixes.Count < Most && !Fixes.Contains(f)) Fixes.Add(f); }
            foreach (Match m in Regex.Matches(h, @"Game Ready for ([^<]{2,120})</b>", RegexOptions.IgnoreCase)) Title(Plain(m.Groups[1].Value)); foreach (string part in Regex.Split(h, @"<br\s*/?>|</p>|<ul|<b>", RegexOptions.IgnoreCase)) foreach (Match m in Regex.Matches(Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(part, "<[^>]*>", " ")), @"\s+", " ").Trim(), @"\b(?:including|includes|such as)(?: the launch of)? (.{2,900}?)(?:\.\s+(?=[A-Z])|\.?$)")) { string all = m.Groups[1].Value; foreach (string one in all.Contains(", ") ? all.Split(new string[] { ", " }, StringSplitOptions.None) : all.Split(new string[] { " and " }, StringSplitOptions.None)) Title(Regex.Replace(one, @"^and\s+", "")); }
        }
        void Title(string s) { s = s.Trim(' ', '.', ','); if (s.Length < 2 || s.Length > 70 || !Regex.IsMatch(s, @"^[A-Z0-9]") || Games.Count >= Most || Games.Exists(delegate(string g) { return Same(g, s); })) return; Games.Add(s); }
        static readonly Dictionary<string, string> bare = new Dictionary<string, string>(); static string Bare(string s) { s = s ?? ""; string b; lock (bare) { if (bare.TryGetValue(s, out b)) return b; if (bare.Count > 4000) bare.Clear(); return bare[s] = Bare_(s); } } // the same names are compared many times
        static string Bare_(string s) { return Regex.Replace(Regex.Replace(s, "[™®©]", "").ToLowerInvariant(), @"[^\p{L}\p{Nd}:]+", " ").Replace(" :", ":").Trim(); }
        /// The same game, with or without the subtitle: "Lua Torta" is "Lua Torta: Edição Completa", and is not "Lua Torta 2".
        public static bool Same(string a, string b) { a = Bare(a); b = Bare(b); if (a.Length < 2 || b.Length < 2) return false; if (a.Replace(":", "") == b.Replace(":", "")) return true; string s = a.Length < b.Length ? a : b, l = a.Length < b.Length ? b : a; return s.Length >= 4 && l.StartsWith(s + ":", StringComparison.Ordinal); }
        /// The game a fix is about: what comes before the first colon that is the name of one of the player's games.
        public static string About(string fix, ICollection<string> mine) { for (int i = fix.IndexOf(':'); i > 0; i = fix.IndexOf(':', i + 1)) { string of = fix.Substring(0, i); foreach (string part in of.Split('/')) foreach (string g in mine) if (Same(part, g)) return g; } return null; }
    }

    /// Whether it is worth changing the driver, for this computer and these games. Without a reason, the answer is to stay.
    public sealed class DriverCase
    {
        public string Kind, Title, Text; public List<string> Mine = new List<string>(), Fixes = new List<string>(); public List<DriverRelease> Newer = new List<DriverRelease>(); // Kind: go, try, stay, hold
        public bool Worth { get { return Kind == "go" || Kind == "try"; } }
        public const int Old = 180;
        static string Some(List<string> l) { return l.Count <= 3 ? string.Join(", ", l.ToArray()) : string.Join(", ", l.GetRange(0, 3).ToArray()) + Lang.T(" e mais ") + (l.Count - 3); }
        /// falls: how many times the card fell lately with nothing of ours in it. drivers: with how many versions it already fell. days: since the driver in use was installed, -1 when unknown.
        public static DriverCase Of(string here, DriverNews news, ICollection<string> games, bool laptop, int falls, int drivers, int days)
        {
            DriverCase c = new DriverCase(); if (news == null || news.Problem != null || !DriverNews.Newer(news.Version, here)) return null; foreach (DriverRelease r in news.All) if (DriverNews.Newer(r.Version, here)) c.Newer.Add(r); bool book = false; List<string> fixedOf = new List<string>();
            foreach (DriverRelease r in c.Newer) { foreach (string g in r.Games) foreach (string own in games) if (!c.Mine.Contains(own) && (DriverRelease.Same(g, own) || g.Contains(" & ") && Array.Exists(g.Split(new string[] { " & " }, StringSplitOptions.None), delegate(string half) { return DriverRelease.Same(half, own); }))) c.Mine.Add(own); foreach (string f in r.Fixes) { string g = DriverRelease.About(f, games); if (g != null) { c.Fixes.Add(f); if (!fixedOf.Contains(g)) fixedOf.Add(g); } else if (laptop && Regex.IsMatch(f, @"\b(?:notebook|laptop)s?\b", RegexOptions.IgnoreCase)) { c.Fixes.Add(f); book = true; } } }
            if (falls > 0 && drivers > 1) { c.Kind = "hold"; c.Title = Lang.T("Não troque por causa das quedas"); c.Text = Lang.T("A placa já caiu com ") + drivers + Lang.T(" versões do driver, então mais uma troca dificilmente resolve.") + (fixedOf.Count > 0 ? Lang.T(" Só há motivo se você tem o problema corrigido em ") + Some(fixedOf) + "." : ""); }
            else if (fixedOf.Count > 0) { c.Kind = "go"; c.Title = Lang.T("Vale trocar"); c.Text = Lang.T("Corrige um problema em ") + Some(fixedOf) + Lang.T(". Se você nunca viu o problema, não há pressa."); }
            else if (falls > 0) { c.Kind = "try"; c.Title = Lang.T("Vale testar"); c.Text = Lang.T("A placa caiu nos últimos dias. As notas não falam do seu caso, então é um teste, não uma promessa."); }
            else if (c.Mine.Count > 0) { c.Kind = "try"; c.Title = Lang.T("Vale trocar antes de jogar"); c.Text = Lang.T("A NVIDIA preparou esta versão para ") + Some(c.Mine) + "."; }
            else if (days >= Old) { c.Kind = "try"; c.Title = Lang.T("Vale atualizar quando der"); c.Text = Lang.T("O seu está instalado há ") + days / 30 + Lang.T(" meses. Correções de segurança só chegam em driver novo."); }
            else { c.Kind = "stay"; c.Title = Lang.T("Pode ficar com o seu"); c.Text = c.Newer.TrueForAll(delegate(DriverRelease r) { return r.Games.Count == 0 && r.Fixes.Count == 0; }) ? Lang.T("Não consegui ler as notas, e nada aqui pede a troca.") : book ? Lang.T("Nada para os seus jogos. Há correção para notebooks: troque só se for o seu problema.") : Lang.T("As notas não citam nenhum jogo seu."); }
            return c;
        }
        /// For the part without a window: reads what is on the disk.
        public static DriverCase Of(string here, DateTime since, DriverNews news, string folder, string chip, DateTime now)
        {
            List<string> games = new List<string>(); foreach (GameInfo g in Shelf.Read(Path.Combine(folder, "jogos.json")).Values) if (g != null && g.Name != null) games.Add(g.Name); return Of(here, news, games, (chip ?? "").Contains("Laptop"), Failures.All(Path.Combine(folder, "falhas.json")), Changes.Load(Path.Combine(folder, "mudancas.json")), since, now);
        }
        public static DriverCase Of(string here, DriverNews news, ICollection<string> games, bool laptop, List<Failure> failures, List<Change> changes, DateTime since, DateTime now)
        {
            List<Failure> g = failures.FindAll(delegate(Failure f) { return f.Graphics && !f.Out && f.Offset == 0 && f.When <= now && (now - f.When).TotalDays <= 60; }); return Of(here, news, games, laptop, Failures.Stock(g, 7, now), Diagnosis.Under(g, changes).Count, since == DateTime.MinValue ? -1 : (int)(now - since).TotalDays);
        }
    }

    /// The window: the card of the driver.
    sealed partial class Ui
    {
        bool driverAll; string driverDrawn, caseOf; DriverCase case_;
        static DriverNews SampleNews() { Only(); DriverNews n = new DriverNews { Version = "599.20", Date = "2026 dezembro 20", Size = "1.04 GB", Page = "https://www.nvidia.com/" }; DriverRelease r = new DriverRelease { Version = n.Version, Date = n.Date }; r.Games.Add("Estrada de Sal"); r.Fixes.Add("Estrada de Sal: Shadows may flicker at night"); r.Fixes.Add("Display may stay black after sleep on some monitors"); n.All.Add(r); return n; }
        DriverCase Case_(string mine, DateTime since) { string key = mine + news.Version + news.GetHashCode() + "|" + book.GetHashCode() + "|" + onDisk.Count; if (key == caseOf) return case_; caseOf = key; List<string> games = new List<string>(); foreach (GameInfo g in book.Games.Values) if (g != null && g.Name != null) games.Add(g.Name); foreach (Installed.Entry e in onDisk.Values) if (e.Game.Name != null && !games.Contains(e.Game.Name)) games.Add(e.Game.Name); return case_ = DriverCase.Of(mine, news, games, (DriverNews.Chip() ?? "").Contains("Laptop"), book.Failures, book.Changes, since, Today); }
        /// "2026 dezembro 20", as the site of NVIDIA answers, written the way the person reads a date. What is not a date stays as it came.
        internal static string Dated_(string s)
        {
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(s ?? "", @"^\s*(\d{4})\D+?([^\W\d]{3,})\W+(\d{1,2})\s*$"); if (!m.Success) return s; string word = Talk.Plain(m.Groups[2].Value); int day = int.Parse(m.Groups[3].Value), year = int.Parse(m.Groups[1].Value); foreach (System.Globalization.CultureInfo c in new System.Globalization.CultureInfo[] { new System.Globalization.CultureInfo("pt-BR"), new System.Globalization.CultureInfo("en-US") }) for (int i = 1; i <= 12; i++) if (Talk.Plain(c.DateTimeFormat.GetMonthName(i)) == word && day >= 1 && day <= DateTime.DaysInMonth(year, i)) return new DateTime(year, i, day).ToString(Lang.F("d 'de' MMMM 'de' yyyy"), Lang.Culture); return s;
        }
        /// Under the title of the card: the verdict, why, and what NVIDIA wrote.
        void DriverCase_(DriverCase c)
        {
            StackPanel to = Get<StackPanel>("DriverMore"); string key = c == null ? "" : c.Kind + "|" + c.Text + "|" + c.Newer.Count + "|" + driverAll; if (key == driverDrawn) return; driverDrawn = key; Glide.Clear(to); if (c == null) return; Border line = Rule(); line.Margin = new Thickness(0, 14, 0, 0); to.Children.Add(line); StackPanel said = new StackPanel(); to.Children.Add(said);
            Row(said, c.Kind == "go" ? "\uE73E" : c.Kind == "hold" ? "\uE7BA" : "\uE946", c.Kind == "go" ? "Good" : c.Kind == "hold" ? "Hot" : "Text", c.Title, c.Text, (FrameworkElement)null); foreach (string f in c.Fixes.GetRange(0, Math.Min(4, c.Fixes.Count))) to.Children.Add(Note_(f));
            int all = 0; foreach (DriverRelease r in c.Newer) all += r.Fixes.Count + r.Games.Count; if (all == 0) return; Button more = Chip(driverAll ? Lang.T("Fechar as notas") : c.Newer.Count > 1 ? Lang.T("Ver o que mudou em ") + c.Newer.Count + Lang.T(" versões") : Lang.T("Ver o que mudou"), delegate { driverAll = !driverAll; DriverText(); }); more.HorizontalAlignment = HorizontalAlignment.Left; more.Margin = new Thickness(0, 10, 0, 4); to.Children.Add(more); if (!driverAll) return;
            to.Children.Add(Small(Lang.T("Notas da NVIDIA, como ela escreveu, em inglês."))); foreach (DriverRelease r in c.Newer) { TextBlock t = new TextBlock(); t.Text = r.Version + (r.Date == null ? "" : ", " + Dated_(r.Date)); t.FontWeight = FontWeights.SemiBold; t.Margin = new Thickness(0, 12, 0, 2); to.Children.Add(t); if (r.Games.Count > 0) to.Children.Add(Small(Lang.T("Preparado para: ") + string.Join(", ", r.Games.ToArray()) + ".")); foreach (string f in r.Fixes) to.Children.Add(Note_(f)); }
        }
        FrameworkElement Note_(string s) { DockPanel d = new DockPanel(); d.Margin = new Thickness(0, 4, 0, 0); TextBlock dot = Small("•"); dot.Margin = new Thickness(2, 0, 9, 0); d.Children.Add(dot); TextBlock t = Small(s); t.TextWrapping = TextWrapping.Wrap; d.Children.Add(t); return d; }
    }
}
