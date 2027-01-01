using System;
using System.IO;

namespace BoxBox
{
    static partial class Tests
    {
        static void TopicCue_()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-cue-" + Guid.NewGuid());
            Directory.CreateDirectory(dir);
            try
            {
                TopicCue.Folder = dir;
                TopicCue.ClearShown();

                Around a = new Around { Now = new DateTime(2026, 12, 31, 18, 0, 0) };
                Diary d = new Diary { Into = "conv-a" };

                // 1. Create and verify encrypted persistence + no self-trigger on creation message.
                Reply created = Brain.Answer("quando eu falar do boleto, me lembra de pedir desconto", d, a);
                string file = Path.Combine(dir, TopicCue.File_);
                Check("cria lembrete por assunto sem disparar na própria criação e grava cifrado",
                    created != null &&
                    created.Text.Contains("boleto") &&
                    created.Text.Contains("pedir desconto") &&
                    !created.Text.Contains("Lembrete sobre") &&
                    File.Exists(file) &&
                    Crypt.Closed(file));

                // 2. List
                Reply list = Brain.Answer("quais lembretes por assunto eu tenho", d, a);
                Check("lista os lembretes por assunto salvos",
                    list != null && list.Text.Contains("boleto") && list.Text.Contains("pedir desconto"));

                // 3. Similar words MUST NOT trigger.
                Reply sim1 = Brain.Answer("preciso pegar o boletim escolar da marina", d, a);
                Reply sim2 = Brain.Answer("ouvi um bolero e comprei um coleto", d, a);
                Check("assunto parecido não dispara o lembrete",
                    !sim1.Text.Contains("pedir desconto") && !sim2.Text.Contains("pedir desconto"));

                // 4. Exact mention in conv-a triggers once.
                Reply hit1 = Brain.Answer("preciso pagar o boleto hoje", d, a);
                Reply hit2 = Brain.Answer("ainda sobre o boleto de internet", d, a);
                Check("avisa uma vez por conversa ao falar do assunto",
                    hit1.Text.Contains("pedir desconto") && !hit2.Text.Contains("pedir desconto"));

                // 5. Same topic in a NEW conversation triggers again once.
                d.Into = "conv-b";
                Reply hitB = Brain.Answer("chegaram os boletos do mês", d, a);
                Check("avisa de novo em outra conversa e aceita plural",
                    hitB.Text.Contains("pedir desconto"));

                // 6. Multi-word topic requires all content words.
                Brain.Answer("quando eu falar da conta de luz, me lembra de conferir o medidor", d, a);
                d.Into = "conv-c";
                Reply partial = Brain.Answer("chegou a conta de água", d, a);
                Reply full = Brain.Answer("a conta de luz veio cara", d, a);
                Check("assunto composto não dispara com só uma das palavras",
                    !partial.Text.Contains("conferir o medidor") && full.Text.Contains("conferir o medidor"));

                // 7. Delete removes it and stops future triggers.
                Reply del = Brain.Answer("apaga o lembrete do boleto", d, a);
                d.Into = "conv-d";
                Reply afterDel = Brain.Answer("preciso pagar o boleto", d, a);
                Check("apagar remove o lembrete por assunto",
                    del != null && del.Text.Contains("Apaguei") && !afterDel.Text.Contains("pedir desconto"));

                // 8. Normal time reminder still works undisturbed.
                Reply norm = Brain.Answer("me lembra de pausar em 40 minutos", d, a);
                Check("lembrete normal por horário continua funcionando",
                    norm != null && norm.Text.Contains("pausar") && norm.Text.Contains("18:40"));
            }
            finally
            {
                TopicCue.ClearShown();
                TopicCue.Folder = null;
                Wipe(dir);
            }
        }
    }
}
