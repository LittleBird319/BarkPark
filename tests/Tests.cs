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

static partial class Tests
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

        // Keys that work in any program.
        int hm, hv;
        Check(HotkeyText.TryParse("Win+Ctrl+Alt+B", out hm, out hv) && hm == (HotkeyText.Win | HotkeyText.Control | HotkeyText.Alt) && hv == 'B', "hotkey parses");
        Check(HotkeyText.TryParse(" windows + control + down ", out hm, out hv) && hm == (HotkeyText.Win | HotkeyText.Control) && hv == 0x28, "hotkey words and spaces");
        Check(!HotkeyText.TryParse("B", out hm, out hv), "a plain key is never taken");
        Check(!HotkeyText.TryParse("Ctrl+Nonsense", out hm, out hv) && !HotkeyText.TryParse("Banana+B", out hm, out hv) && !HotkeyText.TryParse("", out hm, out hv), "bad hotkeys refused");
        Equal("Win+Ctrl+Shift+F5", HotkeyText.Make(HotkeyText.Win | HotkeyText.Control | HotkeyText.Shift, "F5"), "hotkey written");
        Equal("Windows plus Control plus Alt plus Up arrow", HotkeyText.Spoken("Win+Ctrl+Alt+Up"), "hotkey spoken");
        Equal("", HotkeyText.Spoken(""), "no key spoken");
        var seenKeys = new HashSet<string>();
        foreach (var action in HotkeyText.Actions)
        {
            // One action ("keys for any program, on or off") is left without keys until you choose some.
            if (HotkeyText.Default(action) == "") { Equal("globalkeys", action, "only one action starts with no key"); continue; }
            Check(HotkeyText.TryParse(HotkeyText.Default(action), out hm, out hv), "standard key for " + action);
            Check(seenKeys.Add(HotkeyText.Default(action)), "standard keys differ: " + action);
        }
        Check(HotkeyText.KeyNames.All(k => HotkeyText.TryParse("Ctrl+" + k, out hm, out hv)), "every listed key parses");
        var kept = new Settings { Hotkeys = new List<HotkeyChoice> { new HotkeyChoice { Action = "reply", Keys = "Win+Ctrl+Alt+Y" }, new HotkeyChoice { Action = "newpost", Keys = "" } } };
        Equal("Win+Ctrl+Alt+Y", HotkeyText.Current(kept, "reply"), "changed key kept");
        Equal("", HotkeyText.Current(kept, "newpost"), "turned off stays off");
        Equal(HotkeyText.Default("showhide"), HotkeyText.Current(kept, "showhide"), "unchanged key is standard");
        Equal(HotkeyText.Default("showhide"), HotkeyText.Current(null, "showhide"), "no settings, standard keys");
        Equal("This key is already used by Windows or another program, so it was not set: Next post. Choose other keys in Options, Choose the keys for any program.", S.KeysRefused(new[] { S.HkName("nextpost") }), "one key refused, singular");
        Check(S.KeysRefused(new[] { "a", "b" }).StartsWith("These keys"), "two keys refused, plural");

        Equal("Hi & bye\nnext\nlast", PostText.FromHtml("<p>Hi &amp; <a href=\"x\"><span>bye</span></a><br />next</p><p>last</p>"), "html");

        var now = new DateTime(2026, 1, 10, 12, 0, 0, DateTimeKind.Utc);
        Equal("1 minute ago", PostText.Age("2026-01-10T11:59:00.000Z", now), "one minute");
        Equal("2 hours ago", PostText.Age("2026-01-10T10:00:00.000Z", now), "two hours");
        Equal("1 day ago", PostText.Age("2026-01-09T11:00:00.000Z", now), "one day");
        Equal("1 item.", S.Loaded(1), "singular");
        Equal("2 items.", S.Loaded(2), "plural");

        var post = new Status
        {
            Id = "1", CreatedAt = "2026-01-10T11:00:00Z", Content = "<p>Look</p>",
            Account = new Account { Username = "sam", Acct = "sam@example.org", DisplayName = "Sam" },
            Attachments = new List<Media> { new Media { Type = "image", Description = "A dog." }, new Media { Type = "audio" } }
        };
        Equal("Sam: Look Image: A dog. Audio: no description. 1 hour ago", PostText.Line(post, now), "line with media");
        var boost = new Status { Id = "2", Account = new Account { Username = "alex" }, Reblog = post };
        Check(PostText.MediaKind(null) == null && PostText.MediaKind(new Status()) == null, "no media kind");
        var mk = new Status { Attachments = new System.Collections.Generic.List<Media> { new Media { Type = "image" }, new Media { Type = "audio" } } };
        Check(PostText.MediaKind(mk) == "audio", "audio beats picture");
        mk.Attachments.Add(new Media { Type = "gifv" });
        Check(PostText.MediaKind(mk) == "video", "video beats the rest");
        Check(PostText.MediaKind(new Status { Attachments = new System.Collections.Generic.List<Media> { new Media { Type = "image" } } }) == "picture", "picture kind");
        var linkHtml = "<p>Great point! RE: <a href=\"https://mastodon.social/@sam/123456\" rel=\"nofollow\"><span class=\"invisible\">https://</span><span>mastodon.social/@sam/123456</span></a></p>";
        var linker = new Status { Content = linkHtml, Account = new Account { DisplayName = "Jo", Acct = "jo" } };
        Check(PostText.LinkedAddress(linker) == "https://mastodon.social/@sam/123456", "finds linked post");
        Check(PostText.Full(linker, now).Contains("mastodon.social"), "address shown until the post is fetched");
        linker.Linked = new Status { Content = "<p>Original words</p>", Account = new Account { DisplayName = "Sam", Acct = "sam" } };
        var linked = PostText.Full(linker, now);
        Check(linked.Contains("Quoting Sam: Original words") && !linked.Contains("mastodon.social") && linked.Contains("Great point!"), "linked quote shows original words: " + linked);
        Check(PostText.Line(linker, now).Contains("Quoting Sam") && !PostText.Line(linker, now).Contains("RE:"), "linked quote in the list line");
        Check(PostText.LinkedAddress(new Status { Content = "<p><a class=\"u-url mention\" href=\"https://x.org/@sam/1\">@sam</a> hi <a href=\"https://example.com/page\">a page</a></p>" }) == null, "mentions and ordinary links are not quotes");
        Check(PostText.Line(boost, now).StartsWith("alex boosted Sam: Look"), "boost");
        post.SpoilerText = "spoilers";
        var hidden = PostText.Line(post, now);
        Check(hidden.Contains("Content warning: spoilers") && !hidden.Contains("Look"), "content warning hides text");
        Check(PostText.Full(post, now).Contains("Look"), "full post shows text");

        var look = new Settings();
        var from = Mastodon.Read<Status>(Encoding.UTF8.GetBytes("{\"content\":\"<p>Woof</p>\",\"application\":{\"name\":\"Bark Park\"}}"));
        Check(PostText.Line(from, DateTime.UtcNow).EndsWith(", from Bark Park"), "app in the list");
        Check(PostText.Full(from, DateTime.UtcNow).EndsWith("Posted from Bark Park"), "app in the full post");
        Check(!PostText.Line(from, DateTime.UtcNow, TimeStyle.Ago, false).Contains("Bark Park"), "app can be hidden");
        var buffer = new Timeline("home", "Home");
        Func<int, Item> item = n => new Item { Id = n.ToString(), Status = new Status { Id = n.ToString(), Account = post.Account, Content = "<p>number " + n + " cats</p>" } };
        buffer.Merge(new List<Item> { item(4), item(3) }, true);
        Equal(1, buffer.Merge(new List<Item> { item(5), item(4) }, false).Count, "no doubles");
        buffer.Merge(new List<Item> { item(2) }, true);
        var cleared = new Timeline("thread:1", "Conversation");
        cleared.Merge(new List<Item> { item(1) }, false);
        cleared.Clear();
        Equal(1, cleared.Merge(new List<Item> { item(1), item(2) }, false).Count, "cleared things stay away, new ones arrive");

        // A buffer that starts empty: the posts put away at start come back first when you load older ones,
        // so there's no gap between the new posts and the server's older ones.
        var empty = new Timeline("home", "Home");
        empty.Merge(new List<Item> { item(30), item(29), item(28) }, true);
        empty.StartEmpty();
        empty.Merge(new List<Item> { item(32), item(31) }, false);
        Equal("32,31", string.Join(",", empty.All.Select(i => i.Id)), "only new posts at first");
        Equal(3, empty.LoadOlder(null).Result.Count, "older brings back what was put away");
        Equal("32,31,30,29,28", string.Join(",", empty.All.Select(i => i.Id)), "in order, with no gap");
        Equal(0, empty.LoadOlder(null).Result.Count, "then asks the server, and here there's no more");
        empty.Clear();
        Check(!empty.RefillIfEmpty(0), "a buffer you cleared yourself stays clear");
        Equal(5, empty.LoadOlder(null).Result.Count, "cleared posts come back with older too");

        var blank = new Timeline("home", "Home");
        blank.Merge(new List<Item> { item(30), item(29) }, true);
        blank.StartEmpty();
        Check(!blank.RefillIfEmpty(1), "something new is showing, so nothing comes back by itself");
        Check(blank.RefillIfEmpty(0), "still empty when you come to it: the put-away posts show");
        Equal("30,29", string.Join(",", blank.All.Select(i => i.Id)), "all of them, in order");
        blank.Clear();
        Check(!blank.RefillIfEmpty(0), "only once");
        Equal("5,4,3,2", string.Join(",", buffer.View(look, "x").Select(i => i.Id)), "newest on top");
        look.NewestAtBottom = true;
        Equal("2,3,4,5", string.Join(",", buffer.View(look, "x").Select(i => i.Id)), "newest at bottom");

        look.Filters = new List<Filter> { new Filter { Type = (int)FilterType.Word, Value = "cat" } };
        Equal(4, buffer.View(look, "x").Count, "whole words only");
        look.Filters[0].Value = "CATS";
        Equal(0, buffer.View(look, "x").Count, "word filter");
        Equal(4, buffer.All.Count, "filtering deletes nothing");
        var one = item(9);
        Func<FilterType, string, bool> hides = (type, value) => Filters.Hidden(one,
            new Settings { Filters = new List<Filter> { new Filter { Type = (int)type, Value = Filters.Tidy(type, value) } } }, "home.example", true);
        Check(hides(FilterType.Person, "@sam@example.org"), "person");
        Check(hides(FilterType.Server, "https://example.org/"), "server");
        Check(!hides(FilterType.Server, "home.example"), "other server");
        one.Status.Tags = new List<Tag> { new Tag { Name = "dogs" } };
        Check(hides(FilterType.Hashtag, "#Dogs"), "hashtag");
        var boosted = new Item { Status = new Status { Account = post.Account, Reblog = one.Status } };
        Check(Filters.Hidden(boosted, new Settings { HideBoosts = true }, "x", true), "hide boosts");
        Check(!Filters.Hidden(boosted, new Settings { HideBoosts = true }, "x", false), "boosts kept outside timelines");
        // The filter key offers the post's hashtags and its people, never you, and says which are already hidden.
        var offer = Filters.Choices(one, "me@home.example", new List<Filter> { new Filter { Type = (int)FilterType.Hashtag, Value = "DOGS" } });
        Equal("Unhide hashtag #dogs|Hide person: Sam (@sam@example.org)", string.Join("|", offer.Select(c => c.Row)), "filter choices");
        Equal(0, Filters.Choices(one, "sam@example.org", null).Count(c => c.Filter.Type == (int)FilterType.Person), "can't filter yourself");
        var wordle = new Settings { Filters = new List<Filter> { new Filter { Type = (int)FilterType.Word, Value = Filters.Tidy(FilterType.Word, " Wordle ") } } };
        Check(Filters.Hidden(new Item { Status = new Status { Account = post.Account, Content = "<p>Wordle 1,234 3/6</p>" } }, wordle, "x", true), "word hides the game");
        Check(!Filters.Hidden(new Item { Status = new Status { Account = post.Account, Content = "<p>Good morning!</p>" } }, wordle, "x", true), "same person's other posts stay");
        one.Status.InReplyTo = "1";
        Check(Filters.Hidden(one, new Settings { HideReplies = true }, "x", true), "hide replies");

        var note = Item.Of(new Notification { Id = "n", Type = "follow", Account = post.Account, CreatedAt = DateTime.UtcNow.ToString("o") });
        Equal("Sam followed you, just now", note.Line(DateTime.UtcNow), "follow notification");
        S.Fun = true;
        Equal("Sam joined your pack, just now", note.Line(DateTime.UtcNow), "fun words");
        S.Fun = false;

        var links = new Mastodon.Page();
        Mastodon.ReadLinks("<https://x.org/a?max_id=1>; rel=\"next\", <https://x.org/a?min_id=9>; rel=\"prev\"", links);
        Equal("https://x.org/a?max_id=1|https://x.org/a?min_id=9", links.Older + "|" + links.Newer, "page links");

        System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("en-US");
        var noon = new DateTime(2026, 6, 10, 12, 0, 0, DateTimeKind.Local).ToUniversalTime();
        Func<DateTime, string> at = local => local.ToUniversalTime().ToString("o");
        var morning = at(new DateTime(2026, 6, 10, 8, 0, 0, DateTimeKind.Local));
        Equal("4 hours ago", PostText.When(morning, noon, TimeStyle.Ago), "relative");
        Equal("8:00 AM", PostText.When(morning, noon, TimeStyle.Clock), "today");
        Equal("8:00 AM, 4 hours ago", PostText.When(morning, noon, TimeStyle.Both), "both");
        Equal("June 9, 11:30 PM", PostText.When(at(new DateTime(2026, 6, 9, 23, 30, 0, DateTimeKind.Local)), noon, TimeStyle.Clock), "yesterday");
        Equal("December 31, 2025, 11:30 PM", PostText.When(at(new DateTime(2025, 12, 31, 23, 30, 0, DateTimeKind.Local)), noon, TimeStyle.Both), "last year");

        Mentions();
        Speed();
        Server().Wait();
        SignInAnswer().Wait();

        Telegram();
        Console.WriteLine(_run + " checks, " + _failed + " failed.");
        return _failed == 0 ? 0 : 1;
    }

    static string Json(int id)
    {
        return "{\"id\":\"" + id + "\",\"created_at\":\"2026-01-10T11:00:00.000Z\",\"content\":\"<p>post " + id +
               "</p>\",\"spoiler_text\":\"\",\"reblog\":null,\"media_attachments\":[],\"account\":{\"id\":\"9\",\"username\":\"sam\",\"acct\":\"sam\",\"display_name\":\"\"}}";
    }

    static void Mentions()
    {
        var people = new List<Mention> {
            new Mention { Acct = "chris", Url = "https://home.example/@chris" },
            new Mention { Acct = "pat@far.example", Url = "https://far.example/@pat" },
            new Mention { Acct = "lee@other.example", Url = "https://other.example/users/lee" } };
        Func<string, string, string> a = (url, name) => "<span class=\"h-card\"><a href=\"" + url + "\" class=\"u-url mention\">@<span>" + name + "</span></a></span>";
        var html = a("https://home.example/@chris", "chris") + " " + a("https://far.example/@pat", "pat") + " " + a("https://other.example/@lee", "lee") +
            " <a href=\"https://home.example/tags/dog\" class=\"mention hashtag\">#<span>dog</span></a>";
        Equal("@chris @pat@far.example @lee@other.example #dog", PostText.FromHtml(PostText.WholeNames(html, people)), "whole mention names");
        var post = new Status { Id = "1", Content = html, Mentions = people, Account = new Account { DisplayName = "Sam", Acct = "sam" } };
        Check(PostText.Full(post, DateTime.UtcNow).Contains("@pat@far.example"), "full post has the server");
        Check(!PostText.Line(post, DateTime.UtcNow).Contains("@far.example"), "list line stays short");
    }

    static void Speed()
    {
        // test.mp3, when there is one beside the tests: two seconds of tone.
        var mp3 = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "test.mp3");
        int stretched;
        Equal("x.mp4", MediaFiles.ForSpeed("x.mp4", 150, out stretched), "video is left to the player");
        Equal(100, stretched, "video not stretched");
        if (!File.Exists(mp3)) return;
        var faster = MediaFiles.ForSpeed(mp3, 200, out stretched);
        Equal(200, stretched, "mp3 stretched");
        int rate;
        var samples = VoiceFile.ReadWav(faster, out rate);
        Check(Math.Abs(samples.Length / (double)rate - 1.0) < 0.15, "mp3 at 2x lasts half as long");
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
                if (c.Request.HttpMethod == "DELETE") forms.Add("DELETE " + path);
                else if (c.Request.HttpMethod != "GET") forms.Add(new StreamReader(c.Request.InputStream).ReadToEnd());
                string reply = "[]";
                var me = "http://127.0.0.1:" + port;
                if (path == "/api/v1/apps") reply = "{\"client_id\":\"id\",\"client_secret\":\"secret\"}";
                else if (path == "/oauth/token") reply = "{\"access_token\":\"tok\"}";
                else if (path == "/api/v1/statuses") reply = Json(7);
                else if (path == "/api/v1/statuses/7") reply = Json(7);
                else if (path == "/api/v2/media") reply = "{\"id\":\"m1\",\"type\":\"image\",\"url\":\"https://x.org/m.png\"}";
                else if (path.Contains("min_id=1")) { reply = "[" + Json(3) + "," + Json(2) + "]"; c.Response.AddHeader("Link", "<" + me + "/api/v1/timelines/home?min_id=3>; rel=\"prev\""); }
                else if (path.Contains("min_id=3")) reply = "[" + Json(4) + "]";
                else if (path.EndsWith("home?limit=40")) { reply = "[" + Json(1) + "]"; c.Response.AddHeader("Link", "<" + me + "/api/v1/timelines/home?max_id=1>; rel=\"next\", <" + me + "/api/v1/timelines/home?min_id=1>; rel=\"prev\""); }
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
        var home = new Timeline("home", "Home");
        await home.Load(api, "9");
        Equal("post 1", PostText.FromHtml(home.All[0].Status.Content), "latest");
        await home.Load(api, "9");
        Equal("4,3,2,1", string.Join(",", home.All.Select(i => i.Id)), "newer pages stay newest first");
        Equal(0, (await home.LoadOlder(api)).Count, "older");
        await api.Publish("Hi & bye", "5", "cw", "private", new[] { "m1" }, "key");
        Equal("status=Hi%20%26%20bye&visibility=private&in_reply_to_id=5&spoiler_text=cw&media_ids[]=m1", forms.Last(), "publish");
        await api.Edit("7", "Fixed typo", "", false, new[] { "m1" });
        Equal("status=Fixed%20typo&spoiler_text=&sensitive=false&media_ids[]=m1", forms.Last(), "edit keeps attachments");
        Equal("private", Mastodon.Switched("public"), "public switches to private");
        Equal("private", Mastodon.Switched("unlisted"), "quiet public switches to private");
        Equal("public", Mastodon.Switched("private"), "private switches to public");
        Equal(null, Mastodon.Switched("direct"), "direct stays");
        await api.Publish("Q?", null, "", "public", null, "k2", false, new NewPoll { Answers = new System.Collections.Generic.List<string> { "A", "B" }, Seconds = 3600, Multiple = true });
        Equal("status=Q%3F&visibility=public&poll[options][]=A&poll[options][]=B&poll[expires_in]=3600&poll[multiple]=true", forms.Last(), "new poll");
        var now = new DateTime(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc);
        var vote = new Poll
        {
            ExpiresAt = "2026-12-09T13:00:00Z", Voted = true, VotesCount = 1, OwnVotes = new System.Collections.Generic.List<int> { 1 },
            Options = new System.Collections.Generic.List<PollOption> { new PollOption { Title = "Cats", VotesCount = 0 }, new PollOption { Title = "Dogs", VotesCount = 1 } }
        };
        Equal("Poll: Cats: 0 votes, 0 percent; Dogs: 1 vote, 100 percent (your vote). 1 vote, closes in 1 hour.", PostText.PollLine(vote, now), "poll results");
        Equal("Which pet?\n\nCats: 0 votes, 0 percent\nDogs: 1 vote, 100 percent (your vote)\n\n1 vote, closes in 1 hour.",
            PostText.PollResults(new Status { Content = "<p>Which pet?</p>" }, vote, now), "results window: question, one answer per line, totals");
        var many = new Poll
        {
            Expired = true, Multiple = true, VotesCount = 31, VotersCount = 20,
            Options = new System.Collections.Generic.List<PollOption> { new PollOption { Title = "Walks", VotesCount = 18 }, new PollOption { Title = "Naps", VotesCount = 13 } }
        };
        Equal("Poll: Walks: 18 votes, 90 percent; Naps: 13 votes, 65 percent. 31 votes from 20 people, closed.", PostText.PollLine(many, now), "pick-any poll: votes and people");
        vote.Voted = false; vote.OwnVotes = null; vote.VotesCount = 2;
        Equal("Poll: Cats; Dogs. 2 votes, closes in 1 hour.", PostText.PollLine(vote, now), "results hidden until you vote");
        Check(Mastodon.AtLeast("4.5.1+glitch", 4, 5), "4.5.1 supports quotes");
        Check(Mastodon.AtLeast("5.0.0", 4, 5), "5.0 supports quotes");
        Check(!Mastodon.AtLeast("4.4.9", 4, 5), "4.4 doesn't");
        Check(!Mastodon.AtLeast(null, 4, 5), "unknown version doesn't");
        await api.Publish("Me too", null, "", "public", null, "k3", false, null, "42");
        Equal("status=Me%20too&visibility=public&quoted_status_id=42", forms.Last(), "quote post");
        var quoted = new Status { Content = "<p>Hi</p>", Account = new Account { Id = "1", Username = "sam", Acct = "sam" }, Quote = new QuoteRef { State = "accepted", QuotedStatus = new Status { Content = "<p>Woof</p>", Account = new Account { Id = "2", Username = "pat", Acct = "pat" } } } };
        Check(PostText.Full(quoted, now, TimeStyle.Ago, false).Contains("Quoting pat: Woof"), "quote is read");
        quoted.Content = "<p class=\"quote-inline\">RE: <a href=\"https://x.org/@pat/9\"><span class=\"invisible\">https://</span><span>x.org/@pat/9</span></a></p><p>Hi</p>";
        Equal("sam: Hi Quoting pat: Woof.", PostText.Line(quoted, now, TimeStyle.Ago, false), "server quote shows the words, not the address");
        quoted.Quote.QuotedStatus.Url = "https://x.org/@pat/9";
        quoted.Content = "<p>Hi RE: <a href=\"https://x.org/@pat/9\">x.org/@pat/9</a></p>";
        Equal("sam: Hi Quoting pat: Woof.", PostText.Line(quoted, now, TimeStyle.Ago, false), "unmarked address of the quoted post");
        quoted.Quote = new QuoteRef { State = "revoked" };
        quoted.Content = "<p class=\"quote-inline\">RE: <a href=\"https://x.org/@pat/9\">x.org/@pat/9</a></p><p>Hi</p>";
        Equal("sam: Hi Quoting a post that can't be shown.", PostText.Line(quoted, now, TimeStyle.Ago, false), "quote that was taken back");
        Check(PostText.LinkedAddress(quoted) == null, "a taken-back quote is not fetched another way");
        quoted.Quote = null;
        Equal("sam: Hi Quoting a post that couldn't be loaded.", PostText.Line(quoted, now, TimeStyle.Ago, false), "quote not fetched");
        var liam = new Status { Content = "<p>Original</p>", Account = new Account { Id = "4", Username = "liam", Acct = "liam", DisplayName = "Liam" } };
        var josh = new Status { Content = "<p>Josh says</p>", Account = new Account { Id = "3", Username = "josh", Acct = "josh", DisplayName = "Josh" }, Quote = new QuoteRef { State = "accepted", QuotedStatusId = "77" } };
        var jodie = new Status { Content = "<p>Jodie says</p>", Account = new Account { Id = "5", Username = "jodie", Acct = "jodie", DisplayName = "Jodie" }, Quote = new QuoteRef { State = "accepted", QuotedStatus = josh } };
        Equal("Jodie: Jodie says Quoting Josh: Josh says. Josh was quoting a post that couldn't be loaded.", PostText.Line(jodie, now, TimeStyle.Ago, false), "inner quote not fetched yet");
        josh.Quote.QuotedStatus = liam;
        Equal("Jodie: Jodie says Quoting Josh: Josh says. Josh was quoting Liam: Original.", PostText.Line(jodie, now, TimeStyle.Ago, false), "quote of a quote shows both");
        Check(PostText.Full(jodie, now, TimeStyle.Ago, false).Contains("Josh was quoting Liam: Original"), "full post shows both quotes");
        Check(PostText.LinkedAddress(new Status { Content = "<p><a href=\"https://bsky.app/profile/pat.bsky.social/post/3kabc\">x</a></p>" }) != null, "Bluesky post address");

        var party = "\uD83C\uDF89";
        var happy = new Status { Content = "<p>Yay " + party + " :blobdog: it's 10:30 \u2764\uFE0F!</p>", Emojis = new System.Collections.Generic.List<CustomEmoji> { new CustomEmoji { Shortcode = "blobdog" } },
            Account = new Account { Username = "pat", DisplayName = "Pat " + party } };
        Check(PostText.Line(happy, now, TimeStyle.Ago, false).Contains(party), "emojis stay unless asked");
        Emoji.Hide = true;
        Equal("Pat: Yay it's 10:30!", PostText.Line(happy, now, TimeStyle.Ago, false), "emojis removed from words and name");
        happy.Content = "<p>" + party + "</p>";
        happy.Account.DisplayName = party;
        Equal("pat: (only emojis)", PostText.Line(happy, now, TimeStyle.Ago, false), "only emojis, name of only emojis");
        Emoji.Hide = false;

        Equal(".mp3", MediaFiles.Extension(".exe", "audio"), "a program ending is never used");
        Equal(".mp4", MediaFiles.Extension(".scr", "video"), "video ending");
        Equal(".ogg", MediaFiles.Extension(".OGG", "audio"), "real ending kept");
        Check(!MediaFiles.SafeName("..\\..\\bad:name\u202Egpj.exe").Contains("\\") && !MediaFiles.SafeName("a\u202Eb").Contains("\u202E"), "safe file name");

        // A voice message is Opus in an Ogg file: make one and turn it into a .wav.
        var voice = Path.GetTempFileName() + ".ogg";
        using (var to = File.Create(voice))
        {
            var ogg = new Concentus.Oggfile.OpusOggWriteStream(Concentus.OpusCodecFactory.CreateEncoder(48000, 1, Concentus.Enums.OpusApplication.OPUS_APPLICATION_VOIP), to);
            var tone = new short[48000];
            for (int i = 0; i < tone.Length; i++) tone[i] = (short)(8000 * Math.Sin(i * 0.06));
            ogg.WriteSamples(tone, 0, tone.Length);
            ogg.Finish();
        }
        var wav = MediaFiles.Playback(voice);
        Check(wav.EndsWith(".wav") && new FileInfo(wav).Length > 90000, "voice message becomes a wav of about a second");
        File.Delete(voice); File.Delete(wav);
        await api.Delete("7");
        Equal("DELETE /api/v1/statuses/7", forms.Last(), "delete");
        var file = Path.GetTempFileName() + ".png";
        File.WriteAllText(file, "x");
        Equal("m1", await api.Upload(file, "a dog"), "upload");
        Check(forms.Last().Contains("a dog") && forms.Last().Contains("image/png"), "upload form");
        try { await api.Get("https://elsewhere.example/steal"); Check(false, "token kept home"); }
        catch (MastodonException) { Check(true, "token kept home"); }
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
