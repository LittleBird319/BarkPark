// Bark Park - talking to a Mastodon server.

using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace BarkPark
{
    public class MastodonException : Exception
    {
        public readonly int Code;
        public MastodonException(string message, int code) : base(message) { Code = code; }
    }

    public partial class Mastodon
    {
        public const string Scopes = "read write follow";
        readonly HttpClient _http;
        public readonly string BaseUrl;

        public Mastodon(string baseUrl, string token)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            BaseUrl = baseUrl.TrimEnd('/');
            _token = token;
            _http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
            _http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "BarkPark/" + Version);
            if (!string.IsNullOrEmpty(token))
                _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        public const string Version = "3.15";

        /// <summary>
        /// Accepts "mastodon.social", "https://mastodon.social/@name" or "@name@mastodon.social".
        /// Returns the https address of the server, or null if it isn't one.
        /// </summary>
        public static string ServerAddress(string typed)
        {
            var t = (typed ?? "").Trim();
            if (t.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) t = t.Substring(7);
            if (t.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) t = t.Substring(8);
            int slash = t.IndexOf('/');
            if (slash >= 0) t = t.Substring(0, slash);
            int at = t.LastIndexOf('@');
            if (at >= 0) t = t.Substring(at + 1);
            t = t.TrimEnd('.').ToLowerInvariant();
            if (!Regex.IsMatch(t, @"^[\p{L}\p{N}-]+(\.[\p{L}\p{N}-]+)+(:\d+)?$")) return null;
            return "https://" + t;
        }

        public static T Read<T>(byte[] json)
        {
            try
            {
                using (var m = new MemoryStream(json))
                    return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(m);
            }
            catch (System.Runtime.Serialization.SerializationException) { throw new MastodonException(S.Unreadable, 0); }
        }

        /// <summary>One answer, with the addresses of the older and newer pages if the server gave them.</summary>
        public class Page
        {
            public byte[] Body;
            public string Older, Newer;
        }

        async Task<Page> Request(HttpMethod method, string address, HttpContent content, string idempotency)
        {
            // The sign-in token is only ever sent to your own server.
            if (address.StartsWith("/")) address = BaseUrl + address;
            else if (!address.StartsWith(BaseUrl + "/", StringComparison.OrdinalIgnoreCase)) throw new MastodonException(S.Unreadable, 0);
            var request = new HttpRequestMessage(method, address);
            if (content != null) request.Content = content;
            if (idempotency != null) request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotency);
            HttpResponseMessage reply;
            try { reply = await _http.SendAsync(request).ConfigureAwait(false); }
            catch (TaskCanceledException) { throw new MastodonException(S.NoAnswer, 0); }
            catch (HttpRequestException ex)
            {
                var inner = ex.InnerException == null ? ex.Message : ex.InnerException.Message;
                throw new MastodonException(inner, 0);
            }
            using (reply)
            {
                int code = (int)reply.StatusCode;
                if (code == 401) throw new MastodonException(S.SessionEnded, code);
                if (code == 429) throw new MastodonException(S.TooMany, code);
                var body = await reply.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                if (code < 200 || code > 299) throw new MastodonException(S.ServerSaid(code) + Reason(body), code);
                var page = new Page { Body = body };
                IEnumerable<string> links;
                if (reply.Headers.TryGetValues("Link", out links)) ReadLinks(string.Join(",", links), page);
                if (code == 206) page.Older = "processing";
                return page;
            }
        }

        [System.Runtime.Serialization.DataContract]
        class Problem { [System.Runtime.Serialization.DataMember(Name = "error")] public string Error = null; }

        static string Reason(byte[] body)
        {
            try { var p = Read<Problem>(body); return string.IsNullOrEmpty(p.Error) ? "" : " " + p.Error; }
            catch (Exception) { return ""; }
        }

        public static void ReadLinks(string header, Page page)
        {
            foreach (Match m in Regex.Matches(header, @"<([^>]*)>;\s*rel=""(next|prev)"""))
            {
                if (m.Groups[2].Value == "next") page.Older = m.Groups[1].Value;
                else page.Newer = m.Groups[1].Value;
            }
        }

        static HttpContent Form(Dictionary<string, string> form) { return new FormUrlEncodedContent(form); }

        public Task<Page> Get(string address) { return Request(HttpMethod.Get, address, null, null); }

        /// <summary>Finds the post at a web address (also on other servers), or null.</summary>
        public async Task<Status> Resolve(string url)
        {
            var found = await Get<SearchResult>("/api/v2/search?q=" + Uri.EscapeDataString(url) + "&resolve=true&type=statuses&limit=1").ConfigureAwait(false);
            return found == null || found.Statuses == null ? null : found.Statuses.FirstOrDefault();
        }

        /// <summary>One post by its number, or null when it can't be had.</summary>
        public async Task<Status> GetStatus(string id)
        {
            try { return await Get<Status>("/api/v1/statuses/" + Uri.EscapeDataString(id)).ConfigureAwait(false); }
            catch (Exception) { return null; }
        }

        public async Task<T> Get<T>(string path) { return Read<T>((await Get(path).ConfigureAwait(false)).Body); }

        public async Task<byte[]> Post(string path, Dictionary<string, string> form = null)
        {
            return (await Request(HttpMethod.Post, path, form == null ? null : Form(form), null).ConfigureAwait(false)).Body;
        }

        public async Task<byte[]> Send(HttpMethod method, string path, Dictionary<string, string> form)
        {
            return (await Request(method, path, form == null ? null : Form(form), null).ConfigureAwait(false)).Body;
        }

        /// <summary>A new post or reply. The same key twice never posts twice.</summary>
        public async Task<Status> Publish(string text, string replyTo, string warning, string visibility, IList<string> mediaIds, string key, bool sensitive = false, NewPoll poll = null, string quoteId = null)
        {
            var parts = new List<string> { "status=" + Escape(text), "visibility=" + Escape(visibility) };
            if (!string.IsNullOrEmpty(replyTo)) parts.Add("in_reply_to_id=" + Escape(replyTo));
            if (!string.IsNullOrEmpty(warning)) parts.Add("spoiler_text=" + Escape(warning));
            if (sensitive) parts.Add("sensitive=true");
            if (!string.IsNullOrEmpty(quoteId)) parts.Add("quoted_status_id=" + Escape(quoteId));
            if (poll != null)
            {
                foreach (var answer in poll.Answers) parts.Add("poll[options][]=" + Escape(answer));
                parts.Add("poll[expires_in]=" + poll.Seconds);
                if (poll.Multiple) parts.Add("poll[multiple]=true");
            }
            if (mediaIds != null) foreach (var id in mediaIds) parts.Add("media_ids[]=" + Escape(id));
            var body = new StringContent(string.Join("&", parts), Encoding.UTF8, "application/x-www-form-urlencoded");
            return Read<Status>((await Request(HttpMethod.Post, "/api/v1/statuses", body, key).ConfigureAwait(false)).Body);
        }

        /// <summary>
        /// Changes one of your posts. Every attachment to keep must be listed, or the server drops it.
        /// Who can see a post can't be changed.
        /// </summary>
        public async Task<Status> Edit(string id, string text, string warning, bool sensitive, IList<string> mediaIds)
        {
            var parts = new List<string> { "status=" + Escape(text), "spoiler_text=" + Escape(warning ?? ""), "sensitive=" + (sensitive ? "true" : "false") };
            if (mediaIds != null) foreach (var m in mediaIds) parts.Add("media_ids[]=" + Escape(m));
            var body = new StringContent(string.Join("&", parts), Encoding.UTF8, "application/x-www-form-urlencoded");
            return Read<Status>((await Request(HttpMethod.Put, "/api/v1/statuses/" + Uri.EscapeDataString(id), body, null).ConfigureAwait(false)).Body);
        }

        /// <summary>Public and quiet public switch to followers only, and back. Direct messages don't switch (null).</summary>
        public static string Switched(string visibility)
        {
            return visibility == "direct" ? null : visibility == "private" ? "public" : "private";
        }

        public async Task<Poll> Vote(string pollId, IList<int> choices)
        {
            var body = new StringContent(string.Join("&", choices.Select(c => "choices[]=" + c)), Encoding.UTF8, "application/x-www-form-urlencoded");
            return Read<Poll>((await Request(HttpMethod.Post, "/api/v1/polls/" + Uri.EscapeDataString(pollId) + "/votes", body, null).ConfigureAwait(false)).Body);
        }

        public Task Delete(string id) { return Request(HttpMethod.Delete, "/api/v1/statuses/" + Uri.EscapeDataString(id), null, null); }

        // Uri.EscapeDataString has a length limit, so long text is escaped in pieces.
        static string Escape(string s)
        {
            var b = new StringBuilder();
            for (int i = 0; i < s.Length; )
            {
                int n = Math.Min(1000, s.Length - i);
                if (char.IsHighSurrogate(s[i + n - 1]) && i + n < s.Length) n++;
                b.Append(Uri.EscapeDataString(s.Substring(i, n)));
                i += n;
            }
            return b.ToString();
        }

        /// <summary>Uploads a picture, sound or video and waits until the server has it ready.</summary>
        public async Task<string> Upload(string file, string description)
        {
            using (var form = new MultipartFormDataContent())
            using (var stream = File.OpenRead(file))
            {
                var part = new StreamContent(stream);
                part.Headers.ContentType = new MediaTypeHeaderValue(MimeType(file));
                form.Add(part, "\"file\"", "\"upload" + Path.GetExtension(file).ToLowerInvariant() + "\"");
                if (!string.IsNullOrEmpty(description)) form.Add(new StringContent(description, Encoding.UTF8), "\"description\"");
                var media = Read<Media>((await Request(HttpMethod.Post, "/api/v2/media", form, null).ConfigureAwait(false)).Body);
                // Sound and video are processed after upload: no address yet means not ready.
                for (int i = 0; i < 120 && string.IsNullOrEmpty(media.Url); i++)
                {
                    await Task.Delay(1000).ConfigureAwait(false);
                    var page = await Get("/api/v1/media/" + media.Id).ConfigureAwait(false);
                    if (page.Older != "processing") break;
                }
                return media.Id;
            }
        }

        public static string MimeType(string file)
        {
            switch (Path.GetExtension(file).ToLowerInvariant())
            {
                case ".jpg": case ".jpeg": return "image/jpeg";
                case ".png": return "image/png";
                case ".gif": return "image/gif";
                case ".webp": return "image/webp";
                case ".mp3": return "audio/mpeg";
                case ".wav": return "audio/wav";
                case ".ogg": case ".opus": return "audio/ogg";
                case ".m4a": return "audio/mp4";
                case ".flac": return "audio/flac";
                case ".mp4": case ".m4v": return "video/mp4";
                case ".mov": return "video/quicktime";
                case ".webm": return "video/webm";
                default: return "application/octet-stream";
            }
        }

        public async Task<AppRegistration> RegisterApp(string redirect)
        {
            var form = new Dictionary<string, string> { { "client_name", S.AppName }, { "redirect_uris", redirect }, { "scopes", Scopes } };
            var app = Read<AppRegistration>(await Send(HttpMethod.Post, "/api/v1/apps", form).ConfigureAwait(false));
            if (string.IsNullOrEmpty(app.ClientId)) throw new MastodonException(S.Unreadable, 0);
            return app;
        }

        public static string RandomCode()
        {
            var bytes = new byte[32];
            using (var r = new RNGCryptoServiceProvider()) r.GetBytes(bytes);
            return Base64Url(bytes);
        }

        static string Base64Url(byte[] b) { return Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_'); }

        public static string Challenge(string verifier)
        {
            using (var sha = SHA256.Create()) return Base64Url(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
        }

        public string AuthorizeUrl(AppRegistration app, string redirect, string state, string verifier)
        {
            return BaseUrl + "/oauth/authorize?response_type=code" +
                "&client_id=" + Uri.EscapeDataString(app.ClientId) +
                "&redirect_uri=" + Uri.EscapeDataString(redirect) +
                "&scope=" + Uri.EscapeDataString(Scopes) +
                "&state=" + Uri.EscapeDataString(state) +
                "&code_challenge=" + Challenge(verifier) + "&code_challenge_method=S256";
        }

        public async Task<string> GetToken(AppRegistration app, string redirect, string code, string verifier)
        {
            var form = new Dictionary<string, string>
            {
                { "grant_type", "authorization_code" }, { "code", code }, { "redirect_uri", redirect },
                { "client_id", app.ClientId }, { "client_secret", app.ClientSecret }, { "code_verifier", verifier }
            };
            var token = Read<Token>(await Send(HttpMethod.Post, "/oauth/token", form).ConfigureAwait(false));
            if (string.IsNullOrEmpty(token.AccessToken)) throw new MastodonException(S.Unreadable, 0);
            return token.AccessToken;
        }

        public Task Revoke(SignIn s)
        {
            return Send(HttpMethod.Post, "/oauth/revoke", new Dictionary<string, string>
                { { "client_id", s.ClientId }, { "client_secret", s.ClientSecret }, { "token", s.AccessToken } });
        }

        /// <summary>True when a server's version number is at least major.minor (so "4.5.1+glitch" is at least 4.5).</summary>
        public static bool AtLeast(string version, int major, int minor)
        {
            var m = Regex.Match(version ?? "", @"^(\d+)\.(\d+)");
            if (!m.Success) return false;
            int a = int.Parse(m.Groups[1].Value), b = int.Parse(m.Groups[2].Value);
            return a > major || (a == major && b >= minor);
        }

        /// <summary>Changes your name, bio, fields, whether followers must be approved, and optionally the pictures.</summary>
        public async Task<Account> UpdateProfile(string name, string bio, bool locked, IList<ProfileField> fields, string avatar, string header)
        {
            using (var form = new MultipartFormDataContent())
            {
                Action<string, string> text = (k, v) => form.Add(new StringContent(v ?? "", Encoding.UTF8), "\"" + k + "\"");
                text("display_name", name);
                text("note", bio);
                text("locked", locked ? "true" : "false");
                for (int i = 0; i < 4; i++)
                {
                    var f = i < fields.Count ? fields[i] : new ProfileField();
                    text("fields_attributes[" + i + "][name]", f.Name);
                    text("fields_attributes[" + i + "][value]", f.Value);
                }
                var streams = new List<FileStream>();
                try
                {
                    foreach (var pair in new[] { new[] { "avatar", avatar }, new[] { "header", header } })
                    {
                        if (string.IsNullOrEmpty(pair[1])) continue;
                        var s = File.OpenRead(pair[1]);
                        streams.Add(s);
                        var part = new StreamContent(s);
                        part.Headers.ContentType = new MediaTypeHeaderValue(MimeType(pair[1]));
                        form.Add(part, "\"" + pair[0] + "\"", "\"" + pair[0] + Path.GetExtension(pair[1]).ToLowerInvariant() + "\"");
                    }
                    return Read<Account>((await Request(new HttpMethod("PATCH"), "/api/v1/accounts/update_credentials", form, null).ConfigureAwait(false)).Body);
                }
                finally { foreach (var s in streams) s.Dispose(); }
            }
        }

        public Task<Account> Me() { return Get<Account>("/api/v1/accounts/verify_credentials"); }
    }
}
