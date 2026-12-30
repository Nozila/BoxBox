using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace BoxBox
{
    /// What Windows itself keeps for each game in Settings, Display, Graphics: which card it opens on and the improvements for games in a window. It is the place of the person, so what is chosen here shows there and the other way round.
    /// Auto HDR for a single game stays out: the number Windows writes for it changed between versions and is not documented.
    static class WinGame
    {
        internal const string Place = @"Software\Microsoft\DirectX\UserGpuPreferences", All = "DirectXUserGlobalSettings";
        /// "A=1;B=2;" as Windows writes it. What is not known is kept as it came.
        internal static string Of(string line, string key) { Match m = Regex.Match(line ?? "", "(?:^|;)" + Regex.Escape(key) + "=([^;]*)"); return m.Success ? m.Groups[1].Value : null; }
        /// value null takes the choice out, and Windows decides again. "": nothing is left, so the line itself may go.
        internal static string With(string line, string key, string value) { List<string> l = new List<string>(); bool put = false; foreach (string p in (line ?? "").Split(';')) { if (p.Trim() == "") continue; if (!p.StartsWith(key + "=")) { l.Add(p); continue; } if (value != null && !put) { l.Add(key + "=" + value); put = true; } } if (value != null && !put) l.Add(key + "=" + value); return l.Count == 0 ? "" : string.Join(";", l.ToArray()) + ";"; }
        internal static string Read(string name) { try { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Place)) return k == null ? "" : k.GetValue(name) as string ?? ""; } catch (System.Security.SecurityException) { return null; } catch (UnauthorizedAccessException) { return null; } catch (System.IO.IOException) { return null; } }
        /// Written and read again: true only when Windows kept it.
        internal static bool Write(string name, string key, string value)
        {
            string was = Read(name); if (was == null) return false; string line = With(was, key, value); try { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Place)) { if (k == null) return false; if (line == "") k.DeleteValue(name, false); else k.SetValue(name, line, Microsoft.Win32.RegistryValueKind.String); } } catch (System.Security.SecurityException) { return false; } catch (UnauthorizedAccessException) { return false; } catch (System.IO.IOException) { return false; } return Of(Read(name), key) == value;
        }
        /// key, name, what it does, does it stand for every game, the numbers beside "Windows decides"
        internal sealed class Wish { public string Key, Name, About; public bool Every; public string[] Values, Names; public int At(string line) { string v = Of(line, Key); return v == null || Key == "GpuPreference" && v == "0" ? 0 : Array.IndexOf(Values, v); } }
        internal static List<Wish> List(int cards, bool eleven)
        {
            List<Wish> l = new List<Wish>(); string own = Lang.T("O Windows decide"); string[] sides = { own, Lang.T("Ligado"), Lang.T("Desligado") }; if (cards > 1) l.Add(new Wish { Key = "GpuPreference", Name = Lang.T("Placa que o jogo usa"), About = Lang.T("Em computador com duas placas, o jogo às vezes abre na mais fraca."), Values = new string[] { null, "2", "1" }, Names = new string[] { own, Lang.T("A mais forte"), Lang.T("A mais econômica") } });
            if (eleven) l.Add(new Wish { Key = "SwapEffectUpgradeEnable", Name = Lang.T("Otimizar jogo em janela"), About = Lang.T("Menos atraso em janela e sem borda, nos jogos de DirectX 10 e 11."), Values = new string[] { null, "1", "0" }, Names = sides });
            l.Add(new Wish { Key = "VRROptimizeEnable", Every = true, Name = Lang.T("Taxa variável pelo Windows"), About = Lang.T("Vale para todos os jogos. Leva G-SYNC e FreeSync a jogos que não pedem isso sozinhos."), Values = new string[] { null, "1", "0" }, Names = sides }); return l;
        }
    }

    sealed partial class Ui
    {
        StackPanel wishArea; string wishTold, wishOf; Dictionary<string, string> wishSample; int wishCards = -1;
        static int Cards_() { int n = 0; try { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}")) if (k != null) foreach (string s in k.GetSubKeyNames()) if (Regex.IsMatch(s, @"^\d{4}$")) try { using (Microsoft.Win32.RegistryKey d = k.OpenSubKey(s)) if (d != null && (d.GetValue("MatchingDeviceId") as string ?? "").StartsWith("pci\\", StringComparison.OrdinalIgnoreCase)) n++; } catch (System.Security.SecurityException) { } } catch (System.Security.SecurityException) { } catch (UnauthorizedAccessException) { } return n; }
        string WishLine(string name) { if (!example) return WinGame.Read(name); string s; if (wishSample == null) wishSample = new Dictionary<string, string>(); return wishSample.TryGetValue(name, out s) ? s : ""; }
        /// What Windows keeps for this game, under the settings of the driver.
        void WinRows(string exe)
        {
            if (wishArea == null) { StackPanel after = Get<StackPanel>("DriverArea"); Panel page = (Panel)after.Parent; wishArea = new StackPanel(); wishArea.Margin = new Thickness(0, 26, 0, 0); page.Children.Insert(page.Children.IndexOf(after) + 1, wishArea); } wishArea.Children.Clear(); wishArea.Visibility = If(exe != null); if (exe == null) return; if (wishOf != exe) { wishOf = exe; wishTold = null; } if (wishCards < 0) wishCards = example ? 2 : Cards_();
            TextBlock head = new TextBlock(); head.Text = Lang.T("Ajustes do Windows para o jogo"); head.Style = (Style)Window.Resources["Head"]; wishArea.Children.Add(head); Border card = new Border(); card.Style = Get<Border>("OptionBox").Style; /* "Card" is also the name of a colour */ card.Padding = new Thickness(24, 12, 0, 14); StackPanel s = new StackPanel(); card.Child = s; wishArea.Children.Add(card); string mine = WishLine(exe), every = WishLine(WinGame.All);
            if (mine == null || every == null) { FrameworkElement no = Failed_(Lang.T("Não consegui ler os ajustes do Windows"), Lang.T("O Windows não deixou abrir essa parte do registro."), Retry_(delegate { WinRows(exe); })); s.Children.Add(no); return; }
            UniformGrid u = new UniformGrid(); u.Columns = 2; s.Children.Add(u); bool was = loading; loading = true; foreach (WinGame.Wish w in WinGame.List(wishCards, example || Environment.OSVersion.Version.Build >= 22000)) { WinGame.Wish one = w; string name = w.Every ? WinGame.All : exe; u.Children.Add(Row(w.Name, w.About, false, w.Names, w.At(w.Every ? every : mine), Lang.T("Outro valor"), true, delegate(int i) { bool ok; if (example) { wishSample[name] = WinGame.With(WishLine(name), one.Key, one.Values[i]); ok = true; } else ok = WinGame.Write(name, one.Key, one.Values[i]); wishTold = ok ? one.Name + Lang.T(" guardado no Windows e conferido.") : Lang.T("O Windows não guardou essa mudança."); Window.Dispatcher.BeginInvoke(new Action(delegate { if (wishOf == exe) WinRows(exe); })); })); } loading = was;
            TextBlock t = Small(wishTold ?? Lang.T("São os mesmos dos Ajustes do Windows, em Tela e Elementos gráficos. Valem na próxima vez que o jogo abrir.")); t.Margin = new Thickness(0, 10, 24, 4); s.Children.Add(t);
        }
    }
}
