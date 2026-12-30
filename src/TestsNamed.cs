using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace BoxBox
{
    /// Reads the program as it was compiled and follows every name of a style, of a color and of a piece of the window from where it is written to where it is
    /// asked for, also through a method, a field or a choice between two. A name that does not exist, or that is of another kind, brings the page down only
    /// when somebody opens it: here it is found without opening any. The texts to translate are followed the same way, also through the words given to Count: one
    /// without English shows up in Portuguese in the middle of an English page.
    sealed class NameCheck
    {
        /// What is known about a value: the texts it can be, where it came from, its type and, for a resource, the names it was looked up by.
        sealed class Val { public readonly List<string> Says = new List<string>(), From = new List<string>(); public Type Is; public FieldInfo Prop; public Val Looked; }
        /// What is asked from a name. Kind: 'r' a resource, 'n' a piece of the window, 't' a text that has English. Is: the type it has to have, null when any does.
        sealed class Need { public char Kind; public Type Is; }
        const BindingFlags Every = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        static readonly Dictionary<int, OpCode> codes = Codes();
        static Dictionary<int, OpCode> Codes() { Dictionary<int, OpCode> d = new Dictionary<int, OpCode>(); foreach (FieldInfo f in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)) if (f.FieldType == typeof(OpCode)) { OpCode o = (OpCode)f.GetValue(null); d[o.Value & 0xFFFF] = o; } return d; }

        readonly Window window; readonly ResourceDictionary look; readonly Module module; readonly Dictionary<string, List<Need>> needs = new Dictionary<string, List<Need>>(); readonly HashSet<string> empty = new HashSet<string>(), spared = new HashSet<string>(); // empty: may be null there; spared: a text that was compared with before
        bool changed; string here; public readonly SortedSet<string> Bad = new SortedSet<string>(StringComparer.Ordinal), Mute = new SortedSet<string>(StringComparer.Ordinal); public int Styles, Pieces, Methods, Texts; readonly Dictionary<string, string> words = Lang.Load(); public readonly List<string> Lost = new List<string>();
        public NameCheck(Window w, ResourceDictionary r) { window = w; look = r; module = typeof(NameCheck).Module; }

        public void Run(List<Type> types)
        {
            List<MethodBase> all = new List<MethodBase>(); foreach (Type t in types) { all.AddRange(t.GetMethods(Every)); all.AddRange(t.GetConstructors(Every)); }
            for (int round = 0; round < 12; round++) { changed = false; Bad.Clear(); Mute.Clear(); Lost.Clear(); Styles = Pieces = Methods = Texts = 0; foreach (MethodBase m in all) { here = m.DeclaringType.Name + "." + m.Name; try { Read(m); } catch (Exception e) { Lost.Add(here + ": " + e.GetType().Name + " " + e.Message); } } if (!changed) break; }
        }

        // ---- what is asked
        void Ask(Val v, char kind, Type type) { foreach (string s in v.Says) Try(s, kind, type); foreach (string f in v.From) Add(f, kind, type); }
        void Add(string slot, char kind, Type type) { if (kind == 't' && slot[0] != 'p') return; /* what a field holds may be what the person wrote */ List<Need> l; if (!needs.TryGetValue(slot, out l)) needs[slot] = l = new List<Need>(); if (l.Exists(delegate(Need n) { return n.Kind == kind && n.Is == type; })) return; l.Add(new Need { Kind = kind, Is = type }); changed = true; }
        /// A value goes into a parameter or a field, where something is asked from it.
        void Flow(Val v, string slot)
        {
            List<Need> l; if (!needs.TryGetValue(slot, out l)) return; foreach (Need n in l.ToArray()) { foreach (string s in v.Says) if (!(s == null ? empty.Contains(slot) : spared.Contains(slot + "\n" + s))) Try(s, n.Kind, n.Is); foreach (string f in v.From) if (f != slot) Add(f, n.Kind, n.Is); }
            if (empty.Contains(slot)) MayBeEmpty(v);
        }
        void MayBeEmpty(Val v) { foreach (string f in v.From) if (empty.Add(f)) changed = true; }
        void Spare(Val v, Val with) { foreach (string f in v.From) foreach (string s in with.Says) if (s == null ? empty.Add(f) : spared.Add(f + "\n" + s)) changed = true; }
        void Try(string name, char kind, Type type)
        {
            if (kind == 't') { if (name == null || !Regex.IsMatch(name, @"\p{L}")) return; Texts++; if (!words.ContainsKey(name)) Mute.Add(here + ": “" + name + "”"); return; }
            if (kind == 'r') Styles++; else Pieces++; if (name == null) { Bad.Add(here + ": pede sem nome nenhum"); return; } object o = kind == 'r' ? look[name] : window.FindName(name);
            if (o == null) Bad.Add(here + ": “" + name + "” não existe"); else if (type != null && !type.IsInstanceOfType(o)) Bad.Add(here + ": “" + name + "” é " + o.GetType().Name + ", e pedem " + type.Name);
        }

        // ---- reading
        static Val Pop(List<Val> st) { if (st.Count == 0) return new Val(); Val v = st[st.Count - 1]; st.RemoveAt(st.Count - 1); return v; }
        static Val Both(Val a, Val b)
        {
            if (a == b) return a; Val v = new Val(); foreach (Val x in new Val[] { a, b }) { foreach (string s in x.Says) if (!v.Says.Contains(s)) v.Says.Add(s); foreach (string f in x.From) if (!v.From.Contains(f)) v.From.Add(f); }
            v.Is = a.Is == b.Is ? a.Is : null; v.Prop = a.Prop == b.Prop ? a.Prop : null; v.Looked = a.Looked == null ? b.Looked : b.Looked == null ? a.Looked : Both(a.Looked, b.Looked); return v;
        }
        static void Send(Dictionary<int, List<Val>> to, int at, List<Val> st)
        {
            List<Val> had; if (!to.TryGetValue(at, out had) || had.Count != st.Count) { to[at] = new List<Val>(st); return; } for (int i = 0; i < had.Count; i++) had[i] = Both(had[i], st[i]);
        }
        void Read(MethodBase m)
        {
            MethodBody body = m.GetMethodBody(); if (body == null) return; Methods++; byte[] c = body.GetILAsByteArray(); string me = "p" + m.MetadataToken + ":"; ParameterInfo[] mine = m.GetParameters(); int first = m.IsStatic ? 0 : 1;
            Type[] ofType = m.DeclaringType.IsGenericType ? m.DeclaringType.GetGenericArguments() : null, ofMethod = m.IsGenericMethod ? m.GetGenericArguments() : null; Dictionary<int, List<Val>> to = new Dictionary<int, List<Val>>();
            foreach (ExceptionHandlingClause h in body.ExceptionHandlingClauses) { List<Val> s = new List<Val>(); if (h.Flags == ExceptionHandlingClauseOptions.Clause || h.Flags == ExceptionHandlingClauseOptions.Filter) s.Add(new Val()); to[h.HandlerOffset] = s; if (h.Flags == ExceptionHandlingClauseOptions.Filter) to[h.FilterOffset] = new List<Val> { new Val() }; }
            List<Val> st = new List<Val>(); bool live = true; int i = 0; while (i < c.Length)
            {
                List<Val> come; if (to.TryGetValue(i, out come)) { if (live && st.Count == come.Count) for (int k = 0; k < st.Count; k++) st[k] = Both(st[k], come[k]); else st = new List<Val>(come); } else if (!live) st = new List<Val>(); live = true;
                int code = c[i] == 0xFE ? 0xFE00 | c[i + 1] : c[i]; OpCode o = codes[code]; string n = o.Name; int at = i + o.Size, size = 4, num = 0; switch (o.OperandType)
                {
                    case OperandType.InlineNone: size = 0; break; case OperandType.ShortInlineBrTarget: size = 1; num = (sbyte)c[at]; break; case OperandType.ShortInlineI: case OperandType.ShortInlineVar: size = 1; num = c[at]; break; case OperandType.InlineVar: size = 2; num = BitConverter.ToUInt16(c, at); break;
                    case OperandType.InlineI8: case OperandType.InlineR: size = 8; break; case OperandType.InlineSwitch: size = 4 + 4 * BitConverter.ToInt32(c, at); break; default: num = BitConverter.ToInt32(c, at); break;
                }
                int next = at + size; i = next; if (o.OperandType == OperandType.InlineNone && n.Length > 2 && n[n.Length - 2] == '.' && char.IsDigit(n[n.Length - 1])) num = n[n.Length - 1] - '0'; // ldarg.0, ldloc.3
                if (n == "ldstr") { Val v = new Val { Is = typeof(string) }; v.Says.Add(module.ResolveString(num)); st.Add(v); }
                else if (n == "ldnull") { Val v = new Val(); v.Says.Add(null); st.Add(v); }
                else if (n.StartsWith("ldarg") && !n.StartsWith("ldarga")) { Val v = new Val(); int k = num - first; v.Is = k < 0 ? m.DeclaringType : mine[k].ParameterType; if (v.Is == typeof(string)) v.From.Add(me + k); st.Add(v); }
                else if (n.StartsWith("ldloc") && !n.StartsWith("ldloca")) st.Add(new Val { Is = body.LocalVariables[num].LocalType });
                else if (n == "dup") { Val v = Pop(st); st.Add(v); st.Add(v); }
                else if (n == "ldfld" || n == "ldsfld")
                {
                    FieldInfo f = module.ResolveField(num, ofType, ofMethod); if (n == "ldfld") Pop(st); Val v = new Val { Is = f.FieldType }; if (f.IsStatic && f.FieldType == typeof(DependencyProperty)) v.Prop = f; if (f.FieldType == typeof(string) && f.Module == module) v.From.Add("f" + f.MetadataToken); st.Add(v);
                }
                else if (n == "stfld" || n == "stsfld") { FieldInfo f = module.ResolveField(num, ofType, ofMethod); Val v = Pop(st); if (n == "stfld") Pop(st); if (f.FieldType == typeof(string) && f.Module == module) Flow(v, "f" + f.MetadataToken); }
                else if (n == "castclass" || n == "isinst") { Type t = module.ResolveType(num, ofType, ofMethod); Val v = Pop(st); if (v.Looked != null && !t.IsGenericParameter) Ask(v.Looked, 'r', t); st.Add(new Val { Is = t, Looked = v.Looked }); }
                else if (o.FlowControl == FlowControl.Call && o.OperandType == OperandType.InlineMethod) Call(module.ResolveMethod(num, ofType, ofMethod), n == "newobj", st);
                else if (n == "ret" || n == "throw" || n == "rethrow" || n == "endfinally" || n == "endfilter") live = false;
                else if (o.FlowControl == FlowControl.Branch) { Send(to, next + num, n.StartsWith("leave") ? new List<Val>() : st); live = false; }
                else if (n == "switch") { Pop(st); for (int k = 4; k < size; k += 4) Send(to, next + BitConverter.ToInt32(c, at + k), st); }
                else if (n.StartsWith("brtrue") || n.StartsWith("brfalse")) { MayBeEmpty(Pop(st)); Send(to, next + num, st); }
                else
                {
                    int take = Count(o.StackBehaviourPop), give = Count(o.StackBehaviourPush); if (o.FlowControl == FlowControl.Cond_Branch || n == "ceq" || n == "cgt.un") { Val b = Pop(st), a = Pop(st); if (a.Says.Contains(null)) MayBeEmpty(b); if (b.Says.Contains(null)) MayBeEmpty(a); take = 0; }
                    for (int k = 0; k < take; k++) Pop(st); for (int k = 0; k < give; k++) st.Add(new Val()); if (o.FlowControl == FlowControl.Cond_Branch) Send(to, next + num, st);
                }
            }
        }
        static int Count(StackBehaviour b) { string s = b.ToString(); return s == "Pop0" || s == "Push0" || s.StartsWith("Var") ? 0 : s.Split('_').Length; }
        void Call(MethodBase t, bool made, List<Val> st)
        {
            ParameterInfo[] q = t.GetParameters(); Val[] a = new Val[q.Length]; for (int k = q.Length - 1; k >= 0; k--) a[k] = Pop(st); Val self = made || t.IsStatic ? new Val() : Pop(st); Type d = t.DeclaringType, back = made ? d : t is MethodInfo ? ((MethodInfo)t).ReturnType : typeof(void); /* the start of the class above is called like any other */ string n = t.Name; Val r = new Val { Is = back }; bool one = q.Length == 1 && q[0].ParameterType == typeof(string), piece = typeof(FrameworkElement).IsAssignableFrom(d) || typeof(FrameworkContentElement).IsAssignableFrom(d);
            if (d == typeof(ResourceDictionary) && n == "get_Item" || piece && q.Length == 1 && (n == "FindResource" || n == "TryFindResource")) { r.Looked = a[0]; Ask(a[0], 'r', null); }
            else if (piece && n == "SetResourceReference") { DependencyProperty p = a[0].Prop == null ? null : a[0].Prop.GetValue(null) as DependencyProperty; Ask(a[1], 'r', p == null ? null : p.PropertyType); }
            else if (d == typeof(Ui) && n == "Get" && one && t.IsGenericMethod) { Type g = t.GetGenericArguments()[0]; Ask(a[0], 'n', g.IsGenericParameter ? null : g); }
            else if (d == typeof(Lang) && n == "T") Ask(a[0], 't', null);
            else if (piece && n == "set_Style" && q.Length == 1 && a[0].Looked != null && self.Is != null) { foreach (string s in a[0].Looked.Says) { Style y = s == null ? null : look[s] as Style; if (y != null && y.TargetType != null && !y.TargetType.IsAssignableFrom(self.Is) && !self.Is.IsAssignableFrom(y.TargetType)) Bad.Add(here + ": o estilo “" + s + "” é de " + y.TargetType.Name + ", e vai em " + self.Is.Name); } }
            else if (d == typeof(string) && (n == "op_Equality" || n == "op_Inequality" || n == "Equals")) { Val x = t.IsStatic ? a[0] : self, y = t.IsStatic && a.Length > 1 ? a[1] : a[0]; Spare(x, y); Spare(y, x); }
            else if (d == typeof(string) && n == "IsNullOrEmpty") { MayBeEmpty(a[0]); Val none = new Val(); none.Says.Add(""); Spare(a[0], none); }
            else if (t.Module == module) for (int k = 0; k < q.Length; k++) if (q[k].ParameterType == typeof(string)) Flow(a[k], "p" + t.MetadataToken + ":" + k);
            if (back != typeof(void)) st.Add(r);
        }
    }

    /// Every way of asking wrong, to prove that the reader sees each one, and the right ways, which it has to leave alone. None of this runs.
    static class Crooked
    {
        internal static void Color(ResourceDictionary r, Border b) { b.Style = (Style)r["Card"]; } // it was a style, until the colors took its name
        internal static void Gone(TextBlock t, bool hot) { Ink(t, hot ? "Hot" : "Vermelho"); }
        internal static void Nothing(TextBlock t) { Ink(t, null); }
        internal static void Kind(TextBlock t) { t.SetResourceReference(TextBlock.ForegroundProperty, "Glyph"); }
        internal static void Other(ResourceDictionary r, Button b) { b.Style = (Style)r["Glyph"]; }
        static void Ink(TextBlock t, string color) { t.SetResourceReference(TextBlock.ForegroundProperty, color); }
        internal static string Words(int n) { return Many(n, "jiló sem inglês", "jilós sem inglês"); }
        static string Many(int n, string one, string many) { return n + " " + Lang.T(n == 1 ? one : many); }
    }
    static class Upright
    {
        internal static void Fine(ResourceDictionary r, Button b, TextBlock t, string kind) { b.Style = (Style)r["Primary"]; Ink(t, null); Ink(t, "Text"); Ink(t, kind == "bad" ? "Bad" : "Good"); }
        static void Ink(TextBlock t, string color) { if (color != null) t.SetResourceReference(TextBlock.ForegroundProperty, color); }
        internal static string Words(int n, string name) { return Many(n, "jogo", "jogos") + Many(n, Lang.T("jogo"), name) + Many(n, null, ": "); }
        static string Many(int n, string one, string many) { return n + " " + Lang.T(n == 1 ? one : many); }
    }

    static partial class Tests
    {
        static void Named_()
        {
            Exception wrong = null; Thread ui = new Thread(delegate() { try { Names_(); } catch (Exception e) { wrong = e; } finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); } }); ui.SetApartmentState(ApartmentState.STA); ui.IsBackground = true; ui.Start(); bool ended = ui.Join(120000); Check("nomes da janela: os testes chegam ao fim" + (wrong == null ? "" : ": " + wrong), ended && wrong == null);
        }
        static bool Within_(Type t, Type of) { for (; t != null; t = t.DeclaringType) if (t == of) return true; return false; }
        static void Names_()
        {
            string page_; using (StreamReader r = new StreamReader(typeof(Ui).Assembly.GetManifestResourceStream("Main.xaml"))) page_ = r.ReadToEnd(); string apart = ""; for (int i = 0; i < 4; i++) { Match m = Regex.Match(page_, "PowerMode.*?Tag=\"" + i + "\"[^>]*?c:Tile.Note=\"([^\"]*)\"", RegexOptions.Singleline); if (!m.Success || Lang.T(m.Groups[1].Value) != Active.Notes[i]) apart += i + " "; } Check("o menu, o ícone e a página dizem a mesma coisa de cada modo de energia " + apart, apart == "");
            bool fits = true; double before = 2; for (int h = 560; h >= 54; h -= 7) { double broad = 750 + (h - 54) * .9; double[] m = Ui.Melt__(broad, h, 1180, 486); fits &= 1180 * m[0] <= broad - 23 && (h < 62 || 61 + m[2] * m[0] <= h) && m[1] <= m[2] && m[3] <= before && (h < 200 || m[3] > .4) && (h > 63 || m[3] == 0); before = m[3]; } Check("menu fechando: o que está dentro cabe na largura, derrete antes da borda e só some quando não há mais lugar", fits && Ui.Melt__(1204, 549, 1180, 486)[3] == 1);
            HashSet<string> has = new HashSet<string>(); foreach (System.Reflection.MethodInfo m in typeof(Ui).GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)) has.Add(m.Name); string lost = ""; foreach (string n in Ui.Moves__) if (!has.Contains(n)) lost += n + " "; Check("menu preparado antes: tudo o que ele manda traduzir existe " + lost, lost == "");
            Check("menu preparado antes: só com a janela à vista, sem jogo, sem nada se mexendo e sem a mão no mouse", Ui.Wait__(false, false, false, false, 9) == -1 && Ui.Wait__(false, true, false, false, 9) == -1 && Ui.Wait__(true, true, false, false, 9) == 3000 && Ui.Wait__(true, false, true, false, 9) > 0 && Ui.Wait__(true, false, false, true, 9) > 0 && Ui.Wait__(true, false, false, false, .1) > 0 && Ui.Wait__(true, false, false, false, 9) == 0);
            Window w = Ui.Unshown_(); Ui.Wear(w.Resources, Palette.All[0].Dark, true); NameCheck proof = new NameCheck(w, w.Resources); proof.Run(new List<Type> { typeof(Crooked) }); Check("nomes da janela: cada jeito de pedir errado é visto: " + string.Join(" / ", new List<string>(proof.Bad).ToArray()), proof.Bad.Count == 5); Check("textos sem inglês: a palavra que passa por outra parte antes de ser traduzida é vista: " + string.Join(" / ", new List<string>(proof.Mute).ToArray()), proof.Mute.Count == 2);
            proof = new NameCheck(w, w.Resources); proof.Run(new List<Type> { typeof(Upright) }); Check("nomes da janela: e o jeito certo passa: " + string.Join(" / ", new List<string>(proof.Bad).ToArray()), proof.Bad.Count == 0 && proof.Styles == 5); Check("textos sem inglês: e a que tem passa: " + string.Join(" / ", new List<string>(proof.Mute).ToArray()), proof.Mute.Count == 0 && proof.Texts == 3);
            List<Type> all = new List<Type>(); foreach (Type t in typeof(Ui).Assembly.GetTypes()) if (!Within_(t, typeof(Tests)) && !Within_(t, typeof(Crooked))) all.Add(t); NameCheck real = new NameCheck(w, w.Resources); real.Run(all);
            Check("nomes da janela: todo estilo, cor e peça que o código pede existe e é do tipo certo (" + real.Styles + " e " + real.Pieces + ")" + (real.Bad.Count == 0 ? "" : ": " + string.Join(" / ", new List<string>(real.Bad).ToArray())), real.Bad.Count == 0 && real.Styles > 300 && real.Pieces > 300);
            Check("textos sem inglês: nenhum dos " + real.Texts + " que o programa traduz, nem as palavras contadas, como 1 jogo e 2 jogos" + (real.Mute.Count == 0 ? "" : ": " + string.Join(" / ", new List<string>(real.Mute).ToArray())), real.Mute.Count == 0 && real.Texts > 3000);
            Check("nomes da janela: o código inteiro foi lido (" + real.Methods + " partes)" + (real.Lost.Count == 0 ? "" : ", menos " + real.Lost.Count + ", como " + real.Lost[0]), real.Methods > 3000 && real.Lost.Count * 100 < real.Methods);
            string gone = ""; using (StreamReader r = new StreamReader(typeof(Ui).Assembly.GetManifestResourceStream("Main.xaml"))) foreach (Match m in Regex.Matches(r.ReadToEnd(), @"\{DynamicResource (\w+)\}")) if (w.Resources[m.Groups[1].Value] == null) gone += " " + m.Groups[1].Value; Check("nomes da janela: o desenho dela também só pede o que existe" + gone, gone == "");
        }
    }
}
