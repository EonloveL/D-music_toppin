using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace MusicToppin.Tests
{
    internal static class AudioNormalizeTests
    {
        public static void Run()
        {
            Console.WriteLine("== 响度均衡 · 同源音频代理测试 ==");

            var sample = Encoding.ASCII.GetBytes("0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ");
            var upstream = new TcpListener(IPAddress.Loopback, 0);
            upstream.Start();
            var upPort = ((IPEndPoint)upstream.LocalEndpoint).Port;
            var upRunning = true;
            var upThread = new Thread(() =>
            {
                while (upRunning)
                {
                    try
                    {
                        using (var c = upstream.AcceptTcpClient())
                        using (var s = c.GetStream())
                        {
                            s.ReadTimeout = 2000;
                            var buf = new byte[2048];
                            var n = s.Read(buf, 0, buf.Length);
                            var req = Encoding.ASCII.GetString(buf, 0, Math.Max(0, n));
                            var start = 0;
                            var end = sample.Length - 1;
                            var isRange = false;
                            foreach (var line in req.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries))
                            {
                                if (line.StartsWith("Range: bytes=", StringComparison.OrdinalIgnoreCase))
                                {
                                    var spec = line.Substring(13).Trim().Split('-');
                                    int a, b;
                                    if (spec.Length == 2 && int.TryParse(spec[0], out a) && int.TryParse(spec[1], out b))
                                    {
                                        start = Math.Max(0, a);
                                        end = Math.Min(sample.Length - 1, b);
                                        isRange = true;
                                    }
                                }
                            }
                            var len = end - start + 1;
                            var head = isRange
                                ? "HTTP/1.1 206 Partial Content\r\nContent-Type: audio/mpeg\r\nAccept-Ranges: bytes\r\n" +
                                  "Content-Range: bytes " + start + "-" + end + "/" + sample.Length + "\r\n" +
                                  "Content-Length: " + len + "\r\nConnection: close\r\n\r\n"
                                : "HTTP/1.1 200 OK\r\nContent-Type: audio/mpeg\r\nAccept-Ranges: bytes\r\n" +
                                  "Content-Length: " + sample.Length + "\r\nConnection: close\r\n\r\n";
                            var hb = Encoding.ASCII.GetBytes(head);
                            s.Write(hb, 0, hb.Length);
                            s.Write(sample, start, len);
                        }
                    }
                    catch { if (!upRunning) return; }
                }
            }) { IsBackground = true };
            upThread.Start();

            using (var proxy = new PlayerPageServer("<!doctype html><html><body>ok</body></html>"))
            {
                var pUri = new Uri(proxy.Origin);

                var htmlResp = SendRaw(pUri.Port, "GET /player.html HTTP/1.1\r\nHost: 127.0.0.1:" + pUri.Port + "\r\nConnection: close\r\n\r\n");
                TestRun.Check(htmlResp.StartsWith("HTTP/1.1 200 OK"), "proxy: /player.html 返回 200");

                var badHost = SendRaw(pUri.Port, "GET /player.html HTTP/1.1\r\nHost: evil.example\r\nConnection: close\r\n\r\n");
                TestRun.Check(badHost.StartsWith("HTTP/1.1 403"), "proxy: 非本机 Host -> 403");

                var noTok = SendRaw(pUri.Port, "GET /audio HTTP/1.1\r\nHost: 127.0.0.1:" + pUri.Port + "\r\nConnection: close\r\n\r\n");
                TestRun.Check(noTok.StartsWith("HTTP/1.1 403"), "proxy: 未带令牌 /audio -> 403");

                var badTok = SendRaw(pUri.Port, "GET /audio?k=INVALID_TOKEN_1234567890 HTTP/1.1\r\nHost: 127.0.0.1:" + pUri.Port + "\r\nConnection: close\r\n\r\n");
                TestRun.Check(badTok.StartsWith("HTTP/1.1 403"), "proxy: 错误令牌 /audio -> 403");

                TestRun.Check(proxy.RegisterAudioUrl("file:///C:/secret.txt") == "", "proxy: 拒绝 file:// 协议");

                var regUrl = proxy.RegisterAudioUrl("http://127.0.0.1:" + upPort + "/track.mp3");
                TestRun.Check(regUrl.StartsWith(proxy.Origin + "/audio?k="), "proxy: 注册合法 HTTP 返回同源 URL");

                var regUri = new Uri(regUrl);
                var rangeResp = SendRaw(pUri.Port,
                    "GET " + regUri.PathAndQuery + " HTTP/1.1\r\nHost: 127.0.0.1:" + pUri.Port +
                    "\r\nRange: bytes=10-15\r\nConnection: close\r\n\r\n");
                TestRun.Check(rangeResp.StartsWith("HTTP/1.1 206") && rangeResp.Contains("bytes 10-15/36") && rangeResp.EndsWith("ABCDEF"),
                    "proxy: Range 206 分段代理内容准确");

                proxy.ClearAudioUrls();
                var afterClear = SendRaw(pUri.Port,
                    "GET " + regUri.PathAndQuery + " HTTP/1.1\r\nHost: 127.0.0.1:" + pUri.Port + "\r\nConnection: close\r\n\r\n");
                TestRun.Check(afterClear.StartsWith("HTTP/1.1 403"), "proxy: ClearAudioUrls 后旧令牌失效 403");
            }

            upRunning = false;
            try { upstream.Stop(); } catch { }
        }

        private static string SendRaw(int port, string req)
        {
            using (var client = new TcpClient("127.0.0.1", port))
            using (var s = client.GetStream())
            {
                s.ReadTimeout = 3000;
                var rb = Encoding.ASCII.GetBytes(req);
                s.Write(rb, 0, rb.Length);
                var ms = new MemoryStream();
                var buf = new byte[4096];
                int n;
                while ((n = s.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }
    }
}
