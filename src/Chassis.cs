using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace BoxBox
{
    /// What tells which kind of computer this is. One sign alone lies: a no-break looks like a battery, a board sold loose says any case, and a closed notebook has no screen of its own.
    public sealed class Traits
    {
        public int Case, Role, Form; /* the number of the case in the tables of the board; the role the maker wrote for the energy; the kind of handheld that Windows itself was told */ public bool Cell, Ups, Lid, Inner, Pad; public string Maker = "", Model = ""; // Cell: a battery of its own; Inner: a screen that is part of it; Pad: a touchpad of its own

        [DllImport("kernel32", SetLastError = true)] static extern uint GetSystemFirmwareTable(uint who, uint which, byte[] to, uint size);
        [DllImport("powrprof")] static extern int PowerDeterminePlatformRoleEx(int version);
        [DllImport("cfgmgr32", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_List_Size(out int size, string of, int flags); [DllImport("cfgmgr32", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_ID_List(string of, char[] to, int size, int flags);
        /// Only the number of the case is taken out of the table. The texts beside it, where the serial numbers are, are walked over and never read.
        internal static int CaseOf(byte[] t)
        {
            if (t == null || t.Length < 12) return 0; int i = 8, end = Math.Min(t.Length, 8 + BitConverter.ToInt32(t, 4)); while (i + 4 <= end) { int kind = t[i], size = t[i + 1]; if (size < 4 || kind == 127) return 0; if (kind == 3 && size > 5 && i + 5 < end) return t[i + 5] & 127; i += size; while (i + 1 < end && (t[i] != 0 || t[i + 1] != 0)) i++; i += 2; } return 0;
        }
        /// The batteries that Windows sees: the one of the computer comes from the board, and a no-break comes by the cable of the USB.
        internal static void Cells(IEnumerable<string> ids, Traits s) { foreach (string x in ids) { string u = (x ?? "").ToUpperInvariant(); if (u == "") continue; if (u.Contains("PNP0C0A")) s.Cell = true; else if (u.StartsWith("HID\\") || u.StartsWith("USB\\")) s.Ups = true; } }
        static T Try<T>(Func<T> f, T none) { try { return f(); } catch (DllNotFoundException) { return none; } catch (EntryPointNotFoundException) { return none; } catch (System.Security.SecurityException) { return none; } catch (UnauthorizedAccessException) { return none; } catch (System.IO.IOException) { return none; } }
        internal static Traits Here()
        {
            Traits s = new Traits(); s.Maker = Machine.Maker; s.Model = Machine.Model; const uint tables = 0x52534D42;
            s.Case = Try(delegate { uint n = GetSystemFirmwareTable(tables, 0, null, 0); if (n == 0 || n > 1 << 20) return 0; byte[] t = new byte[n]; try { return GetSystemFirmwareTable(tables, 0, t, n) == n ? CaseOf(t) : 0; } finally { Array.Clear(t, 0, t.Length); } }, 0);
            s.Role = Try(delegate { return PowerDeterminePlatformRoleEx(2); }, 0);
            s.Form = Try(delegate { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\OEM")) return k != null && k.GetValue("DeviceForm") is int ? (int)k.GetValue("DeviceForm") : 0; }, 0);
            LullFacts f = new LullFacts(); byte[] can = new byte[96]; if (Try(delegate { return LullEye.Able(can); }, false)) LullEye.Fill(f, can); s.Lid = f.HasLid;
            Cells(Try(delegate { const string batteries = "{72631e54-78a4-11d0-bcf7-00aa00b7b32a}"; int n; if (CM_Get_Device_ID_List_Size(out n, batteries, 0x300) != 0 || n < 2) return new string[0]; char[] c = new char[n]; return CM_Get_Device_ID_List(batteries, c, n, 0x300) == 0 ? new string(c).Split('\0') : new string[0]; }, new string[0]), s);
            foreach (Pane x in Try(delegate { return Pane.All(); }, new List<Pane>())) s.Inner |= x.Inner; return s;
        }
    }

    /// Which kind of computer this is, and how the program calls it. Decided once, from several signs; the person can say another one in the settings, and their word is the one that counts.
    public sealed class Chassis
    {
        public static readonly string[] Kinds = { "notebook", "desktop", "mini", "aio", "handheld", "tablet", "vm", "unknown" };
        public string Kind = "unknown"; public bool Sure, Told; /* chosen by the person */ public Traits Of = new Traits(); public readonly List<string> Why = new List<string>();

        const string Virtual = @"virtual ?machine|virtualbox|vmware|\bqemu\b|\bkvm\b|\bxen\b|hvm domu|parallels|bochs|innotek|standard pc \(|google compute engine|amazon ec2|openstack|nutanix ahv", Handhelds = @"\bjupiter\b|\bgalileo\b|rog (?:xbox )?ally|\brc7[1-9][a-z]{1,2}\b|legion go|\b83(?:e1|l3|n0|n1|n6|q2|q3)\b|\bclaw\b|ayaneo|ayadevice|gpd.*(?:win|g161[789])|one-?xplayer|aokzoe|gaming zone";
        /// Each sign speaks for the kinds it fits and against the ones it does not. The one with the most is chosen when it is far enough from the second; close to it, the program says that it does not know.
        internal static Chassis Judge(Traits s)
        {
            Chassis c = new Chassis(); c.Of = s; string who = (s.Maker + " " + s.Model).ToLowerInvariant(); if (Regex.IsMatch(who, Virtual)) { c.Kind = "vm"; c.Sure = true; c.Why.Add(Lang.T("O modelo é de uma máquina virtual")); return c; }
            Dictionary<string, int> n = new Dictionary<string, int>(); foreach (string k in Kinds) n[k] = 0; Action<string, int> add = delegate(string all, int v) { foreach (string k in all.Split(' ')) n[k] += v; };
            int box = s.Case; if (box == 8 || box == 9 || box == 10 || box == 14 || box == 31) { add("notebook", 3); c.Why.Add(Lang.T("A placa-mãe diz notebook")); } else if (box == 13) { add("aio", 5); c.Why.Add(Lang.T("A placa-mãe diz tudo em um")); } else if (box == 35 || box == 36 || box == 34) { add("mini", 5); c.Why.Add(Lang.T("A placa-mãe diz mini PC")); } else if (box == 30 || box == 32) { add("tablet", 8); c.Why.Add(Lang.T("A placa-mãe diz tablet")); } else if (box == 11) add("handheld", 3); else if (box >= 3 && box <= 7 || box >= 15 && box <= 17 || box == 23 || box == 24) { add("desktop", 3); c.Why.Add(Lang.T("A placa-mãe diz gabinete de mesa")); }
            if (s.Role == 2) add("notebook handheld tablet", 2); else if (s.Role == 8) add("tablet handheld", 3); else if (s.Role == 1 || s.Role >= 3 && s.Role <= 7) add("desktop mini aio", 1);
            if (s.Cell) { add("notebook tablet handheld", 3); add("desktop mini aio", -4); c.Why.Add(Lang.T("Tem bateria própria")); } else { add("desktop mini aio", 1); add("notebook tablet handheld", -1); c.Why.Add(s.Ups ? Lang.T("Não tem bateria própria: a que aparece é de um no-break") : Lang.T("Não tem bateria")); }
            if (s.Lid) { add("notebook", 3); add("desktop mini aio", -2); c.Why.Add(Lang.T("Tem tampa")); } else add("notebook", -1);
            if (s.Inner) { add("notebook tablet handheld aio", 2); add("desktop mini", -2); c.Why.Add(Lang.T("A tela faz parte dele")); if (!s.Cell && !s.Lid) add("aio", 3); } else if (!s.Lid && !s.Cell) { add("notebook tablet handheld", -8); add("aio", -3); add("desktop", 3); add("mini", 1); }
            if (s.Pad) add("notebook", 1); if (s.Form == 46 || Regex.IsMatch(who, Handhelds)) { add("handheld", 14); c.Why.Add(Lang.T("O modelo é de um portátil de jogo")); }
            string best = "unknown"; int top = 2, next = -99; foreach (string k in Kinds) { if (k == "unknown") continue; if (n[k] > top) { next = best == "unknown" ? next : top; top = n[k]; best = k; } else next = Math.Max(next, n[k]); }
            int lead = top - next; if (best == "unknown" || lead < 2) return c; c.Kind = best; c.Sure = lead >= 4; return c;
        }

        static Chassis here; static string chosen = ""; static readonly object gate = new object();
        public static Chassis Now { get { lock (gate) { if (here == null) { try { here = Judge(Traits.Here()); } catch (Exception) { here = new Chassis(); } } if (chosen == "" || chosen == here.Kind && here.Told) return here; Chassis c = new Chassis(); c.Of = here.Of; c.Why.AddRange(here.Why); c.Kind = chosen; c.Sure = c.Told = true; return c; } } }
        /// What the computer itself says, whatever the person chose.
        public static Chassis Read { get { lock (gate) { string was = chosen; chosen = ""; try { return Now; } finally { chosen = was; } } } }
        /// The kind the person said, or "" to go back to what the signs say.
        public static void Choose(string kind) { lock (gate) chosen = kind != null && kind != "unknown" && Array.IndexOf(Kinds, kind) >= 0 ? kind : ""; }
        /// Only for the pictures and the tests: a computer that is not this one.
        internal static void Pretend(Chassis c) { lock (gate) { here = c; chosen = ""; } }

        /// The computers of the pictures: a notebook, and a desktop put together piece by piece.
        internal static Chassis Sample(bool tower) { return Judge(tower ? new Traits { Case = 3, Role = 1, Maker = "ASUS", Model = "System Product Name" } : new Traits { Case = 10, Role = 2, Cell = true, Lid = true, Inner = true, Pad = true, Maker = "Lua Torta", Model = "Modelo 15" }); }

        // ---- what changes with the kind
        /// It goes with the person: a screen, a battery and a keyboard of its own. When nobody knows, whoever has a battery is treated as one that has.
        public bool Portable { get { return Kind == "notebook" || Kind == "tablet" || Kind == "handheld" || Kind == "unknown" && Of.Cell; } }
        public bool Folds { get { return Kind == "notebook" || Kind == "tablet"; } }
        /// The only battery there is belongs to a no-break.
        public bool Backup { get { return Of.Ups && !Of.Cell; } }
        public bool HasCell { get { return Of.Cell; } }
        /// Opened by whoever has a screwdriver: every part can be changed, and the fans are of the board.
        public bool Tower { get { return Kind == "desktop"; } }
        public static string Name(string kind) { switch (kind) { case "notebook": return Lang.T("Notebook"); case "desktop": return Lang.T("Computador de mesa"); case "mini": return Lang.T("Mini PC"); case "aio": return Lang.T("Tudo em um"); case "handheld": return Lang.T("Portátil de jogo"); case "tablet": return Lang.T("Tablet com teclado"); case "vm": return Lang.T("Máquina virtual"); default: return Lang.T("Não sei"); } }
        /// How a short text calls it. Where nobody is sure, the word that fits all of them.
        public string Word { get { return Kind == "notebook" ? Lang.T("Notebook") : Kind == "mini" ? Lang.T("Mini PC") : Kind == "handheld" ? Lang.T("Portátil") : Kind == "tablet" ? "Tablet" : Lang.T("Computador"); } }
        /// Who drives the fans when nobody asks for anything.
        public string FanDecides { get { return Kind == "notebook" ? Lang.T("O notebook decide") : Portable || Kind == "vm" || Kind == "unknown" ? Lang.T("O computador decide") : Lang.T("A placa-mãe decide"); } }
        public string Because { get { return Told ? Lang.T("Você escolheu este tipo") : string.Join(". ", Why.ToArray()); } }
    }
}
