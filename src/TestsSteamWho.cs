using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace BoxBox
{
    static partial class Tests
    {
        /// Names and pictures of the accounts of this computer, and what the page of Steam says when something fails.
        static void SteamWho_T()
        {
            const string A = "76561197960265729", B = "76561197960265730", C = "76561197960265731"; Func<string, string, string, string> one = delegate(string id, string sign, string name) { return "\"" + id + "\"\n{\n" + (sign == null ? "" : "\"AccountName\" \"" + sign + "\"\n") + "\"PersonaName\" \"" + name + "\"\n}\n"; }; Func<string, string> all = delegate(string s) { return "\"users\"\n{\n" + s + "}"; };
            Dictionary<string, string> n = SteamWho.Names(all(one(A, "ana1@example.com", "Ana") + one(B, "ana_2", "Ana") + one(C, null, "Leo"))); Check("duas contas com o mesmo nome: nem e-mail nem pedaço de número", n[A] == "Ana (e-mail)" && n[B] == "Ana (ana_2)" && n[C] == "Leo");
            n = SteamWho.Names(all(one(B, "ana2@example.com", "Ana") + one(A, "ana1@example.com", "Ana"))); Check("duas com e-mail continuam diferentes, seja qual for a ordem", n[A] == "Ana (e-mail)" && n[B] == "Ana (e-mail 2)"); Check("conta sem nome escrito", SteamWho.Names(all("\"" + A + "\"\n{\n\"AccountName\" \"caio_1\"\n}\n"))[A] == "caio_1" && SteamWho.Names(all("\"" + A + "\"\n{\n\"AccountName\" \"c@example.com\"\n}\n"))[A] == SteamWho.Some_);
            Check("nome guardado nas notas da própria conta", SteamWho.Own("\"UserLocalConfigStore\"\n{\n\"friends\"\n{\n\"PersonaName\" \"Caio\"\n\"2\"\n{\n\"name\" \"Leo\"\n}\n}\n}") == "Caio" && SteamWho.Own("\"a\"\n{\n}") == null);
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); Directory.CreateDirectory(Path.Combine(dir, @"config\avatarcache")); try
            {
                byte[] png = new byte[90]; png[0] = 0x89; png[1] = (byte)'P'; png[2] = (byte)'N'; png[3] = (byte)'G'; File.WriteAllBytes(Path.Combine(dir, @"config\avatarcache\" + A + ".png"), png); File.WriteAllText(Path.Combine(dir, @"config\avatarcache\" + B + ".png"), "quebrada"); int asked = 0; string said; const string face = "https://avatars.fastly.steamstatic.com/abc_full.jpg", xml = "<profile><steamID64>" + B + "</steamID64><steamID><![CDATA[Leo &]]></steamID><avatarFull><![CDATA[" + face + "]]></avatarFull></profile>";
                Func<string, string> ask = delegate(string u) { asked++; return u.Contains(B) ? xml : "<response><error>x</error></response>"; }; Func<string, byte[]> bring = delegate(string u) { return u == face ? png : null; };
                Check("a foto da conta vem do disco, sem perguntar nada", SteamWho.Picture(dir, A, true, ask, bring, out said) != null && asked == 0); Check("a que falta ou não abre vem da página pública, com o nome", SteamWho.Picture(dir, B, true, ask, bring, out said) != null && said == "Leo &" && asked == 1); Check("quem desligou as perguntas não pergunta", SteamWho.Picture(dir, B, false, ask, bring, out said) == null && asked == 1);
                Check("sem foto em lugar nenhum, fica a letra", SteamWho.Picture(dir, C, true, ask, bring, out said) == null && said == null && SteamWho.Picture(dir, C, true, delegate(string u) { throw new InvalidOperationException(); }, bring, out said) == null); Check("número que não é de conta não vira caminho", SteamWho.Local(dir, @"..\x") == null && SteamWho.Local(dir, null) == null); Check("foto só do endereço da Steam", SteamWho.Card(xml.Replace("avatars.fastly.steamstatic.com", "exemplo.com"))[1] == null);
                List<Stash.Seat> l = Stash.All(dir, dir, new List<string[]> { new string[] { "Ana", "ana", A, "" } }, null, DateTime.Now); Check("conta guardada sem jogos aqui também aparece", l != null && l.Count == 1 && l[0].Name == "Ana" && l[0].Bare != null);
            } finally { Directory.Delete(dir, true); }

            string why; SteamNo no; Check("erro que ninguém esperava vira aviso, e a página não pergunta para sempre", Ui.Tried_<string>(delegate { throw new FormatException(); }, out why, out no) == null && why != null && no == null); Check("o da Steam também", Ui.Tried_<string>(delegate { throw new SteamNo("closed", "x"); }, out why, out no) == null && why == "x" && no.Kind == "closed" && Ui.Tried_(delegate { return "certo"; }, out why, out no) == "certo" && why == null);
            using (Shop_ shop = new Shop_())
            {
                shop.Enter(); Func<string> tell = delegate { try { Fare.Read("profiles/" + Shop_.Me + "/badges/?l=english&p=1"); return "foi"; } catch (SteamNo e) { return e.Message; } }; int code = 403; shop.Say = delegate(HttpListenerContext c, string p, string b) { c.Response.StatusCode = code; return "null"; };
                string m = tell(); Check("cada recusa diz o que houve: " + m, m.Contains("403")); code = 503; m = tell(); Check("a Steam fora do ar não é culpa da internet: " + m, m.Contains("503") && m != Fare.Mute); shop.Say = delegate { Thread.Sleep(900); return "x"; }; int was = Fare.Wait_; Fare.Wait_ = 250; m = tell(); Fare.Wait_ = was; Check("demora tem nome próprio: " + m, m == Fare.Silent_(WebExceptionStatus.Timeout)); Thread.Sleep(800);
                string f = Path.Combine(shop.Dir, Fare.Faults), log = File.Exists(f) ? File.ReadAllText(f) : ""; Check("o registro diz quando, o código e a página, sem número de conta nem sessão", log.Contains("\t403\t/conta/badges/") && log.Contains("\t503\t") && !log.Contains("7656") && !log.Contains("steamLogin"));
                string set = "g_rgAppContextData = {\"9999992\":{\"name\":\"Mar de Vidro\",\"rgContexts\":{\"2\":{\"asset_count\":1}}},\"9999993\":{\"name\":\"Trem das Onze\",\"rgContexts\":{\"2\":{\"asset_count\":1}}}};\r\n"; Func<string, string> thing = delegate(string app) { return "{\"assets\":[{\"appid\":" + app + ",\"contextid\":\"2\",\"assetid\":\"11\",\"classid\":\"1\",\"instanceid\":\"0\",\"amount\":\"1\"}],\"descriptions\":[{\"classid\":\"1\",\"instanceid\":\"0\",\"market_hash_name\":\"x\",\"name\":\"X\",\"marketable\":1}],\"success\":1}"; };
                shop.Say = delegate(HttpListenerContext c, string p, string b) { if (p.Contains("/753/")) return thing("753"); if (p.Contains("/9999992/")) { c.Response.StatusCode = 403; return "null"; } return p.Contains("/9999993/") ? thing("9999993") : set; }; List<string> shut = new List<string>(); List<Loot> have = Stall.Shelf(Shop_.Me, null, null, shut); Check("um jogo fechado não derruba o mercado inteiro", have.Count == 2 && shut.Count == 1 && shut[0] == "Mar de Vidro");
                int times = 0; shop.Say = delegate(HttpListenerContext c, string p, string b) { if (p.Contains("p=2") && times++ == 0) { c.Response.StatusCode = 500; return ""; } return "badges <a class=\"pagelink\" href=\"?p=2\">2</a><div class=\"badge_row\"><a href=\"/gamecards/9999991/\"></a></div>"; }; Check("uma página que falha no meio não perde as de antes", Stash.Badges(Shop_.Me, Fare.Read, null).Count == 2 && times == 2);
            }
        }

        /// The browser of Windows, for real, on a page of this computer: it opens, the imitation signs in, the same return hands the session over and the window closes. Many times, because the fall depended on luck.
        static void Vestry_T()
        {
            if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true") { Check("esta prova abre janelas, então só roda no GitHub", true); return; } Check("o WebView2 existe aqui", Vestry.Engine() != null);
            using (Shop_ shop = new Shop_())
            {
                shop.Say = delegate(HttpListenerContext c, string p, string b) { c.Response.ContentType = "text/html; charset=utf-8"; if (p.Contains("/login/home")) return "<body>Entrada de mentira<script>setTimeout(function(){location='/login/pronto'},300)</script>"; if (p.Contains("/login/pronto")) { c.Response.Headers.Add("Set-Cookie", "steamLoginSecure=" + Shop_.Me + "%7C%7Cabc; path=/; HttpOnly"); return "<script>location='/id/ana'</script>"; } return "<body>Ana"; };
                Window owner = new Window { Width = 400, Height = 300, Title = "Prova" }; owner.Show(); Func<Func<bool>, int, bool> wait = delegate(Func<bool> done, int ms) { DateTime end = DateTime.Now.AddMilliseconds(ms); DispatcherFrame f = new DispatcherFrame(); DispatcherTimer t = new DispatcherTimer(); t.Interval = TimeSpan.FromMilliseconds(40); t.Tick += delegate { if (done() || DateTime.Now > end) { t.Stop(); f.Continue = false; } }; t.Start(); Dispatcher.PushFrame(f); return done(); };
                for (int i = 1; i <= 12; i++) { Fare.Box.Edit(delegate(Fare.Kept k) { k.Bits.Clear(); k.Account = null; }); int told = 0; string say = "nada"; Vestry v = new Vestry(owner, delegate(string s) { told++; say = s; }); string bad = v.Begin(); bool fine = bad == null && wait(delegate { return told > 0; }, 45000); wait(delegate { return false; }, 700); Check("entrada " + i + " de 12: abriu, entregou a sessão e fechou sem cair" + (bad ?? "") + (say ?? ""), fine && told == 1 && say == null && Fare.Account == Shop_.Me); if (!fine) return; }
                for (int i = 1; i <= 6; i++) { int told = 0; Vestry v = new Vestry(owner, delegate { told++; }); string bad = v.Begin(); int at = i * 220; wait(delegate { return false; }, at); v.Close(); wait(delegate { return false; }, 2500); Check("fechada pela pessoa depois de " + at + " ms, no meio da abertura", bad == null && told == 1); }
                wait(delegate { return false; }, 12000); Check("nada da entrada fica na pasta temporária", Directory.GetDirectories(Path.GetTempPath(), "BoxBox-steam-entrada*").Length == 0); owner.Close();
            }
        }
    }
}
