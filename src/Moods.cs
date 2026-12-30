using System;

namespace BoxBox
{
    /// Every face it has. Each one stands for something that is really happening; which one, and when, is decided in Temper, and nowhere by chance.
    public enum Mood
    {
        Calm, Asleep, Focus, Hot, Startled, Hurt, Happy, Thinking, Listening, Better, Record, // Better and Record only after a measurement says so, or a task that ended well
        Curious, Doubt, Intent, Reading, Searching, Proud, Sheepish, Wink, Tired, Waiting, Drawing, Hurry, Wary, Relieved, Party, Switching, Speaking
    }

    /// How a face comes in, and what its eyes do while it stays. Everything is a push on a spring, so another one can come in the middle.
    public sealed class Gesture
    {
        /// Morph: the eyes go straight from what they were to what they will be; otherwise they change behind a blink. Size, Roll, Bob: pushes. Turns: whole turns of the bands. Quick: how fast the eyes change.
        public bool Morph; public double Size, Roll, Bob, Quick = 11; public int Turns;
        /// Where the eyes go, one place after the other, and how long each one lasts. null: they do not wander by themselves.
        public double[] Path; public double Every; public bool Rolls; /* half a turn of the bands at each place */ public double Hop, Lid; // Hop: a push at each place; Lid: the lower eyelid, up and down, like who speaks
        static readonly Gesture plain = new Gesture(), startled = new Gesture { Morph = true, Size = 2.4, Quick = 30 }, happy = new Gesture { Size = 1.6, Roll = 900, Bob = -420 }, record = new Gesture { Size = 2.6, Turns = 1, Bob = -900 }, party = new Gesture { Size = 2.2, Turns = 1, Bob = -700, Path = new double[] { 0, -.35, 0, -.1 }, Every = 1.1, Hop = -420 },
            curious = new Gesture { Morph = true, Size = 1, Bob = -180 }, doubt = new Gesture { Morph = true, Size = -.6, Path = new double[] { .4, -.3, -.4, -.3 }, Every = 2.3 }, intent = new Gesture { Morph = true, Size = -.8, Quick = 16 }, proud = new Gesture { Size = 1.3, Bob = -360 }, sheepish = new Gesture { Size = -1.8, Bob = 240, Path = new double[] { -.8, .7, .5, .75 }, Every = 3.1 }, wink = new Gesture { Morph = true, Size = .9, Roll = 300, Quick = 26 },
            tired = new Gesture { Morph = true, Quick = 4, Size = -.7 }, waiting = new Gesture { Morph = true, Size = 1.4, Bob = -260, Path = new double[] { 0, 0 }, Every = 3, Hop = -240 }, wary = new Gesture { Morph = true, Size = -1, Quick = 6, Path = new double[] { -.9, 0, .9, 0 }, Every = 1.9 }, relieved = new Gesture { Morph = true, Size = 1.5, Quick = 5, Bob = 160 },
            thinking = new Gesture { Path = new double[] { .5, -.45, -.5, -.5, .1, -.7 }, Every = 1.35, Rolls = true }, reading = new Gesture { Path = new double[] { -.8, .4, -.27, .4, .27, .4, .8, .4, -.8, .75, -.27, .75, .27, .75, .8, .75 }, Every = .27 }, searching = new Gesture { Path = new double[] { -.95, 0, .95, 0, .2, -.6, .95, .3, -.95, .2, -.2, -.6 }, Every = .62 },
            drawing = new Gesture { Path = new double[] { .1, .75, .6, .75, .85, .4, .6, .1, .2, .3 }, Every = .36 }, hurry = new Gesture { Morph = true, Size = -.6, Path = new double[] { .95, 0 }, Every = .8, Rolls = true }, switching = new Gesture { Turns = 1, Size = -.8, Path = new double[] { .35, 0, -.35, 0 }, Every = .8 }, speaking = new Gesture { Morph = true, Path = new double[] { 0, 0 }, Every = .26, Lid = .16 };
        public static Gesture Of(Mood m)
        {
            switch (m)
            {
                case Mood.Startled: return startled; case Mood.Happy: case Mood.Better: return happy; case Mood.Record: return record; case Mood.Party: return party; case Mood.Curious: return curious; case Mood.Doubt: return doubt; case Mood.Intent: return intent; case Mood.Proud: return proud; case Mood.Sheepish: return sheepish; case Mood.Wink: return wink; case Mood.Tired: return tired;
                case Mood.Waiting: return waiting; case Mood.Wary: return wary; case Mood.Relieved: return relieved; case Mood.Thinking: return thinking; case Mood.Reading: return reading; case Mood.Searching: return searching; case Mood.Drawing: return drawing; case Mood.Hurry: return hurry; case Mood.Switching: return switching; case Mood.Speaking: return speaking; default: return plain;
            }
        }
        /// Where the bands rest, in degrees: at the sides, or on the way when it is in the middle of something.
        public static double Turned(Mood m) { return m == Mood.Thinking || m == Mood.Hurry ? 55 : m == Mood.Switching ? 90 : 0; }
        /// How big it stands.
        public static double Swell(Mood m) { switch (m) { case Mood.Asleep: return .95; case Mood.Hurt: case Mood.Sheepish: return .97; case Mood.Tired: return .98; case Mood.Hot: case Mood.Listening: case Mood.Waiting: return 1.02; case Mood.Startled: case Mood.Happy: case Mood.Better: case Mood.Proud: return 1.03; case Mood.Record: case Mood.Party: return 1.04; default: return 1; } }
    }

