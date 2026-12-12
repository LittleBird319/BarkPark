// Bark Park - Mastodon's streaming connection: the server says "something new" the moment it happens.

using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace BarkPark
{
    public partial class Mastodon
    {
        string _token;

        /// <summary>
        /// Keeps a connection to the server's "user" stream open, and calls onEvent with the kind of event
        /// ("update", "notification", "conversation", "status.update") as each one arrives. It reconnects by itself,
        /// and returns only when cancelled. The server sends a small beat every 15 seconds, so a silent line means it dropped.
        /// </summary>
        public async Task Stream(Action<string> onEvent, CancellationToken cancel)
        {
            int wait = 3;
            while (!cancel.IsCancellationRequested)
            {
                bool gotSomething = false;
                try
                {
                    using (var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan })
                    {
                        http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "BarkPark/" + Version);
                        if (!string.IsNullOrEmpty(_token)) http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _token);
                        using (var request = new HttpRequestMessage(HttpMethod.Get, BaseUrl + "/api/v1/streaming/user"))
                        using (var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancel))
                        {
                            if (!response.IsSuccessStatusCode)
                            {
                                // Not allowed or not offered by this server: stay quiet and let the minute check do the work.
                                int code = (int)response.StatusCode;
                                if (code == 401 || code == 403 || code == 404 || code == 410) { await Task.Delay(TimeSpan.FromMinutes(10), cancel); continue; }
                                throw new IOException("stream " + code);
                            }
                            using (var body = await response.Content.ReadAsStreamAsync())
                            using (var reader = new StreamReader(body))
                            {
                                string kind = null;
                                while (!cancel.IsCancellationRequested)
                                {
                                    var read = reader.ReadLineAsync();
                                    var done = await Task.WhenAny(read, Task.Delay(TimeSpan.FromSeconds(60), cancel));
                                    if (done != read) break;                  // nothing for a minute, not even a beat: connect again
                                    var line = await read;
                                    if (line == null) break;
                                    gotSomething = true;
                                    if (line.StartsWith("event:")) kind = line.Substring(6).Trim();
                                    else if (line.Length == 0) { if (kind != null && kind != "delete") onEvent(kind); kind = null; }
                                }
                            }
                        }
                    }
                }
                catch (OperationCanceledException) { return; }
                catch (Exception) { }
                if (cancel.IsCancellationRequested) return;
                wait = gotSomething ? 3 : Math.Min(wait * 2, 120);
                try { await Task.Delay(TimeSpan.FromSeconds(wait), cancel); } catch (OperationCanceledException) { return; }
            }
        }
    }
}
