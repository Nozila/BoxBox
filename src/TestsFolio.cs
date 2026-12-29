using System;
using System.IO;

namespace BoxBox
{
    static partial class Tests
    {
        /// The sheet of a game: the public page, the news and the achievements that Steam left on the disk.
        static void Folio_()
        {
            string page = "{\"9999991\":{\"success\":true,\"data\":{\"name\":\"Lua Torta\",\"is_free\":false,\"short_description\":\"Uma lua &amp; uma <b>cidade</b>.\",\"developers\":[\"Torto\"],\"publishers\":[\"Torto\"],\"genres\":[{\"id\":\"1\",\"description\":\"Aventura\"}],\"release_date\":{\"coming_soon\":false,\"date\":\"18/abr./2011\"},\"price_overview\":{\"final_formatted\":\"R$ 6,79\",\"initial_formatted\":\"R$ 33,99\",\"discount_percent\":80},\"header_image\":\"https://exemplo.com/a.jpg\"}}}";
            Folio f = new Folio(); Check("ficha do jogo pela página pública", Folio.Details(page, "9999991", f) && f.Text.StartsWith("Uma lua & uma cidade") && f.Maker == "Torto" && f.Kinds == "Aventura" && f.Out == "18/abr./2011" && f.Price == "R$ 6,79" && f.Cut == 80 && !f.Soon); Check("imagem de outro endereço não é usada", f.Cover == null); Check("resposta vazia ou quebrada não apaga nada", !Folio.Details("{\"9999991\":{\"success\":false}}", "9999991", f) && !Folio.Details("<html>", "9999991", f) && f.Maker == "Torto");
            string news = "{\"appnews\":{\"appid\":9999991,\"newsitems\":[{\"gid\":\"18510\",\"title\":\"Versão 1.4\",\"contents\":\"Versão 1.4: [b]menos[/b] espera {STEAM_CLAN_IMAGE}/1/a.png https://exemplo.com/x fim\",\"date\":1796626365,\"tags\":[\"patchnotes\"]},{\"gid\":\"../x\",\"title\":\"Ruim\",\"date\":1796626365},{\"gid\":\"5\",\"title\":\"Sem data\"}]}}";
            Check("notícias limpas, com endereço montado aqui", Folio.Told(news, "9999991", f) && f.News.Count == 1 && f.News[0].Patch && f.News[0].Text == "menos espera fim" && f.News[0].Link == "https://store.steampowered.com/news/app/9999991/view/18510" && Gifts.Good(f.News[0].Link));
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); Directory.CreateDirectory(dir); try
            {
                DateTime now = new DateTime(2026, 12, 29, 10, 0, 0); int asked = 0; string said = ""; Func<string, string> ask = delegate(string u) { asked++; said += u; return u.Contains("appdetails") ? page : news; }; Folio a = Folio.Fresh(dir, "9999991", ask, now); Check("a cópia fica guardada e vale por 12 horas", a != null && asked == 2 && !Folio.Read(dir, "9999991").Old(now.AddHours(11)) && Folio.Read(dir, "9999991").Old(now.AddHours(13)) && Folio.Read(dir, "9999991").News.Count == 1); Check("só vai o número do jogo, o país e o idioma", said.Contains("appids=9999991&cc=") && !said.Contains("steamid"));
                a = Folio.Fresh(dir, "9999991", delegate(string u) { if (u.Contains("appdetails")) throw new InvalidOperationException("sem resposta"); return news; }, now.AddDays(1)); Check("quando uma das duas não responde, o que havia continua", a != null && a.Maker == "Torto"); Check("sem internet não finge que atualizou", Folio.Fresh(dir, "9999991", delegate { throw new InvalidOperationException("sem"); }, now.AddDays(2)) == null && Folio.Fresh(dir, "..\\x", ask, now) == null);
            }
            finally { Wipe(dir); }
            string won = "[[\"badge\",{\"data\":{}}],[\"achievements\",{\"version\":2,\"data\":{\"vecHighlight\":[{\"strName\":\"Velha\",\"strDescription\":\"\",\"rtUnlocked\":1691692200,\"flAchieved\":72.5},{\"strName\":\"Nova\",\"strDescription\":\"\",\"rtUnlocked\":1796626365,\"flAchieved\":17}],\"vecUnachieved\":[{\"strName\":\"Rara\",\"strDescription\":\"\",\"flAchieved\":1.5,\"bHidden\":false},{\"strName\":\"Comum\",\"strDescription\":\"\",\"flAchieved\":46.9,\"bHidden\":false},{\"strName\":\"Segredo\",\"strDescription\":\"\",\"flAchieved\":80,\"bHidden\":true}],\"vecAchievedHidden\":[],\"nTotal\":293,\"nAchieved\":38}}]]";
            Feats t = Feats.Parse(won, "Ana"); Check("conquistas do disco: total, a mais nova primeiro e a mais comum que falta, sem contar segredo", t != null && t.Got == 38 && t.Total == 293 && t.Last[0].Name == "Nova" && t.Last[1].Rare == 72.5 && t.Next.Count == 2 && t.Next[0].Name == "Comum"); Check("arquivo sem conquistas não vira zero", Feats.Parse("[[\"badge\",{}]]", "Ana") == null && Feats.Parse("{", "Ana") == null && Feats.Parse("[[\"achievements\",{\"data\":{\"nTotal\":0}}]]", "Ana") == null);
        }
    }
}
