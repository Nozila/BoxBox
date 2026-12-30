using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace BoxBox
{
    static partial class Tests
    {
        /// The phone, fourth round: where a notice leads, what the button of the yes is called and what is done, not stopped.
        static void Touched_()
        {
            Check("aviso leva à página do assunto", Alive.Page("queda 2026-12-20") == "falls" && Alive.Page("partida x") == "games" && Alive.Page("agenda a b") == "day" && Alive.Page("perdida 1") == "tasks" && Alive.Page("bateria 1") == "pc" && Alive.Page("aberta x") == "talk" && Alive.Page(null) == "talk");
            Func<string, string, string> verb = delegate(string plug, string tool) { return Plugs.Verb(new Wish { Plug = plug, Tool = tool }); }; Check("botão do e-mail e do SMS diz Mandar, o do terminal diz Rodar", verb(Outbox.Id, null) == "Mandar" && verb(Texts.Id, null) == "Mandar" && verb(HomeTalk.Id, "beam") == "Mandar" && verb(Term.Id, null) == "Rodar" && verb(Shift.Id, null) == "Fazer" && verb("outro", null) == "Fazer" && Plugs.Verb(null) == "Fazer");
            Func<Action<Chore>, bool> over = delegate(Action<Chore> f) { Chore c = new Chore { On = false, Once = "2026-12-26 08:00:00", Text = "x" }; f(c); return c.Over; }; Check("tarefa feita não é tarefa parada", over(delegate(Chore c) { c.Last = c.Once; }) && !over(delegate(Chore c) { }) && !over(delegate(Chore c) { c.Last = c.Once; c.Fails = 1; }) && !over(delegate(Chore c) { c.Last = c.Once; c.Missed = c.Once; }) && !over(delegate(Chore c) { c.Last = c.Once; c.Once = null; }) && !over(delegate(Chore c) { c.Last = c.Once; c.On = true; }));
        }
    }
}
