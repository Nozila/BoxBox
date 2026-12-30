using System;
using System.Collections.Generic;

namespace BoxBox
{
    static partial class Tests
    {
        static void Review4_() { foreach (Action a in new Action[] { Asked4_ }) a(); }
        /// A yes is only for the question the person has just read, whatever is waiting for one.
        static void Asked4_()
        {
            DateTime now = new DateTime(2026, 12, 26, 10, 0, 0); Diary d = new Diary(); d.Topics.Add(new Topic { Id = "t1", Name = "Viagem" }); d.Topics.Add(new Topic { Id = "t2", Name = "Conta" }); Around a = Near_(d, now.AddMinutes(1)); Action<string, string> says = delegate(string topic, string text) { d.Talk.Add(new Line { Text = text, Topic = topic, Time = Store.Stamp(now) }); };
            d.Wish = Texts.Order("11955554444", "Ana", "chego já", now); says("t1", d.Wish.Ask); says("t2", "Quer que eu pesquise os hotéis?"); d.Into = "t2"; Check("SMS à espera em uma conversa: o sim dito em outra não é para ele", Plugs.Answer("sim", d, a) == null && d.Wish != null); Reply r = Plugs.Answer("pode fazer", d, a); Check("“pode fazer” dito lá mostra o SMS de novo, em vez de mandar", r != null && r.Later == null && r.Text.Contains("chego já") && r.Text.Contains("11955554444") && d.Wish != null);
            d.Into = "t1"; r = Plugs.Answer("sim", d, a); Check("na conversa em que a pergunta está, o sim vale", r != null && r.Later != null && d.Wish == null);
            d = new Diary(); d.Setup.Shell = true; a = Near_(d, now.AddMinutes(1)); d.Wish = Term.Order("Get-Date", @"C:\", now); says(null, "Este SMS sai do seu celular. Para mandar, diga “pode fazer”."); Check("a pergunta mostrada era de outro pedido: o comando não roda com um sim solto", Plugs.Answer("sim", d, a) == null && d.Wish != null); r = Plugs.Answer("pode fazer", d, a); Check("nem com “pode fazer”: o comando é mostrado antes", r != null && r.Later == null && r.Text.Contains("Get-Date") && d.Wish != null); says(null, r.Text); Check("um não solto só cancela o que está à vista", Plugs.Answer("não", d, a) != null && d.Wish == null);
            d.Wish = Term.Order("Get-Date", @"C:\", now); a.Pressed = d.Wish.Time; says(null, "Outra coisa."); r = Plugs.Answer("pode fazer", d, a); Check("o botão da própria pergunta vale, mesmo com outra coisa dita depois", r != null && r.Later != null && d.Wish == null); a.Pressed = null;
            d.Wish = Term.Order("Get-Date", @"C:\", now); Check("com o agente perguntando outra coisa, o sim só é do comando se ele foi o último a perguntar", !Plugs.Takes("pode fazer", d, a)); says(null, d.Wish.Ask); Check("e então é dele", Plugs.Takes("pode fazer", d, a) && !Plugs.Takes("o azul", d, a)); d.Wish = null;
            d.Draw = Store.Stamp(now) + "|um farol à noite"; says(null, "Quer que eu pesquise os hotéis?"); Check("imagem paga à espera: o sim para outra pergunta não a cria", Papers.Draw("sim", d, a) == null && Papers.Draw("não", d, a) == null && d.Draw != null); r = Papers.Draw("pode criar", d, a); Check("“pode criar” mostra o preço de novo", r != null && r.Later == null && r.Text.Contains("farol") && d.Draw != null); says(null, r.Text); r = Papers.Draw("sim", d, a); Check("e com ela à vista, o sim vale", r != null && r.Later != null && d.Draw == null);
        }
    }
}
