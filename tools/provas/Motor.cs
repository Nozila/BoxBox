// Um motor de IA de mentira, com o nome do verdadeiro (llama-server.exe): ocupa memória, diz que está vivo e repassa a conversa para o roteiro. Serve para provar como o Box Box abre, vigia e fecha o motor.
using System; using System.IO; using System.Net; using System.Threading;
static class Motor
{
    static byte[] peso; static void Main(string[] a)
    {
        string aqui = AppDomain.CurrentDomain.BaseDirectory, porta = "0"; File.AppendAllText(Path.Combine(aqui, "motor.txt"), "abriu " + string.Join(" ", a) + "\r\n"); for (int i = 0; i + 1 < a.Length; i++) if (a[i] == "--port") porta = a[i + 1];
        peso = new byte[900 << 20]; for (int i = 0; i < peso.Length; i += 4096) peso[i] = 1; HttpListener h = new HttpListener(); h.Prefixes.Add("http://127.0.0.1:" + porta + "/"); h.Start(); while (true) { HttpListenerContext c = h.GetContext(); ThreadPool.QueueUserWorkItem(delegate { try { Atende(c); } catch (Exception e) { File.AppendAllText(Path.Combine(aqui, "motor.txt"), "erro " + e.Message + "\r\n"); } }); }
    }
    static void Atende(HttpListenerContext c)
    {
        string p = c.Request.Url.AbsolutePath; if (p != "/v1/chat/completions" && p != "/v1/models") { byte[] ok = System.Text.Encoding.UTF8.GetBytes("{\"status\":\"ok\",\"tokens\":[1,2,3],\"default_generation_settings\":{\"n_ctx\":8192},\"total_slots\":1}"); c.Response.ContentType = "application/json"; c.Response.OutputStream.Write(ok, 0, ok.Length); c.Response.Close(); return; }
        HttpWebRequest r = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:8765" + p); r.Method = c.Request.HttpMethod; if (r.Method == "POST") { r.ContentType = "application/json"; using (Stream s = r.GetRequestStream()) c.Request.InputStream.CopyTo(s); }
        using (WebResponse w = r.GetResponse()) { c.Response.ContentType = w.ContentType; using (Stream s = w.GetResponseStream()) { byte[] b = new byte[4096]; int n; while ((n = s.Read(b, 0, b.Length)) > 0) { c.Response.OutputStream.Write(b, 0, n); c.Response.OutputStream.Flush(); } } } c.Response.Close();
    }
}