    /// What each face is called and what makes it show up, for whoever points at it and for the sheet of all of them.
    public static class Moods
    {
        static readonly string[][] words =
        {
            new string[] { "Calmo", "Nada acontecendo agora." }, new string[] { "Dormindo", "A janela está aberta e ninguém mexe há um minuto e meio." }, new string[] { "Quieto", "Um jogo está aberto." }, new string[] { "Quente", "A placa passou do próprio limite de calor." }, new string[] { "Surpreso", "Três engasgos em dez segundos, ou memória acabando." }, new string[] { "Pneu furado", "Queda da placa há menos de meia hora, ou algo que quebrou." }, new string[] { "Contente", "Um jogo abriu ou fechou, ou você agradeceu." }, new string[] { "Pensando", "Uma IA está montando a resposta ou o próximo passo." }, new string[] { "Ouvindo", "O microfone está aberto para você." }, new string[] { "Melhorou", "Uma tarefa terminou bem, ou uma medição mostrou ganho." }, new string[] { "Recorde", "A melhor média já medida naquele jogo." },
            new string[] { "Curioso", "Olhando a tela ou abrindo algo para ver." }, new string[] { "Em dúvida", "Falta uma informação que só você tem." }, new string[] { "Concentrado", "Clicando, escrevendo ou montando algo." }, new string[] { "Lendo", "Lendo uma página, uma lista ou um arquivo." }, new string[] { "Procurando", "Pesquisando na internet ou comparando." }, new string[] { "Orgulhoso", "Terminou, e cada ponto foi conferido." }, new string[] { "Sem graça", "Ele errou ou não conseguiu." }, new string[] { "Piscadela", "Combinado: lembrete, tarefa, ajuste ou caminho guardado." }, new string[] { "Cansado", "Madrugada com você ainda aqui, ou bateria no fim." }, new string[] { "Esperando você", "Só continua quando você disser." },
            new string[] { "Desenhando", "Desenhando ou pintando." }, new string[] { "Com pressa", "Já tem outro pedido esperando este acabar." }, new string[] { "Desconfiado", "Isto mexe com dinheiro, senha ou outro assistente." }, new string[] { "Aliviado", "A placa estava quente demais e esfriou." }, new string[] { "Comemorando", "Uma meta inteira foi cumprida." }, new string[] { "Trocando de IA", "A IA da vez parou e a próxima da fila assumiu." }, new string[] { "Falando", "Lendo a resposta em voz alta." }
        };
        public static string Name(Mood m) { return Lang.T(words[(int)m][0]); }
        public static string When(Mood m) { return Lang.T(words[(int)m][1]); }
    }
}
