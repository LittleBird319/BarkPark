// Bark Park - receiving the answer from the web browser after sign-in.
// It listens only on this computer (127.0.0.1), and only while signing in.

using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BarkPark
{
    public class BrowserAnswer : IDisposable
    {
        readonly TcpListener _listener;
        public readonly string Redirect;

        public BrowserAnswer()
        {
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            Redirect = "http://127.0.0.1:" + ((IPEndPoint)_listener.LocalEndpoint).Port + "/signed-in";
        }

        public static Dictionary<string, string> Query(string requestLine)
        {
            var result = new Dictionary<string, string>();
            var parts = (requestLine ?? "").Split(' ');
            if (parts.Length < 2 || !parts[1].StartsWith("/signed-in?")) return result;
            foreach (var pair in parts[1].Substring("/signed-in?".Length).Split('&'))
            {
                int eq = pair.IndexOf('=');
                if (eq > 0) result[pair.Substring(0, eq)] = Uri.UnescapeDataString(pair.Substring(eq + 1).Replace('+', ' '));
            }
            return result;
        }

        /// <summary>
        /// Waits for the browser. Returns the sign-in code, or null if the server refused.
        /// Anything that doesn't carry the right state value is ignored. Cancelling throws.
        /// </summary>
        public async Task<string> Wait(string state, CancellationToken cancel)
        {
            using (cancel.Register(() => _listener.Stop()))
            {
                while (true)
                {
                    TcpClient client;
                    try { client = await _listener.AcceptTcpClientAsync().ConfigureAwait(false); }
                    catch (Exception) { cancel.ThrowIfCancellationRequested(); throw; }
                    // Browsers sometimes open a spare connection and send nothing, so each one is handled on its own.
                    var reading = Handle(client, state);
                    var first = await Task.WhenAny(reading, Task.Delay(3000, cancel)).ConfigureAwait(false);
                    cancel.ThrowIfCancellationRequested();
                    if (first != reading) { client.Close(); continue; }
                    var query = reading.Result;
                    if (query == null) continue;
                    string code;
                    return query.TryGetValue("code", out code) ? code : null;
                }
            }
        }

        static async Task<Dictionary<string, string>> Handle(TcpClient client, string state)
        {
            try
            {
                using (client)
                {
                    var stream = client.GetStream();
                    var reader = new StreamReader(stream, Encoding.ASCII);
                    var requestLine = await reader.ReadLineAsync().ConfigureAwait(false);
                    string line;
                    while (!string.IsNullOrEmpty(line = await reader.ReadLineAsync().ConfigureAwait(false))) { }
                    var query = Query(requestLine);
                    string got;
                    bool ours = query.TryGetValue("state", out got) && got == state;
                    var page = ours
                        ? "<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\"><title>" + S.BrowserDoneTitle +
                          "</title></head><body><h1>" + S.BrowserDone + "</h1></body></html>"
                        : "";
                    var body = Encoding.UTF8.GetBytes(page);
                    var head = Encoding.ASCII.GetBytes("HTTP/1.1 " + (ours ? "200 OK" : "404 Not Found") +
                        "\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n");
                    await stream.WriteAsync(head, 0, head.Length).ConfigureAwait(false);
                    await stream.WriteAsync(body, 0, body.Length).ConfigureAwait(false);
                    return ours ? query : null;
                }
            }
            catch (Exception) { return null; }
        }

        public void Dispose() { _listener.Stop(); }
    }
}
