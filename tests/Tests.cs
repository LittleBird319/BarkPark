// Tests for the parts of Bark Park that don't need a window. A pretend Mastodon server runs on this computer.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BarkPark;

static class Tests
{
    static int _failed, _run;

    static void Check(bool ok, string what)
    {
        _run++;
        if (!ok) { _failed++; Console.WriteLine("FAILED: " + what); }
    }

    static void Equal(object expected, object got, string what)
    {
        Check(Equals(expected, got), what + " | expected [" + expected + "] got [" + got + "]");
    }

    static int Main()
    {
        Equal("https://mastodon.social", Mastodon.ServerAddress(" Mastodon.Social "), "plain server");
        Equal("https://mastodon.social", Mastodon.ServerAddress("@name@mastodon.social"), "full address");
        Equal("https://mastodon.social", Mastodon.ServerAddress("http://mastodon.social/@name"), "web address");
        Equal(null, Mastodon.ServerAddress("mastodon"), "no dot");
        Equal(null, Mastodon.ServerAddress(""), "empty");

        Equal("Hi & bye\nnext\nlast", PostText.FromHtml("<p>Hi &amp; <a href=\"x\"><span>bye</span></a><br />next</p><p>last</p>"), "html");

        var now = new DateTime(2026, 1, 10, 12, 0, 0, DateTimeKind.Utc);
        Equal("1 minute ago", PostText.Age("2026-01-10T11:59:00.000Z", now), "one minute");
        Equal("2 hours ago", PostText.Age("2026-01-10T10:00:00.000Z", now), "two hours");
        Equal("1 day ago", PostText.Age("2026-01-09T11:00:00.000Z", now), "one day");
        Equal("1 new post.", S.NewPosts(1), "singular");
        Equal("2 new posts.", S.NewPosts(2), "plural");

        var post = new Status
        {
            Id = "1", CreatedAt = "2026-01-10T11:00:00Z", Content = "<p>Look</p>",
            Account = new Account { Username = "sam", Acct = "sam@example.org", DisplayName = "Sam" },
            Attachments = new List<Media> { new Media { Type = "image", Description = "A dog." }, new Media { Type = "audio" } }
        };
        Equal("Sam: Look Image: A dog. Audio: no description. 1 hour ago", PostText.Line(post, now), "line with media");
        var boost = new Status { Id = "2", Account = new Account { Username = "alex" }, Reblog = post };
        Check(PostText.Line(boost, now).StartsWith("alex boosted Sam: Look"), "boost");
        post.SpoilerText = "spoilers";
        var hidden = PostText.Line(post, now);
        Check(hidden.Contains("Content warning: spoilers") && !hidden.Contains("Look"), "content warning hides text");
        Check(PostText.Full(post, now).Contains("Look"), "full post shows text");

        foreach (bool bottom in new[] { false, true })
        {
            var list = new List<object>();
            Order.Add(list, new[] { 4, 3 }, false, bottom);
            Order.Add(list, new[] { 6, 5 }, false, bottom);
            Order.Add(list, new[] { 2, 1 }, true, bottom);
            Equal(bottom ? "1,2,3,4,5,6" : "6,5,4,3,2,1", string.Join(",", list), "order, bottom=" + bottom);
            Equal(6, list[Order.Newest(list.Count, bottom)], "newest");
            Equal(1, list[Order.Oldest(list.Count, bottom)], "oldest");
        }

        System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("en-US");
        var noon = new DateTime(2026, 6, 10, 12, 0, 0, DateTimeKind.Local).ToUniversalTime();
        Func<DateTime, string> at = local => local.ToUniversalTime().ToString("o");
        var morning = at(new DateTime(2026, 6, 10, 8, 0, 0, DateTimeKind.Local));
        Equal("4 hours ago", PostText.When(morning, noon, TimeStyle.Ago), "relative");
        Equal("8:00 AM", PostText.When(morning, noon, TimeStyle.Clock), "today");
        Equal("8:00 AM, 4 hours ago", PostText.When(morning, noon, TimeStyle.Both), "both");
        Equal("June 9, 11:30 PM", PostText.When(at(new DateTime(2026, 6, 9, 23, 30, 0, DateTimeKind.Local)), noon, TimeStyle.Clock), "yesterday");
        Equal("December 31, 2025, 11:30 PM", PostText.When(at(new DateTime(2025, 12, 31, 23, 30, 0, DateTimeKind.Local)), noon, TimeStyle.Both), "last year");

        Server().Wait();
        SignInAnswer().Wait();

        Console.WriteLine(_run + " checks, " + _failed + " failed.");
        return _failed == 0 ? 0 : 1;
    }

