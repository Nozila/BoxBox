using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace BoxBox
{
    static partial class Tests
    {
        static void CastMore_()
        {
            bool wasPlain = Telly.Plain;
            Telly.Plain = true;
            try
            {
                string[][] tracks = new string[][] {
                    new string[] { "Canção da Marina", "Leo", "240" },
                    new string[] { "Segunda Faixa", "Leo", "180" }
                };
                int idx = 0; double pos = 42.5; bool hasApp = true, hasMedia = true, sawPong = false, failNext = false;
                List<string> types = new List<string>();
                Func<string> mediaStatus = delegate
                {
                    if (!hasMedia) return "{\"type\":\"MEDIA_STATUS\",\"status\":[]}";
                    string[] tr = tracks[idx];
                    return "{\"type\":\"MEDIA_STATUS\",\"status\":[{\"mediaSessionId\":7,\"playerState\":\"PLAYING\",\"currentTime\":" + pos.ToString(CultureInfo.InvariantCulture) + ",\"supportedMediaCommands\":1539,\"media\":{\"duration\":" + tr[2] + ",\"metadata\":{\"title\":\"" + tr[0] + "\",\"artist\":\"" + tr[1] + "\"}}}]}";
                };
                Func<string> recvStatus = delegate
                {
                    string apps = hasApp ? "[{\"appId\":\"CC1AD845\",\"displayName\":\"Música da Casa\",\"transportId\":\"t1\",\"sessionId\":\"s1\"}]" : "[]";
                    return "{\"type\":\"RECEIVER_STATUS\",\"status\":{\"volume\":{\"level\":0.6,\"muted\":false},\"applications\":" + apps + "}}";
                };
                using (Toy t = new Toy(delegate(Stream s)
                {
                    for (int n = 0; n < 12; n++)
                    {
                        byte[] h = new byte[4]; if (s.Read(h, 0, 4) < 4) return;
                        int size = h[0] << 24 | h[1] << 16 | h[2] << 8 | h[3];
                        byte[] b = new byte[size]; int have = 0;
                        while (have < size) { int k = s.Read(b, have, size - have); if (k <= 0) return; have += k; }
                        string txt = Telly.CastText(b) ?? "{}";
                        object o = Ai.Js().DeserializeObject(txt);
                        string kind = Ai.Get(o, "type") as string;
                        lock (types) if (kind != null) types.Add(kind);
                        if (kind == "PONG") { sawPong = true; continue; }
                        string reply = null;
                        if (kind == "GET_STATUS")
                        {
                            if (txt.Contains("\"requestId\":1"))
                            {
                                byte[] ping = Telly.CastPack("sender-0", "urn:x-cast:com.google.cast.tp.heartbeat", "{\"type\":\"PING\"}");
                                s.Write(ping, 0, ping.Length); s.Flush();
                                reply = recvStatus();
                            }
                            else reply = mediaStatus();
                        }
                        else if (failNext) { failNext = false; reply = "{\"type\":\"INVALID_REQUEST\"}"; }
                        else if (kind == "SEEK")
                        {
                            pos = Convert.ToDouble(Ai.Get(o, "currentTime"), CultureInfo.InvariantCulture);
                            reply = mediaStatus();
                        }
                        else if (kind == "QUEUE_NEXT") { idx = (idx + 1) % tracks.Length; pos = 0; reply = mediaStatus(); }
                        else if (kind == "QUEUE_PREV") { idx = (idx + tracks.Length - 1) % tracks.Length; pos = 0; reply = mediaStatus(); }
                        if (reply != null)
                        {
                            string ns = reply.Contains("RECEIVER_STATUS") ? "urn:x-cast:com.google.cast.receiver" : "urn:x-cast:com.google.cast.media";
                            byte[] pack = Telly.CastPack("sender-0", ns, reply);
                            s.Write(pack, 0, pack.Length); s.Flush();
                        }
                    }
                }))
                {
                    Thing cast = new Thing { Id = "c2", Ip = "127.0.0.1", Kind = "speaker" };
                    cast.Doors["cast"] = t.Port.ToString();

                    // Can() keeps the original 5 buttons so existing UI does not change.
                    Check("Cast mantém os 5 botões originais da tela", string.Join(",", Telly.Can(cast)) == "volume,mute,play,pause,stop");

                    // Status reads app, title, artist, state, position, duration, volume and mute; responds to PING.
                    CastNow s1 = Telly.CastStatus(cast);
                    Check("Cast lê o que está tocando, posição, duração e volume", s1.HasMedia && s1.Playing && s1.App == "Música da Casa" && s1.Title == "Canção da Marina" && s1.Artist == "Leo" && Math.Abs(s1.Position - 42.5) < .01 && Math.Abs(s1.Duration - 240) < .01 && s1.Volume == 60 && !s1.Muted && sawPong);

                    // Seek and clamping.
                    CastNow s2 = Telly.CastSeek(cast, 120);
                    CastNow sLow = Telly.CastSeek(cast, -10);
                    CastNow sHigh = Telly.CastSeek(cast, 999);
                    Check("Cast posiciona e limita entre zero e a duração", Math.Abs(s2.Position - 120) < .01 && Math.Abs(sLow.Position) < .01 && Math.Abs(sHigh.Position - 240) < .01);

                    // Step forward/backward.
                    Telly.CastSeek(cast, 120);
                    CastNow sFwd = Telly.CastStep(cast, 15);
                    CastNow sBack = Telly.CastStep(cast, -30);
                    Check("Cast avança e volta a posição atual", Math.Abs(sFwd.Position - 135) < .01 && Math.Abs(sBack.Position - 105) < .01);

                    // Next and previous track in queue.
                    CastNow sNext = Telly.CastNext(cast);
                    CastNow sPrev = Telly.CastPrev(cast);
                    Check("Cast avança e volta faixa na fila", sNext.Title == "Segunda Faixa" && sPrev.Title == "Canção da Marina");

                    // Telly.Do routes the new Cast actions without changing Can().
                    int vol;
                    Telly.Do(cast, "seek", 50, out vol);
                    Telly.Do(cast, "forward", 10, out vol);
                    Telly.Do(cast, "rewind", 20, out vol);
                    Check("Telly.Do aceita seek, forward e rewind no Cast", Math.Abs(pos - 40) < .01);
                    Telly.Do(cast, "next", -1, out vol);
                    bool wentNext = idx == 1;
                    Telly.Do(cast, "prev", -1, out vol);
                    Check("Telly.Do aceita next e prev no Cast", wentNext && idx == 0);

                    // Invalid request becomes HomeTrouble.
                    failNext = true; bool refused = false;
                    try { Telly.CastSeek(cast, 10); } catch (HomeTrouble) { refused = true; }
                    Check("INVALID_REQUEST do Cast vira aviso", refused);

                    // Idle device: status returns HasMedia=false without throwing; seek/next throw HomeTrouble.
                    hasMedia = false;
                    CastNow idleMedia = Telly.CastStatus(cast);
                    bool seekIdle = false;
                    try { Telly.CastStep(cast, 15); } catch (HomeTrouble) { seekIdle = true; }
                    hasApp = false;
                    CastNow idleApp = Telly.CastStatus(cast);
                    bool nextIdle = false;
                    try { Telly.CastNext(cast); } catch (HomeTrouble) { nextIdle = true; }
                    Check("Cast parado devolve vazio na leitura e avisa nos comandos", !idleMedia.HasMedia && !idleApp.HasMedia && seekIdle && nextIdle);
                }
            }
            finally { Telly.Plain = wasPlain; }
        }
    }
}
