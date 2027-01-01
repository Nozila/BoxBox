using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;

namespace BoxBox
{
    static partial class Tests
    {
        /// An invented Android TV / Google TV on 127.0.0.1 speaking mTLS and varint protobuf frames.
        sealed class FakeAtv : IDisposable
        {
            readonly TcpListener ear = new TcpListener(IPAddress.Loopback, 0);
            readonly X509Certificate2 cert;
            readonly Action<SslStream, X509Certificate2> talk;
            public int Port { get { return ((IPEndPoint)ear.LocalEndpoint).Port; } }
            public FakeAtv(X509Certificate2 serverCert, Action<SslStream, X509Certificate2> talk)
            {
                cert = serverCert; this.talk = talk; ear.Start();
                Thread t = new Thread(Run); t.IsBackground = true; t.Start();
            }
            void Run()
            {
                try
                {
                    while (true)
                    {
                        TcpClient c = ear.AcceptTcpClient();
                        ThreadPool.QueueUserWorkItem(delegate
                        {
                            try
                            {
                                using (c)
                                using (SslStream s = new SslStream(c.GetStream(), false, delegate { return true; }))
                                {
                                    s.AuthenticateAsServer(cert, true, (SslProtocols)3072, false);
                                    X509Certificate2 cli = s.RemoteCertificate == null ? null : new X509Certificate2(s.RemoteCertificate);
                                    try { talk(s, cli); } finally { if (cli != null) cli.Dispose(); }
                                }
                            }
                            catch (IOException) { } catch (AuthenticationException) { } catch (InvalidOperationException) { }
                        });
                    }
                }
                catch (SocketException) { } catch (InvalidOperationException) { }
            }
            public void Dispose() { ear.Stop(); }
        }

