// Bark Park - talking to a Mastodon server.

using System;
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

    public class Mastodon
    {
        public const string Scopes = "read write follow";
        const int PageSize = 40;
        const int MostPages = 5;

        readonly HttpClient _http;
        public readonly string BaseUrl;

        public Mastodon(string baseUrl, string token)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            BaseUrl = baseUrl.TrimEnd('/');
            _http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            _http.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "BarkPark/" + Version);
            if (!string.IsNullOrEmpty(token))
                _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        public const string Version = "0.2";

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

        static T Read<T>(byte[] json)
        {
            try
            {
                using (var m = new MemoryStream(json))
                    return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(m);
            }
            catch (System.Runtime.Serialization.SerializationException) { throw new MastodonException(S.Unreadable, 0); }
        }

        async Task<byte[]> Send(HttpMethod method, string path, Dictionary<string, string> form)
        {
            var request = new HttpRequestMessage(method, BaseUrl + path);
            if (form != null) request.Content = new FormUrlEncodedContent(form);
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
                if (code < 200 || code > 299) throw new MastodonException(S.ServerSaid(code), code);
                return await reply.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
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
            using (var r = RandomNumberGenerator.Create()) r.GetBytes(bytes);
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

        public async Task<Account> Me()
        {
            return Read<Account>(await Send(HttpMethod.Get, "/api/v1/accounts/verify_credentials", null).ConfigureAwait(false));
        }

        async Task<List<Status>> Home(string extra)
        {
            return Read<List<Status>>(await Send(HttpMethod.Get, "/api/v1/timelines/home?limit=" + PageSize + extra, null).ConfigureAwait(false));
        }

        /// <summary>The newest posts, newest first.</summary>
        public Task<List<Status>> Latest() { return Home(""); }

        /// <summary>Posts older than the given one, newest first.</summary>
        public Task<List<Status>> Older(string oldestId) { return Home("&max_id=" + Uri.EscapeDataString(oldestId)); }

        /// <summary>Posts newer than the given one, newest first, a page at a time so none are skipped.</summary>
        public async Task<List<Status>> Newer(string newestId)
        {
            var all = new List<Status>();
            for (int i = 0; i < MostPages; i++)
            {
                var page = await Home("&min_id=" + Uri.EscapeDataString(newestId)).ConfigureAwait(false);
                if (page.Count == 0) break;
                all.InsertRange(0, page);
                newestId = page[0].Id;
            }
            return all;
        }
    }
}
