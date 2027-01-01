using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using System.Threading;

namespace BoxBox
{
    static partial class Tests
    {
        static void TvTalk_()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-tvtalk-" + Guid.NewGuid());
            Directory.CreateDirectory(dir);
            try
            {
                TvTalk.Reset();
                Lan.Look(dir);
                Thinker.Look(dir);

                Thing tv = new Thing { Id = "atv-sala", Name = "TV da sala", Kind = "tv", Ip = "127.0.0.1", Here = true };
                Lan.Edit(delegate(Lan w) { w.All.Clear(); w.All.Add(tv); });

                Around a = new Around { Now = new DateTime(2026, 12, 31, 20, 0, 0) };
                Diary d = new Diary();

                Func<string, Reply> say = delegate(string msg)
                {
                    Reply r = Brain.Rules(msg, d, a);
                    if (r != null && r.Later != null) r.Text = r.Later();
                    return r;
                };

                using (X509Certificate2 serverCert = TvRemote.MakeCert("TV-Sala"))
                {
                    byte[] nonce = { 0x3A, 0x7E };
                    byte[] expectedSecret;
                    using (X509Certificate2 cli = TvRemote.Cert())
                    {
                        expectedSecret = TvRemote.Secret(cli, serverCert, new byte[] { 0, nonce[0], nonce[1] });
                    }
                    string validCode = expectedSecret[0].ToString("X2") + nonce[0].ToString("X2") + nonce[1].ToString("X2");
                    string wrongHex = ((expectedSecret[0] ^ 0xFF) & 0xFF).ToString("X2") + nonce[0].ToString("X2") + nonce[1].ToString("X2");

                    using (FakeAtv pairSrv = new FakeAtv(serverCert, delegate(SslStream s, X509Certificate2 cli)
                    {
                        TvRemote.Proto.Read(TvRemote.ReadFrame(s));
                        TvRemote.WriteFrame(s, new TvRemote.Proto().Int(1, 2).Int(2, 200).Sub(11, new TvRemote.Proto().Str(1, "TV da sala")).Done());
                        TvRemote.Proto.Read(TvRemote.ReadFrame(s));
                        TvRemote.WriteFrame(s, new TvRemote.Proto().Int(1, 2).Int(2, 200).Sub(20, new TvRemote.Proto().Int(3, 1)).Done());
                        TvRemote.Proto.Read(TvRemote.ReadFrame(s));
                        TvRemote.WriteFrame(s, new TvRemote.Proto().Int(1, 2).Int(2, 200).Sub(31, new TvRemote.Proto()).Done());
                        try
                        {
                            byte[] secretFrame = TvRemote.ReadFrame(s);
                            if (secretFrame != null && secretFrame.Length > 0)
                                TvRemote.WriteFrame(s, new TvRemote.Proto().Int(1, 2).Int(2, 200).Sub(41, new TvRemote.Proto()).Done());
                        }
                        catch (IOException) { }
                    }))
                    {
                        List<int> gotKeys = new List<int>();
                        string gotApp = null, gotText = null;
                        bool tvOn = true;
                        ManualResetEvent sawText = new ManualResetEvent(false);

                        using (FakeAtv cmdSrv = new FakeAtv(serverCert, delegate(SslStream s, X509Certificate2 cli)
                        {
                            TvRemote.WriteFrame(s, new TvRemote.Proto().Sub(1, new TvRemote.Proto().Int(1, 622)).Done());
                            TvRemote.WriteFrame(s, new TvRemote.Proto().Sub(40, new TvRemote.Proto().Bool(1, tvOn)).Done());
                            for (int n = 0; n < 20; n++)
                            {
                                byte[] raw;
                                try { raw = TvRemote.ReadFrame(s); } catch (IOException) { break; }
                                List<TvRemote.Field> m = TvRemote.Proto.Read(raw);
                                if (TvRemote.Proto.Has(m, 10)) gotKeys.Add(TvRemote.Proto.IntOf(TvRemote.Proto.SubOf(m, 10), 1, 0));
                                if (TvRemote.Proto.Has(m, 90)) gotApp = TvRemote.Proto.Text(TvRemote.Proto.SubOf(m, 90), 1);
                                if (TvRemote.Proto.Has(m, 21))
                                {
                                    List<TvRemote.Field> ed = TvRemote.Proto.SubOf(TvRemote.Proto.SubOf(m, 21), 3);
                                    gotText = TvRemote.Proto.Text(TvRemote.Proto.SubOf(ed, 2), 3);
                                    sawText.Set();
                                }
                            }
                        }))
                        {
                            Lan.Edit(delegate(Lan w)
                            {
                                Thing t = w.All[0];
                                t.Doors["androidtv"] = cmdSrv.Port.ToString();
                                t.Doors["androidtv_pair"] = pairSrv.Port.ToString();
                            });

                            // 1. Negative phrases before pairing must NOT trigger TV commands.
                            Check("frases fora de contexto não viram comando de TV",
                                TvTalk.Answer("abre o YouTube", " abre o youtube ", d, a, HomeTalk.Later) == null &&
                                TvTalk.Answer("escreve um e-mail", " escreve um e mail ", d, a, HomeTalk.Later) == null &&
                                TvTalk.Answer("ok", " ok ", d, a, HomeTalk.Later) == null &&
                                TvTalk.Answer("volta o arquivo", " volta o arquivo ", d, a, HomeTalk.Later) == null &&
                                TvTalk.Answer("cancelar", " cancelar ", d, a, HomeTalk.Later) == null &&
                                TvTalk.Answer("volta a música na TV da sala", " volta a musica na tv da sala ", d, a, HomeTalk.Later) == null &&
                                TvTalk.Answer("aumenta o brilho da luz da sala", " aumenta o brilho da luz da sala ", d, a, HomeTalk.Later) == null);

                            Check("volume e brilho da TV nunca mexem neste computador", Switches.Answer(" aumenta o volume da tv da sala ", null) == null && Switches.Answer(" abaixa o volume da televisao ", null) == null && Switches.Answer(" volume da tv em 30 ", null) == null);

                            // 2. Unpaired TV explains how to pair.
                            Reply unpaired = say("abre o YouTube na TV da sala");
                            Check("TV sem parear explica como parear", unpaired != null && unpaired.Text.Contains("parear") && unpaired.Text.Contains("TV da sala"));

                            Lan.Edit(delegate(Lan w) { foreach (Thing x in w.All) if (x.Door("androidtv") != null) x.Doors["cast"] = "8009"; });
                            Check("sem parear, volume, mudo, ligar e voltar seguem pelo caminho de antes",
                                TvTalk.Answer("aumenta o volume da TV da sala", " aumenta o volume da tv da sala ", d, a, HomeTalk.Later) == null &&
                                TvTalk.Answer("silencia a TV da sala", " silencia a tv da sala ", d, a, HomeTalk.Later) == null &&
                                TvTalk.Answer("liga a TV da sala", " liga a tv da sala ", d, a, HomeTalk.Later) == null &&
                                TvTalk.Answer("volta na TV da sala", " volta na tv da sala ", d, a, HomeTalk.Later) == null &&
                                TvTalk.Answer("desliga a TV da sala", " desliga a tv da sala ", d, a, HomeTalk.Later) != null);
                            Lan.Edit(delegate(Lan w) { foreach (Thing x in w.All) x.Doors.Remove("cast"); });

                            // 3. Cancel pairing flow.
                            Reply pStart = say("parear a TV da sala");
                            Check("início de pareamento pede código de 6 caracteres", pStart != null && pStart.Text.Contains("6 caracteres") && TvTalk.HasPending);
                            Reply pCancel = say("cancelar");
                            Check("cancelar encerra o pareamento", pCancel != null && pCancel.Text.Contains("cancelado") && !TvTalk.HasPending);

                            // 4. Timeout expiry.
                            say("parear a TV da sala");
                            a.Now = a.Now.AddMinutes(3);
                            Reply pExp = say(validCode);
                            Check("código após o prazo é recusado por expiração", pExp != null && pExp.Text.Contains("expirou") && !TvTalk.HasPending);
                            a.Now = new DateTime(2026, 12, 31, 20, 0, 0);

                            // 5. Wrong format and wrong hex code, then valid code completes pairing.
                            say("parear a TV da sala");
                            Reply badFmt = say("código 1234Z");
                            Check("código com formato inválido avisa sem encerrar sessão", badFmt != null && badFmt.Text.Contains("6 caracteres") && TvTalk.HasPending);
                            Reply badVal = say(wrongHex);
                            Check("código errado é recusado e mantém pareamento aberto", badVal != null && badVal.Text.Contains("não confere") && TvTalk.HasPending);
                            Reply paired = say(validCode);
                            Check("código certo conclui pareamento da TV", paired != null && paired.Text.Contains("TV pareada") && !TvTalk.HasPending && TvRemote.Paired(tv));

                            // 6. Paired commands: power, home, back, arrows, ok, volume, app, text.
                            tvOn = false; say("liga a TV da sala");
                            tvOn = true; say("desliga a TV da sala");
                            say("início na TV da sala");
                            say("volta na TV da sala");
                            say("seta cima na TV da sala");
                            say("seta baixo na TV da sala");
                            say("seta esquerda na TV da sala");
                            say("seta direita na TV da sala");
                            say("ok na TV da sala");
                            say("aumenta o volume da TV da sala");
                            say("abaixa o volume da TV da sala");
                            say("silencia a TV da sala");
                            say("abre o YouTube na TV da sala");
                            say("escreve Gato Preto na TV da sala");
                            sawText.WaitOne(2000);

                            int[] wantKeys = {
                                TvRemote.Key.Power, TvRemote.Key.Power, TvRemote.Key.Home, TvRemote.Key.Back,
                                TvRemote.Key.Up, TvRemote.Key.Down, TvRemote.Key.Left, TvRemote.Key.Right,
                                TvRemote.Key.Ok, TvRemote.Key.VolumeUp, TvRemote.Key.VolumeDown, TvRemote.Key.Mute
                            };
                            bool keysOk = gotKeys.Count == wantKeys.Length;
                            for (int i = 0; keysOk && i < wantKeys.Length; i++) keysOk = gotKeys[i] == wantKeys[i];
                            Check("comandos pela conversa chegam certos na TV pareada: " + string.Join(",", gotKeys.ConvertAll<string>(delegate(int k) { return k.ToString(); }).ToArray()) + " " + gotApp + " " + gotText, keysOk && gotApp == "https://www.youtube.com" && gotText == "Gato Preto");
                        }
                    }
                }
            }
            finally
            {
                TvTalk.Reset();
                Lan.Look(null);
                Thinker.Look(null);
                Wipe(dir);
            }
        }
    }
}
