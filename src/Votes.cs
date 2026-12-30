using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// What people think of each AI. The person begins it, sees every word before anything leaves, and is the one who sends it, on a page of GitHub. What stays here is only how many minutes each one has worked, so that nobody rates what was not used.
    public sealed class Votes
    {
        public const string Name = "avaliacoes.json"; public const int Least = 10; public const int Longest = 600; static readonly object gate = new object();
        public Dictionary<string, double> Minutes { get; set; } public Votes() { Minutes = new Dictionary<string, double>(); }
        /// What it can have been used for. The person marks it: the program does not say what it saw.
        internal static readonly string[] Uses = { Lang.T("Conversar"), Lang.T("Usar o computador"), Lang.T("Desenhar"), Lang.T("Pesquisar"), Lang.T("Escrever textos") };
        /// Added with each release, from what people sent: how many, and the average from 1 to 5. Apart from what was measured here.
        sealed class Crowd { public int People; public double Mean; } static readonly Dictionary<string, Crowd> Known = new Dictionary<string, Crowd>();
        internal static string Said(string id) { Crowd c; return id == null || !Known.TryGetValue(id, out c) || c.People < 3 ? null : Lang.T("Comunidade: ") + c.Mean.ToString("0.0", Lang.Culture) + Lang.T(" de 5, ") + c.People + Lang.T(" pessoas."); }

        internal static Votes Load(string folder) { try { string f = Path.Combine(folder, Name); Votes v = File.Exists(f) ? new JavaScriptSerializer().Deserialize<Votes>(File.ReadAllText(f)) : null; if (v != null && v.Minutes != null) return v; } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return new Votes(); }
        internal static void Worked(string folder, string id, double minutes)
        {
            if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(id) || !(minutes > 0) || minutes > 600) return; lock (gate) { Votes v = Load(folder); double had; v.Minutes.TryGetValue(id, out had); v.Minutes[id] = Math.Round(had + minutes, 2); Store.Write(Path.Combine(folder, Name), new JavaScriptSerializer().Serialize(v)); }
        }
        /// How many minutes are still missing before it can be rated.
        internal int Lacks(string id) { double m; Minutes.TryGetValue(id ?? "", out m); return Math.Max(0, (int)Math.Ceiling(Least - m)); }

        /// How each one is known in the notes: the models of this computer by their name there, the others by service and model.
        internal static string Id(Place x) { return x.Maker == Motor.Id ? x.Model : x.Model == null ? x.Maker : x.Key; }
        /// Everything that will be sent, as the person sees it.
        internal static string Letter(string name, string id, int stars, ICollection<string> uses, string words, string version)
        {
            StringBuilder b = new StringBuilder(); b.Append(Lang.T("IA: ")).Append(name).Append(" (").Append(id).Append(")\n").Append(Lang.T("Nota: ")).Append(stars).Append(Lang.T(" de 5")).Append('\n').Append(Lang.T("Usei para: ")).Append(uses.Count == 0 ? Lang.T("não disse") : string.Join(", ", new List<string>(uses).ToArray())).Append('\n').Append("Box Box ").Append(version); words = (words ?? "").Trim(); if (words.Length > Longest) words = words.Substring(0, Longest); if (words != "") b.Append("\n\n").Append(words); return b.ToString();
        }
        /// The form of the repository, already filled in. It is the form that puts the label: GitHub answers "not found" to an address that asks for a label when who opens it may not put one, which is everybody but the owner.
        internal static string Address(string name, string id, int stars, ICollection<string> uses, string words, string version)
        {
            words = (words ?? "").Trim(); if (words.Length > Longest) words = words.Substring(0, Longest); StringBuilder b = new StringBuilder("https://github.com/Nozila/BoxBox/issues/new?template=avaliacao.yml"); Action<string, string> add = delegate(string k, string v) { if (v != "") b.Append('&').Append(k).Append('=').Append(Uri.EscapeDataString(v)); }; add("title", Lang.T("Avaliação: ") + name); add("ia", name + " (" + id + ")"); add("nota", stars.ToString()); add("uso", string.Join(", ", new List<string>(uses).ToArray())); add("versao", version); add("palavras", words); return b.ToString();
        }
    }

    sealed partial class Ui
    {
        string rating; int stars_; readonly List<string> ratedFor = new List<string>(); string rateWords = ""; Votes votes;
        void Rate_(string id) { rating = rating == id ? null : id; stars_ = 0; ratedFor.Clear(); rateWords = ""; ShowAssist(); }
        /// Under the model in use: the way in, or how long it still has to work first.
        FrameworkElement RateRow(string id_, string name_)
        {
            string version_ = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
            StackPanel all = new StackPanel(); all.Margin = new Thickness(0, 0, 0, 12); if (votes == null || rating != id_) votes = example ? new Votes() : Votes.Load(Folder); int lacks = example ? 0 : votes.Lacks(id_); string crowd = Votes.Said(id_);
            if (rating != id_) { DockPanel d = new DockPanel(); Button go = Chip(Lang.T("Avaliar"), delegate { Rate_(id_); }); go.IsEnabled = lacks == 0; AutomationProperties.SetName(go, Lang.T("Avaliar") + " " + name_); DockPanel.SetDock(go, Dock.Right); d.Children.Add(go); TextBlock t = Small(crowd ?? (lacks == 0 ? Lang.T("A comunidade ainda não avaliou esta IA.") : Lang.T("Dá para avaliar depois de ") + Votes.Least + Lang.T(" minutos de trabalho dela. Faltam ") + lacks + ".")); t.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(t); all.Children.Add(d); return all; }
            Action<TextBlock> gap = delegate(TextBlock t) { t.Margin = new Thickness(0, 12, 0, 7); }; TextBlock letter = Small(""); letter.TextWrapping = TextWrapping.Wrap; Button send = Act(Lang.T("Abrir no GitHub"), delegate { if (!example && stars_ > 0) { Open(Votes.Address(name_, id_, stars_, ratedFor, rateWords, version_)); Rate_(null); } }); Action look = delegate { send.IsEnabled = stars_ > 0; letter.Text = stars_ > 0 ? Votes.Letter(name_, id_, stars_, ratedFor, rateWords, version_) : Lang.T("Escolha uma nota para ver o texto."); };
            TextBlock how = new TextBlock(); how.Text = Lang.T("Como ela foi para você?"); how.FontWeight = FontWeights.SemiBold; how.Margin = new Thickness(0, 4, 0, 7); all.Children.Add(how); WrapPanel notes = new WrapPanel(); for (int i = 1; i <= 5; i++) { int n = i; Button b = Chip(i.ToString(), delegate { stars_ = n; Lit(notes, n - 1); look(); }); b.MinWidth = 40; AutomationProperties.SetName(b, Lang.T("Nota ") + i + Lang.T(" de 5")); notes.Children.Add(b); } if (stars_ > 0) Lit(notes, stars_ - 1); all.Children.Add(notes);
            TextBlock what = Small(Lang.T("Para que você usou? Só se quiser dizer.")); gap(what); all.Children.Add(what); WrapPanel uses = new WrapPanel(); foreach (string u in Votes.Uses) { string x = u; Button b = null; b = Chip(x, delegate { if (!ratedFor.Remove(x)) ratedFor.Add(x); On_(b, ratedFor.Contains(x)); look(); }); On_(b, ratedFor.Contains(x)); uses.Children.Add(b); } all.Children.Add(uses);
            TextBox box = new TextBox(); box.MaxLength = Votes.Longest; box.TextWrapping = TextWrapping.Wrap; box.AcceptsReturn = true; box.MinHeight = 58; box.Margin = new Thickness(0, 12, 0, 0); box.Text = rateWords; AutomationProperties.SetName(box, Lang.T("O que foi bom ou ruim, se quiser contar")); TextBlock why = Small(Lang.T("O que foi bom ou ruim, se quiser contar")); gap(why); all.Children.Add(why); box.Margin = new Thickness(0); box.TextChanged += delegate { rateWords = box.Text; look(); }; all.Children.Add(box);
            TextBlock sees = Small(Lang.T("É só isto que vai aparecer. O GitHub é público e pede uma conta sua; você ainda revisa e envia lá.")); sees.TextWrapping = TextWrapping.Wrap; gap(sees); all.Children.Add(sees); Border paper = new Border(); paper.CornerRadius = new CornerRadius(9); paper.Padding = new Thickness(13, 10, 13, 11); paper.SetResourceReference(Border.BackgroundProperty, "Track"); paper.Child = letter; all.Children.Add(paper); StackPanel end = Side(send, Act(Lang.T("Cancelar"), delegate { Rate_(null); })); end.HorizontalAlignment = HorizontalAlignment.Left; end.Margin = new Thickness(0, 12, 0, 0); all.Children.Add(end); look(); return all;
        }
        static void On_(Button b, bool on) { b.FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal; if (on) b.SetResourceReference(Control.BorderBrushProperty, "Text"); else b.ClearValue(Control.BorderBrushProperty); }
        static void Lit(WrapPanel p, int which) { for (int i = 0; i < p.Children.Count; i++) On_((Button)p.Children[i], i == which); }
    }
}
