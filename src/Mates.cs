using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace BoxBox
{
    /// An assistant with a name and a job of its own, made by the user: "Marina, revisa este texto". Each has its own conversation.
    public sealed class Mate
    {
        public string Name { get; set; } public string Does { get; set; } public const int Most = 8;
        internal static string Key(string name) { return Regex.Replace(Talk.Plain(name ?? ""), "[^a-z0-9]+", " ").Trim(); }
        internal string Topic { get { return "com-" + Key(Name).Replace(' ', '-'); } }
        public static void Repair(List<Mate> l) { l.RemoveAll(delegate(Mate m) { return m == null || Key(m.Name).Length < 2 || string.IsNullOrEmpty(m.Does); }); List<string> seen = new List<string>(); l.RemoveAll(delegate(Mate m) { string k = Key(m.Name); if (seen.Contains(k)) return true; seen.Add(k); return false; }); foreach (Mate m in l) { m.Name = Spot.Short(m.Name.Trim(), 24); m.Does = Spot.Short(m.Does.Trim(), 600); } if (l.Count > Most) l.RemoveRange(Most, l.Count - Most); }
        /// Who the sentence is for, or null: "Marina, …", "@marina …", "pede pra Marina …". A name in the middle of a sentence calls nobody.
        public static Mate Find(string text, Habits h)
        {
            if (h.Mates.Count == 0) return null; string p = Talk.Plain(text ?? "").Trim(); foreach (Mate m in h.Mates) { string n = Regex.Escape(Key(m.Name)).Replace(@"\ ", @"\W+"); if (Regex.IsMatch(p, @"^(?:(?:oi|ei|ola|hey|hi)[ ,]+)?(?:@" + n + @"\b|" + n + @"\s*[,:]\s*\S|(?:pede|peca|pergunta|pergunte|fala|fale|chama|chame|ask|tell) (?:pr[ao]|para|para [ao]|com|com [ao]|[ao]|ao)?\s*" + n + @"\b)")) return m; } return null;
        }
        internal string Tell { get { return "\nNesta conversa você é " + Name + ", um assistente que a pessoa criou, e fala como " + Name + ". Seu papel, nas palavras dela: “" + Does.Replace('“', '"').Replace('”', '"') + "”. O papel muda o assunto e o jeito, nunca os fatos nem as regras daqui."; } }
    }

    /// Everything the user has here in one file, to keep apart or to take to another computer. Keys and passwords are not in it:
    /// they are tied to this account of Windows and would be of no use outside.
    public static class Copies
    {
        static readonly string[] Files = { "boxbox.json", "conversa.json", "conversas-antigas.txt", "rotinas.json", "partidas.json", "jogos.json", "falhas.json", "mudancas.json", "registros.json", "provas.json", "uso.json", "aprendido.json", "avisos.json", "consumo.json", "ia.json", "email.json", "jogadas.json" }; const string Sign = "boxbox-dados.txt"; const long Room = 600L << 20;
        /// null when it went well, or what went wrong.
        public static string Save(string folder, string to)
        {
            try { string part = to + ".parte"; using (FileStream f = File.Create(part)) using (ZipArchive z = new ZipArchive(f, ZipArchiveMode.Create)) { using (StreamWriter w = new StreamWriter(z.CreateEntry(Sign).Open(), Encoding.UTF8)) w.Write("1\n" + Store.Stamp(DateTime.Now)); foreach (string n in Files) Put(z, Path.Combine(folder, n), n); foreach (string d in new string[] { "historico", "testes" }) if (Directory.Exists(Path.Combine(folder, d))) foreach (string x in Directory.GetFiles(Path.Combine(folder, d))) Put(z, x, d + "/" + Path.GetFileName(x)); } if (File.Exists(to)) File.Replace(part, to, null); else File.Move(part, to); return null; } catch (IOException e) { return Lang.T("Não consegui gravar: ") + e.Message; } catch (UnauthorizedAccessException) { return Lang.T("O Windows não deixou gravar nessa pasta."); }
        }
        static void Put(ZipArchive z, string file, string name) { if (!File.Exists(file)) return; using (FileStream r = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (Stream w = z.CreateEntry(name).Open()) r.CopyTo(w); }
        static bool Known(string name) { return Array.IndexOf(Files, name) >= 0 || Regex.IsMatch(name, @"^(?:historico|testes)/[\w][\w .()-]{0,120}$") && !name.Contains(".."); }
        /// Looks at the whole file before touching anything. null when it is good.
        public static string Check(string from)
        {
            try { using (ZipArchive z = ZipFile.OpenRead(from)) { if (z.GetEntry(Sign) == null) return Lang.T("Esse arquivo não é uma cópia do Box Box."); long all = 0; foreach (ZipArchiveEntry e in z.Entries) { all += e.Length; if (e.FullName != Sign && !Known(e.FullName) || all > Room) return Lang.T("Esse arquivo tem algo que não deveria estar numa cópia. Não importei nada."); if (e.FullName.EndsWith(".json") && e.FullName.IndexOf('/') < 0) try { Ai.Js().DeserializeObject(Text(e)); } catch (ArgumentException) { return Lang.T("A cópia está com defeito em ") + e.FullName + "."; } catch (InvalidOperationException) { return Lang.T("A cópia está com defeito em ") + e.FullName + "."; } } } return null; } catch (IOException) { return Lang.T("Não consegui abrir esse arquivo."); } catch (InvalidDataException) { return Lang.T("Esse arquivo não é uma cópia do Box Box."); } catch (UnauthorizedAccessException) { return Lang.T("O Windows não deixou abrir esse arquivo."); }
        }
        static string Text(ZipArchiveEntry e) { using (StreamReader r = new StreamReader(e.Open(), Encoding.UTF8)) return r.ReadToEnd(); }
        /// Puts the copy in place of what is here, with the program closed. What was here is kept in "copias" first.
        public static string Load(string folder, string from)
        {
            string bad = Check(from); if (bad != null) return bad; string kept = Path.Combine(folder, "copias"); try { Directory.CreateDirectory(kept); bad = Save(folder, Path.Combine(kept, "antes-de-importar.zip")); if (bad != null) return bad; using (ZipArchive z = ZipFile.OpenRead(from)) foreach (ZipArchiveEntry e in z.Entries) { if (e.FullName == Sign) continue; string to = Path.GetFullPath(Path.Combine(folder, e.FullName.Replace('/', '\\'))); if (!to.StartsWith(Path.GetFullPath(folder).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) return Lang.T("Esse arquivo tem algo que não deveria estar numa cópia. Não importei nada."); /* Check has refused it already: this one is for the day that list changes */ Directory.CreateDirectory(Path.GetDirectoryName(to)); if (e.FullName == "boxbox.json") { if (!Store.Write(to, Calm(Text(e)))) throw new IOException(e.FullName); continue; } if (e.FullName == "conversa.json") { if (!Store.Write(to, Shy(Text(e)))) throw new IOException(e.FullName); continue; } string part = to + ".novo"; using (Stream r = e.Open()) using (FileStream w = File.Create(part)) { r.CopyTo(w); w.Flush(true); } if (File.Exists(to)) File.Replace(part, to, null); else File.Move(part, to); } return null; } catch (IOException e) { return Lang.T("Não consegui gravar: ") + e.Message; } catch (UnauthorizedAccessException) { return Lang.T("O Windows não deixou gravar nessa pasta."); }
        }
        /// A tune belongs to the chip it was found on, so it never travels: each computer starts from the original.
        internal static string Calm(string json) { Config c = new JavaScriptSerializer().Deserialize<Config>(json); c.GpuTune = false; c.GpuWarm = 0; c.GpuOffset = c.GpuMemory = c.GpuWatts = 0; c.GpuCurve = c.GpuCurveOk = c.GpuFans = ""; c.CardSet = null; c.CardAccepted = false; if (c.Profiles != null) foreach (GameProfile g in c.Profiles.Values) if (g != null) g.Card = null; if (c.Presets != null) foreach (Preset p in c.Presets) { p.GpuTune = false; p.GpuWarm = 0; p.GpuOffset = p.GpuMemory = p.GpuWatts = 0; { p.Curve = p.Fans = ""; p.Card = null; } } return new JavaScriptSerializer().Serialize(c); }
        /// What lets the assistant run commands or buy is a decision for each computer.
        internal static string Shy(string json) { JavaScriptSerializer j = Ai.Js(); Dictionary<string, object> d = j.DeserializeObject(json) as Dictionary<string, object>, h = Ai.Get(d, "Setup") as Dictionary<string, object>; if (h != null) { h["Shell"] = false; h["Buy"] = false; } return j.Serialize(d); }

        // ---- the tasks that were taught, to give to somebody else
        public static string Give(List<Routine> l, string to) { List<Routine> own = l.FindAll(delegate(Routine r) { return r.Taught; }); if (own.Count == 0) return Lang.T("Você ainda não ensinou nenhuma tarefa."); return Routine.Save(to, own.ConvertAll<Routine>(delegate(Routine r) { Routine x = new Routine(); x.Request = r.Request; x.Steps = r.Steps; x.Taught = true; return x; })) ? null : Lang.T("O Windows não deixou gravar nessa pasta."); }
        /// The ones in the file that make sense here, or none. Each keeps only the steps this program knows how to read.
        public static List<Routine> Read(string from) { try { if (new FileInfo(from).Length > 2000000) return new List<Routine>(); } catch (IOException) { return new List<Routine>(); } List<Routine> l = Routine.Load(from); l.RemoveAll(delegate(Routine r) { return r.Request.Length > 200 || r.Steps.Count > 60 || r.Steps.Exists(delegate(string s) { return s == null || Step.Parse(s) == null; }); }); if (l.Count > 40) l.RemoveRange(40, l.Count - 40); foreach (Routine r in l) { r.Taught = true; r.Used = r.Fails = 0; r.Time = Store.Stamp(DateTime.Now); } return l; }
        public static int Take(string file, List<Routine> fresh) { List<Routine> l = Routine.Load(file); int n = 0; foreach (Routine r in fresh) if (Routine.Find(l, r.Request) == null) { l.Add(r); n++; } return n == 0 || Routine.Save(file, l) ? n : -1; }
    }

    sealed partial class Ui
    {
        string mateNote, dataNote, comes; bool dataShare; // dataShare: what is said is about the taught tasks, and not about the copy
        List<Routine> skills;
        void MatesBox()
        {
            StackPanel list = new StackPanel(); assistShow.Add(delegate { Glide.Clear(list); foreach (Mate x in S_.Mates.ToArray()) { Mate m = x; list.Children.Add(Item(m.Name, "", m.Does, null, Side(Tiny("\uE74D", Lang.T("Remover ") + m.Name, true, delegate { Set(delegate(Habits h) { h.Mates.RemoveAll(delegate(Mate y) { return y.Name == m.Name; }); }); ShowAssist(); })))); list.Children.Add(Rule()); } });
            TextBox name = new TextBox(), does = new TextBox(); name.Width = 130; name.MaxLength = 24; does.Width = 330; does.MaxLength = 600; AutomationProperties.SetName(name, Lang.T("Nome do assistente")); AutomationProperties.SetName(does, Lang.T("O que ele faz")); Action make = delegate { string n = name.Text.Trim(), w = does.Text.Trim(); if (Mate.Key(n).Length < 2 || w.Length < 5) { mateNote = Lang.T("Dê um nome e diga o que ele faz."); ShowAssist(); return; } if (S_.Mates.Count >= Mate.Most || S_.Mates.Exists(delegate(Mate y) { return Mate.Key(y.Name) == Mate.Key(n); }) || Mate.Key(n) == "box box") { mateNote = S_.Mates.Count >= Mate.Most ? Lang.T("Já são 8. Remova um para criar outro.") : Lang.T("Já existe um com esse nome."); ShowAssist(); return; } mateNote = null; name.Text = does.Text = ""; Set(delegate(Habits h) { h.Mates.Add(new Mate { Name = n, Does = w }); }); ShowAssist(); };
            does.KeyDown += delegate(object o, System.Windows.Input.KeyEventArgs e) { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; make(); } }; Box(Lang.T("Seus assistentes"), list, Live_(Lang.T("Criar um assistente"), delegate { return mateNote ?? (HasKey ? Lang.T("Chame pelo nome na conversa: “Marina, revisa este texto”. Cada um tem a sua conversa.") : Lang.T("Precisa de uma IA escolhida no começo desta página.")); }, Side(Hinted(name, "Marina"), Hinted(does, Lang.T("Revisa meus textos e sugere títulos")), Act(Lang.T("Criar"), make))));
        }
        void DataBox()
        {
            TextBlock said = Word(delegate { return dataShare ? null : dataNote; }, null), told_ = Word(delegate { return dataShare ? dataNote : null; }, null); Button save = Act(Lang.T("Exportar"), delegate { if (example) return; dataShare = false; Microsoft.Win32.SaveFileDialog o = new Microsoft.Win32.SaveFileDialog(); o.Title = Lang.T("Guardar uma cópia"); o.FileName = "Box Box " + DateTime.Now.ToString("yyyy-MM-dd") + ".zip"; o.Filter = "Zip|*.zip"; if (o.ShowDialog(Window) != true) return; dataNote = Copies.Save(Folder, o.FileName) ?? Lang.T("Cópia guardada. Ela tem as suas conversas: guarde em um lugar seu."); ShowParts(); }), load = Act(Lang.T("Importar"), delegate { if (example) return; dataShare = false; Microsoft.Win32.OpenFileDialog o = new Microsoft.Win32.OpenFileDialog(); o.Title = Lang.T("Escolher a cópia"); o.Filter = "Zip|*.zip"; if (o.ShowDialog(Window) != true) return; dataNote = Copies.Check(o.FileName); comes = dataNote == null ? o.FileName : null; ShowParts(); });
            Button yes = Act(Lang.T("Trocar e reabrir"), delegate { if (example || comes == null) return; dataShare = false; try { using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, "--restore \"" + comes + "\"") { UseShellExecute = false })) { } } catch (System.ComponentModel.Win32Exception) { dataNote = Lang.T("O Windows não deixou reabrir o Box Box."); } comes = null; ShowParts(); }), no = Act(Lang.T("Cancelar"), delegate { comes = null; ShowParts(); }); StackPanel normal = Side(save, load), sure = Side(no, yes); areaShow.Add(delegate { normal.Visibility = If(comes == null); sure.Visibility = If(comes != null); }); Grid both = new Grid(); both.Children.Add(normal); both.Children.Add(sure);
            Button give = Act(Lang.T("Exportar"), delegate { if (example) return; dataShare = true; Microsoft.Win32.SaveFileDialog o = new Microsoft.Win32.SaveFileDialog(); o.Title = Lang.T("Guardar as tarefas ensinadas"); o.FileName = Lang.T("Tarefas do Box Box") + ".json"; o.Filter = "JSON|*.json"; if (o.ShowDialog(Window) != true) return; dataNote = Copies.Give(Routine.Load(Path.Combine(Folder, Routine.Name)), o.FileName) ?? Lang.T("Tarefas guardadas. Confira se nenhuma tem dado seu antes de mandar para alguém."); ShowParts(); }), take = Act(Lang.T("Importar"), delegate { if (example) return; dataShare = true; Microsoft.Win32.OpenFileDialog o = new Microsoft.Win32.OpenFileDialog(); o.Title = Lang.T("Escolher o arquivo de tarefas"); o.Filter = "JSON|*.json"; if (o.ShowDialog(Window) != true) return; skills = Copies.Read(o.FileName); if (skills.Count == 0) { skills = null; dataNote = Lang.T("Não achei tarefas do Box Box nesse arquivo."); } else dataNote = null; ShowParts(); });
            StackPanel show = new StackPanel(); areaShow.Add(delegate { Glide.Clear(show); if (skills == null) return; foreach (Routine r in skills) { show.Children.Add(Item(r.Request, "", string.Join(", ", r.Steps.ConvertAll<string>(delegate(string s) { return Step.Parse(s).Say(null); }).ToArray()), null, new StackPanel())); show.Children.Add(Rule()); } StackPanel end = Side(Act(Lang.T("Cancelar"), delegate { skills = null; ShowParts(); }), Act(Lang.T("Aceitar estas tarefas"), delegate { int n = Copies.Take(Path.Combine(Folder, Routine.Name), skills); skills = null; dataNote = n < 0 ? Lang.T("O Windows não deixou gravar nessa pasta.") : n == 0 ? Lang.T("Você já tinha todas.") : Lang.T("Tarefas novas: ") + n + "."; ShowParts(); })); end.HorizontalAlignment = HorizontalAlignment.Right; end.Margin = new Thickness(0, 10, 0, 12); show.Children.Add(end); });
            StackPanel last = new StackPanel(); last.Children.Add(Live_(Lang.T("Tarefas ensinadas"), delegate { return Lang.T("Passe para outra pessoa o que você ensinou, ou use o que alguém ensinou. Você vê os passos antes de aceitar."); }, Side(give, take))); last.Children.Add(show); last.Children.Add(told_); Box(Lang.T("Seus dados"), Live_(Lang.T("Cópia de tudo"), delegate { return comes == null ? Lang.T("Conversas, memórias, tarefas, partidas e ajustes em um arquivo. Chaves, senhas e o ajuste da placa de vídeo não vão junto.") : Lang.T("A cópia entra no lugar do que está aqui. O que você tem agora fica guardado na pasta copias."); }, both), said); Box(Lang.T("Tarefas ensinadas"), last);
        }
    }
}