        static void TvRemote_()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-atv-" + Guid.NewGuid());
            Directory.CreateDirectory(dir);
            try
            {
                Lan.Look(dir); Thinker.Look(dir);
                // 0. LAN discovery records the androidtv door and offer.
                Clues cDef = new Clues(); cDef.Services.Add("_androidtvremote2._tcp");
                Thing tDef = new Thing { Ip = "192.168.0.25" };
                Lan.Tell(tDef, cDef, false, false);
                Clues cPort = new Clues(); cPort.Services.Add("_androidtvremote2._tcp"); cPort.Text["port _androidtvremote2._tcp"] = "6470";
                Thing tPort = new Thing { Ip = "192.168.0.26" };
                Lan.Tell(tPort, cPort, false, false);
                Check("descoberta registra porta e oferta do Android TV", tDef.Kind == "tv" && tDef.Door("androidtv") == "6466" && tDef.Offers.Contains("Android TV") && tPort.Door("androidtv") == "6470" && tPort.Offers.Contains("Android TV"));

                // 1. Certificate generated once, stored encrypted, reused with the same thumbprint.
                string thumb1, thumb2;
                using (X509Certificate2 c1 = TvRemote.Cert()) thumb1 = c1.Thumbprint;
                using (X509Certificate2 c2 = TvRemote.Cert()) thumb2 = c2.Thumbprint;
                string keyFile = Path.Combine(dir, "chave-" + TvRemote.Slot + ".dat");
                string rawDisk = File.Exists(keyFile) ? Encoding.UTF8.GetString(File.ReadAllBytes(keyFile)) : "";
                Check("certificado próprio da TV gerado, cifrado e reutilizado", thumb1 == thumb2 && File.Exists(keyFile) && !rawDisk.Contains("BoxBox") && !rawDisk.Contains("PRIVATE KEY"));

                // 2. Outside-LAN addresses are refused before any socket opens.
                bool outside = false;
                try { using (TvRemote.BeginPair("203.0.113.9", 6467, "Box Box", 1000)) { } } catch (HomeTrouble) { outside = true; }
                Check("controle remoto recusa endereço fora da rede", outside);

                // 3. Fuzzing protobuf decoder with random and truncated bytes.
                bool safe = true; Random rng = new Random(42);
                for (int i = 0; i < 1000; i++)
                {
                    byte[] junk = new byte[rng.Next(0, 80)]; rng.NextBytes(junk);
                    try { TvRemote.Proto.Read(junk); } catch (Exception) { safe = false; break; }
                }
                Check("1000 quadros protobuf estragados não derrubam o leitor", safe);

                // 4. Pairing flow v2 on 127.0.0.1 with mutual TLS and code verification.
                using (X509Certificate2 serverCert = TvRemote.MakeCert("TV-Sala"))
                {
                    byte[] nonce = { 0x4B, 0x9C };
                    byte[] receivedSecret = null;
                    byte[] expectedSecret = null;
                    bool sawReq = false, sawOpt = false, sawCfg = false;
                    int forceStatus = 200;

                    using (FakeAtv tv = new FakeAtv(serverCert, delegate(SslStream s, X509Certificate2 cli)
                    {
                        List<TvRemote.Field> m1 = TvRemote.Proto.Read(TvRemote.ReadFrame(s));
                        sawReq = TvRemote.Proto.Has(m1, 10) && TvRemote.Proto.Text(TvRemote.Proto.SubOf(m1, 10), 2) == "Box Box";
                        TvRemote.WriteFrame(s, new TvRemote.Proto().Int(1, 2).Int(2, 200).Sub(11, new TvRemote.Proto().Str(1, "TV da Marina")).Done());

                        List<TvRemote.Field> m2 = TvRemote.Proto.Read(TvRemote.ReadFrame(s));
                        sawOpt = TvRemote.Proto.Has(m2, 20);
                        TvRemote.WriteFrame(s, new TvRemote.Proto().Int(1, 2).Int(2, 200).Sub(20, new TvRemote.Proto().Int(3, 1)).Done());

                        List<TvRemote.Field> m3 = TvRemote.Proto.Read(TvRemote.ReadFrame(s));
                        sawCfg = TvRemote.Proto.Has(m3, 30);
                        TvRemote.WriteFrame(s, new TvRemote.Proto().Int(1, 2).Int(2, 200).Sub(31, new TvRemote.Proto()).Done());

                        List<TvRemote.Field> m4 = TvRemote.Proto.Read(TvRemote.ReadFrame(s));
                        receivedSecret = TvRemote.Proto.Raw(TvRemote.Proto.SubOf(m4, 40), 1);
                        TvRemote.WriteFrame(s, new TvRemote.Proto().Int(1, 2).Int(2, forceStatus).Sub(41, new TvRemote.Proto()).Done());
                    }))
                    {
                        // Happy path
                        using (X509Certificate2 cli = TvRemote.Cert())
                        {
                            byte[] trial = { 0, nonce[0], nonce[1] };
                            expectedSecret = TvRemote.Secret(cli, serverCert, trial);
                        }
                        string code = expectedSecret[0].ToString("X2") + nonce[0].ToString("X2") + nonce[1].ToString("X2");
                        using (TvRemote.PairSession p = TvRemote.BeginPair("127.0.0.1", tv.Port, "Box Box", 5000, "atv1", null, false))
                        {
                            Check("pareamento recebe o nome da TV", p.ServerName == "TV da Marina");
                            p.Finish(code);
                        }
                        Check("pareamento v2 troca pedido, opções, configuração e segredo SHA-256", sawReq && sawOpt && sawCfg && TvRemote.Paired(new Thing { Id = "atv1" }) && receivedSecret != null && Convert.ToBase64String(receivedSecret) == Convert.ToBase64String(expectedSecret));

                        // Wrong code rejected locally
                        bool badLocal = false;
                        using (TvRemote.PairSession p = TvRemote.BeginPair("127.0.0.1", tv.Port, "Box Box", 5000, "atv2", null, false))
                        {
                            string wrong = ((expectedSecret[0] ^ 0xFF) & 0xFF).ToString("X2") + nonce[0].ToString("X2") + nonce[1].ToString("X2");
                            try { p.Finish(wrong); } catch (HomeTrouble) { badLocal = true; }
                        }
                        Check("código errado é recusado antes de enviar", badLocal && !TvRemote.Paired(new Thing { Id = "atv2" }));

                        // Server answers STATUS_BAD_SECRET (402)
                        forceStatus = 402;
                        bool badRemote = false;
                        using (TvRemote.PairSession p = TvRemote.BeginPair("127.0.0.1", tv.Port, "Box Box", 5000, "atv3", null, false))
                        {
                            try { p.Finish(code); } catch (HomeTrouble) { badRemote = true; }
                        }
                        Check("recusa 402 da TV vira erro e não marca como pareada", badRemote && !TvRemote.Paired(new Thing { Id = "atv3" }));
                    }

                    // 5. Remote control flow on 127.0.0.1: handshake, ping, volume, keys, app link, text.
                    List<int> keys = new List<int>();
                    List<int> dirs = new List<int>();
                    int gotCode1 = 0, gotActive = 0, gotPing = 0, gotImeCounter = -1, gotFieldCounter = -1;
                    string gotAppLink = null, gotText = null;
                    ManualResetEvent done = new ManualResetEvent(false);

                    using (FakeAtv tv = new FakeAtv(serverCert, delegate(SslStream s, X509Certificate2 cli)
                    {
                        TvRemote.WriteFrame(s, new TvRemote.Proto().Sub(1, new TvRemote.Proto().Int(1, 622)).Done());
                        TvRemote.WriteFrame(s, new TvRemote.Proto().Sub(2, new TvRemote.Proto()).Done());
                        TvRemote.WriteFrame(s, new TvRemote.Proto().Sub(8, new TvRemote.Proto().Int(1, 77)).Done());
                        TvRemote.WriteFrame(s, new TvRemote.Proto().Sub(50, new TvRemote.Proto().Int(6, 15).Int(7, 9).Bool(8, false)).Done());
                        TvRemote.Proto app = new TvRemote.Proto().Int(1, 3).Str(10, "Video").Str(12, "com.example.video");
                        TvRemote.Proto tf = new TvRemote.Proto().Int(1, 5).Str(2, "").Int(3, 0).Int(4, 0);
                        TvRemote.WriteFrame(s, new TvRemote.Proto().Sub(20, new TvRemote.Proto().Sub(1, app).Sub(2, tf)).Done());
                        TvRemote.WriteFrame(s, new TvRemote.Proto().Sub(40, new TvRemote.Proto().Bool(1, true)).Done());

                        for (int n = 0; n < 30; n++)
                        {
                            byte[] raw;
                            try { raw = TvRemote.ReadFrame(s); } catch (IOException) { break; }
                            List<TvRemote.Field> m = TvRemote.Proto.Read(raw);
                            if (TvRemote.Proto.Has(m, 1)) gotCode1 = TvRemote.Proto.IntOf(TvRemote.Proto.SubOf(m, 1), 1, 0);
                            if (TvRemote.Proto.Has(m, 2)) gotActive = TvRemote.Proto.IntOf(TvRemote.Proto.SubOf(m, 2), 1, 0);
                            if (TvRemote.Proto.Has(m, 9)) gotPing = TvRemote.Proto.IntOf(TvRemote.Proto.SubOf(m, 9), 1, 0);
                            if (TvRemote.Proto.Has(m, 10))
                            {
                                List<TvRemote.Field> k = TvRemote.Proto.SubOf(m, 10);
                                keys.Add(TvRemote.Proto.IntOf(k, 1, 0));
                                dirs.Add(TvRemote.Proto.IntOf(k, 2, 0));
                            }
                            if (TvRemote.Proto.Has(m, 90)) gotAppLink = TvRemote.Proto.Text(TvRemote.Proto.SubOf(m, 90), 1);
                            if (TvRemote.Proto.Has(m, 21))
                            {
                                List<TvRemote.Field> b = TvRemote.Proto.SubOf(m, 21);
                                gotImeCounter = TvRemote.Proto.IntOf(b, 1, -1);
                                gotFieldCounter = TvRemote.Proto.IntOf(b, 2, -1);
                                List<TvRemote.Field> ed = TvRemote.Proto.SubOf(b, 3);
                                gotText = TvRemote.Proto.Text(TvRemote.Proto.SubOf(ed, 2), 3);
                                done.Set();
                            }
                        }
                    }))
                    {
                        Thing dev = new Thing { Id = "atv1", Ip = "127.0.0.1", Kind = "tv" };
                        dev.Doors["androidtv"] = tv.Port.ToString();
                        using (TvRemote.RemoteSession r = TvRemote.Connect(dev, 5000))
                        {
                            Check("controle lê estado inicial da TV", r.IsOn && r.Volume == 9 && r.VolumeMax == 15 && !r.Muted && r.CurrentApp == "com.example.video");
                            r.SendAction("power");
                            r.SendAction("up");
                            r.SendAction("down");
                            r.SendAction("left");
                            r.SendAction("right");
                            r.SendAction("ok");
                            r.SendAction("back");
                            r.SendAction("home");
                            r.SendAction("vol_up");
                            r.SendAction("vol_down");
                            r.SendAction("mute");
                            r.LaunchApp("https://example.com/app");
                            r.SendText("marina");
                            done.WaitOne(3000);
                        }
                        int[] expectedKeys = { TvRemote.Key.Power, TvRemote.Key.Up, TvRemote.Key.Down, TvRemote.Key.Left, TvRemote.Key.Right, TvRemote.Key.Ok, TvRemote.Key.Back, TvRemote.Key.Home, TvRemote.Key.VolumeUp, TvRemote.Key.VolumeDown, TvRemote.Key.Mute };
                        bool sameKeys = keys.Count == expectedKeys.Length;
                        for (int i = 0; sameKeys && i < expectedKeys.Length; i++) sameKeys = keys[i] == expectedKeys[i] && dirs[i] == 3;
                        Check("handshake, ping, teclas, link de app e texto chegam certos", gotCode1 == 622 && gotActive == 622 && gotPing == 77 && sameKeys && gotAppLink == "https://example.com/app" && gotImeCounter == 3 && gotFieldCounter == 5 && gotText == "marina");
                    }
                    using (X509Certificate2 stranger = TvRemote.MakeCert("TV-Sala")) using (FakeAtv fake = new FakeAtv(stranger, delegate(SslStream s, X509Certificate2 cli) { TvRemote.WriteFrame(s, new TvRemote.Proto().Sub(40, new TvRemote.Proto().Bool(1, true)).Done()); }))
                    {
                        Thing dev = new Thing { Id = "atv1", Ip = "127.0.0.1", Kind = "tv" }; dev.Doors["androidtv"] = fake.Port.ToString(); bool refused = false; try { using (TvRemote.Connect(dev, 5000)) { } } catch (HomeTrouble) { refused = true; }
                        Check("outro aparelho no lugar da TV pareada é recusado", refused && TvRemote.ParseCode("+1AB0x") == null && TvRemote.ParseCode("12ab CD") != null);
                    }
                }
            }
            finally
            {
                Lan.Look(null); Thinker.Look(null);
                Wipe(dir);
            }
        }
    }
}
