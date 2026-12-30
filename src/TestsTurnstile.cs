using System;
using System.Collections.Generic;

namespace BoxBox
{
    static partial class Tests
    {
        /// A game opened with the right account of Steam. Everything here is pretend: no store, no registry.
        static void Turnstile_()
        {
            string now = "76561197960265739"; bool open = true, playing = false, busy = false, stuck = false, may = true; List<string> did = new List<string>(), said = new List<string>(); Turnstile.Ways w = new Turnstile.Ways { Now = delegate { return now; }, Open = delegate { return open; }, Playing = delegate { return playing; }, Busy = delegate { return busy; }, Choose = delegate(string s) { did.Add("conta " + s); return may; }, Wait = delegate { }, Start = delegate(string what, string how) { did.Add((what + " " + how).Trim()); if (how == "-shutdown" && !stuck) open = false; if (how.StartsWith("-applaunch")) open = true; } };
            Turnstile.Forget(); string[] ana = { "Ana", "conta_a", "76561197960265739" }, leo = { "Leo", "conta_b", "76561197960265750" }; Func<string[], string> go = delegate(string[] who) { did.Clear(); said.Clear(); return Turnstile.Play(w, "steam.exe", "9999991", who, said.Add); };
            Check("Steam: a conta que já está nela só abre o jogo", go(ana) == null && string.Join("|", did.ToArray()) == "steam://rungameid/9999991"); Check("Steam: outra conta fecha, escolhe e abre o jogo, nessa ordem", go(leo) == null && string.Join("|", did.ToArray()) == "steam.exe -shutdown|conta conta_b|steam.exe -applaunch 9999991" && said.Count == 2 && said[1].Contains("Leo")); open = false; Check("Steam fechada: não há o que fechar", go(leo) == null && did.Count == 2);
            open = playing = true; Check("Steam: com jogo aberto, não fecha nada", go(leo) != null && did.Count == 0); playing = false; stuck = true; Check("Steam que não fecha: a conta não muda", go(leo) != null && did.Count == 1); stuck = false; busy = true; Check("Steam: não atrapalha o que baixa sem ela", go(leo) != null && did.Count == 0); busy = false; may = false; Check("Steam: sem a troca, o jogo não abre na conta errada", go(leo) != null && !did.Contains("steam.exe -applaunch 9999991")); may = true;
            open = false; now = null; go(leo); string wait = go(leo); Check("Steam: pedir de novo enquanto ela abre não a fecha nem abre outra vez: " + wait, wait != null && wait.Contains("Leo") && did.Count == 0); Check("Steam: outra conta pedida nesse meio continua valendo", go(ana) == null && did.Contains("conta conta_a")); DateTime later = DateTime.UtcNow.AddMinutes(4); Check("Steam: passado o tempo de abrir, o pedido volta a valer", Turnstile.Again(ana[2], "9999991", null, true, DateTime.UtcNow) && !Turnstile.Again(ana[2], "9999991", null, true, later) && !Turnstile.Again(ana[2], "9999991", leo[2], true, DateTime.UtcNow) && !Turnstile.Again(ana[2], "1", null, true, DateTime.UtcNow)); Turnstile.Forget(); now = "76561197960265739";
            Check("Steam: conta estranha não vira ordem", go(new string[] { "X", "a\" -x", "1" }) != null && did.Count == 0 && go(null) != null && Turnstile.Play(w, "steam.exe", "1 -x", leo, said.Add) != null && did.Count == 0); Check("o número da conta em uso", Turnstile.Long(11) == "76561197960265739" && Turnstile.Long(0) == null && Turnstile.Long(null) == null && Turnstile.Long(-1) == "76561202255233023");
            Owned.Title t = new Owned.Title { Name = "Lua Torta" }; t.By.Add(new Owned.Share { Account = "Leo", Minutes = 90, Seat = leo[2] }); List<string[]> all = new List<string[]> { ana, leo }; string other = Turnstile.Other(ana[2], t, all); Check("avisa quando o jogo abriu na conta de quem nunca o jogou: " + other, other != null && other.Contains("Ana") && other.Contains("Leo") && Turnstile.Other(leo[2], t, all) == null && Turnstile.Other(null, t, all) == null && Turnstile.Other(ana[2], new Owned.Title(), all) == null && Turnstile.Other(ana[2], null, all) == null);
        }
    }
}