    static string Json(int id)
    {
        return "{\"id\":\"" + id + "\",\"created_at\":\"2026-01-10T11:00:00.000Z\",\"content\":\"<p>post " + id +
               "</p>\",\"spoiler_text\":\"\",\"reblog\":null,\"media_attachments\":[],\"account\":{\"id\":\"9\",\"username\":\"sam\",\"acct\":\"sam\",\"display_name\":\"\"}}";
    }

    static async Task Server()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        int port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        var server = new HttpListener();
        server.Prefixes.Add("http://127.0.0.1:" + port + "/");
        server.Start();
        var forms = new List<string>();
        var loop = Task.Run(async () =>
        {
            while (server.IsListening)
            {
                HttpListenerContext c;
                try { c = await server.GetContextAsync(); } catch (Exception) { return; }
                var path = c.Request.Url.PathAndQuery;
                if (c.Request.HttpMethod == "POST") forms.Add(new StreamReader(c.Request.InputStream).ReadToEnd());
                string reply = "[]";
                if (path == "/api/v1/apps") reply = "{\"client_id\":\"id\",\"client_secret\":\"secret\"}";
                else if (path == "/oauth/token") reply = "{\"access_token\":\"tok\"}";
                else if (path.Contains("min_id=1")) reply = "[" + Json(3) + "," + Json(2) + "]";
                else if (path.Contains("min_id=3")) reply = "[" + Json(4) + "]";
                else if (path.EndsWith("home?limit=40")) reply = "[" + Json(1) + "]";
                if (path.Contains("verify_credentials")) { c.Response.StatusCode = 401; reply = "{}"; }
                var bytes = Encoding.UTF8.GetBytes(reply);
                c.Response.OutputStream.Write(bytes, 0, bytes.Length);
                c.Response.Close();
            }
        });

        var api = new Mastodon("http://127.0.0.1:" + port, "tok");
        var app = await api.RegisterApp("http://127.0.0.1:1/signed-in");
        Equal("id", app.ClientId, "register app");
        Equal("tok", await api.GetToken(app, "r", "code", "verifier"), "token");
        Check(forms.Last().Contains("code_verifier=verifier") && forms.Last().Contains("grant_type=authorization_code"), "token form");
        var latest = await api.Latest();
        Equal("post 1", PostText.FromHtml(latest[0].Content), "latest");
        Equal("4,3,2", string.Join(",", (await api.Newer("1")).Select(s => s.Id)), "newer pages stay newest first");
        Equal(0, (await api.Older("1")).Count, "older");
        try { await api.Me(); Check(false, "401 should throw"); }
        catch (MastodonException ex) { Equal(401, ex.Code, "401"); }
        server.Stop();
    }

    static async Task SignInAnswer()
    {
        using (var answer = new BrowserAnswer())
        {
            var waiting = answer.Wait("right", CancellationToken.None);
            var uri = new Uri(answer.Redirect);
            using (var spare = new TcpClient("127.0.0.1", uri.Port))
            {
                var web = new System.Net.Http.HttpClient();
                var wrong = await web.GetAsync(answer.Redirect + "?code=bad&state=wrong");
                Equal(404, (int)wrong.StatusCode, "wrong state ignored");
                var page = await web.GetStringAsync(answer.Redirect + "?code=good&state=right");
                Check(page.Contains("go back to Bark Park"), "browser page");
                Equal("good", await waiting, "code received");
            }
        }
        using (var answer = new BrowserAnswer())
        {
            var stop = new CancellationTokenSource();
            var waiting = answer.Wait("x", stop.Token);
            stop.Cancel();
            try { await waiting; Check(false, "cancel should throw"); }
            catch (OperationCanceledException) { Check(true, "cancel"); }
        }
    }
}
