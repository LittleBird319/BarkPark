// Bark Park - a buffer: one list of things from your server, and how to get more of it.
// Keys look like "home", "tag:dogs", "list:5", "followers:123" or "search:statuses:puppies".

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BarkPark
{
    public class Timeline
    {
        const int MostPages = 5;

        public readonly string Key, Kind, Argument;
        string _title;
        /// <summary>The title as shown and spoken; RawTitle keeps any emojis, for saving.</summary>
        public string Title { get { return Emoji.Clean(_title); } set { _title = value; } }
        public string RawTitle { get { return _title; } }
        /// <summary>Everything fetched, newest first, before filters.</summary>
        public readonly List<Item> All = new List<Item>();
        public bool Loaded, Busy;
        /// <summary>True once this run has applied "start empty".</summary>
        public bool StartChecked;
        /// <summary>
        /// Telegram chats: where unread messages started when you last came to them (the newest one you'd read),
        /// and how many there were; 0 and 0 for none.
        /// </summary>
        public int UnreadAfter, UnreadCount;
        string _older, _newer;
        // What you cleared away, so an automatic check doesn't bring it straight back.
        readonly HashSet<string> _cleared = new HashSet<string>();
        // The posts themselves, newest first, given back by LoadOlder before it asks the server.
        readonly List<Item> _putAway = new List<Item>();
        const int PageSize = 40;

        /// <summary>The row you were on, so it can be found again when you come back.</summary>
        public Item Place;

        public Timeline(string key, string title)
        {
            Key = key;
            Title = title;
            int colon = key.IndexOf(':');
            Kind = colon < 0 ? key : key.Substring(0, colon);
            Argument = colon < 0 ? "" : key.Substring(colon + 1);
            // A topic of a group: "tg:s123#45".
            int hash = Argument.IndexOf('#');
            if (Kind == "tg" && hash > 0)
            {
                int t;
                if (int.TryParse(Argument.Substring(hash + 1), out t)) Topic = t;
                Argument = Argument.Substring(0, hash);
            }
        }

        /// <summary>For a topic of a group: the topic's number. 0 for everything else.</summary>
        public int Topic;

        /// <summary>A stream of posts in time order, where "newer than this" makes sense.</summary>
        public bool IsStream
        {
            get
            {
                switch (Kind)
                {
                    case "home": case "mentions": case "notifications": case "local": case "federated":
                    case "sent": case "user": case "tag": case "list": return true;
                    default: return false;
                }
            }
        }

        /// <summary>Filters never hide your own posts, what you saved, or a conversation you asked to see.</summary>
        public bool Filtered
        {
            get { return Kind != "telegram" && Kind != "tg" && Kind != "tgsearch" && Kind != "tgfind" && Kind != "sent" && Kind != "favorites" && Kind != "bookmarks" && Kind != "thread" && Kind != "following" && Kind != "followers"; }
        }

        public bool HidesBoosts { get { return IsStream && Kind != "mentions" && Kind != "notifications"; } }

        string Path(string myId)
        {
            var a = Uri.EscapeDataString(Argument);
            switch (Kind)
            {
                case "home": return "/api/v1/timelines/home?limit=40";
                case "mentions": return "/api/v1/notifications?types[]=mention&limit=40";
                case "notifications": return "/api/v1/notifications?limit=40";
                case "messages": return "/api/v1/conversations?limit=40";
                case "local": return "/api/v1/timelines/public?local=true&limit=40";
                case "federated": return "/api/v1/timelines/public?limit=40";
                case "favorites": return "/api/v1/favourites?limit=40";
                case "bookmarks": return "/api/v1/bookmarks?limit=40";
                case "sent": return "/api/v1/accounts/" + Uri.EscapeDataString(myId) + "/statuses?limit=40";
                case "user": return "/api/v1/accounts/" + a + "/statuses?limit=40";
                case "following": return "/api/v1/accounts/" + (Argument.Length == 0 ? Uri.EscapeDataString(myId) : a) + "/following?limit=80";
                case "followers": return "/api/v1/accounts/" + (Argument.Length == 0 ? Uri.EscapeDataString(myId) : a) + "/followers?limit=80";
                case "tag": return "/api/v1/timelines/tag/" + a + "?limit=40";
                case "list": return "/api/v1/timelines/list/" + a + "?limit=40";
                default: throw new ArgumentException(Key);
            }
        }

        List<Item> Items(byte[] body)
        {
            switch (Kind)
            {
                case "mentions": case "notifications": return Mastodon.Read<List<Notification>>(body).Select(Item.Of).ToList();
                case "messages": return Mastodon.Read<List<Conversation>>(body).Where(c => c.LastStatus != null).Select(Item.Of).ToList();
                case "following": case "followers": return Mastodon.Read<List<Account>>(body).Select(Item.Of).ToList();
                default: return Mastodon.Read<List<Status>>(body).Select(Item.Of).ToList();
            }
        }

        /// <summary>Search results and conversations are fetched whole, not in pages.</summary>
        async Task<List<Item>> Whole(Mastodon api)
        {
            if (Kind == "thread")
            {
                var main = await api.Get<Status>("/api/v1/statuses/" + Uri.EscapeDataString(Argument));
                var context = await api.Get<Context>("/api/v1/statuses/" + Uri.EscapeDataString(Argument) + "/context");
                var all = context.Ancestors.Concat(new[] { main }).Concat(context.Descendants).Select(Item.Of).ToList();
                all.Reverse();   // kept newest first, like the rest
                return all;
            }
            int colon = Argument.IndexOf(':');
            var type = Argument.Substring(0, colon);
            var found = await api.Get<SearchResult>("/api/v2/search?limit=40&resolve=true&type=" + type + "&q=" + Uri.EscapeDataString(Argument.Substring(colon + 1)));
            if (type == "accounts") return (found.Accounts ?? new List<Account>()).Select(Item.Of).ToList();
            if (type == "hashtags") return (found.Hashtags ?? new List<Tag>()).Select(Item.Of).ToList();
            return (found.Statuses ?? new List<Status>()).Select(Item.Of).ToList();
        }

        /// <summary>Adds what isn't already here, at the top or the bottom. Returns what was added.</summary>
        public List<Item> Merge(List<Item> items, bool older)
        {
            var have = new HashSet<string>(All.Select(i => i.Id).Concat(_cleared));
            var fresh = items.Where(i => have.Add(i.Id)).ToList();
            var groups = new HashSet<string>(fresh.Where(i => i.Group != null).Select(i => i.Group));
            if (!older && groups.Count > 0) All.RemoveAll(i => i.Group != null && groups.Contains(i.Group));
            if (older) All.AddRange(fresh); else All.InsertRange(0, fresh);
            return fresh;
        }

        /// <summary>Gets new things. When you ask yourself, things you cleared can come back.</summary>
        static readonly Dictionary<string, Task<Status>> Known = new Dictionary<string, Task<Status>>();

        /// <summary>Fetches the posts that these ones link to, so a quote shows its words and not a web address. Waits a few seconds at most.</summary>
        static async Task FillLinks(Mastodon api, List<Item> items)
        {
            var jobs = new List<Task>();
            foreach (var post in items.Select(i => i.Post).Where(p => p != null && p.Linked == null).Take(40))
            {
                var url = PostText.LinkedAddress(post);
                if (url == null) continue;
                Task<Status> job;
                lock (Known)
                {
                    if (!Known.TryGetValue(url, out job))
                        Known[url] = job = Task.Run(async () => { try { return await api.Resolve(url).ConfigureAwait(false); } catch (Exception) { return null; } });
                }
                var target = post;
                jobs.Add(job.ContinueWith(t => { if (t.Result != null && t.Result.Account != null) target.Linked = t.Result; }));
            }
            if (jobs.Count > 0) await Task.WhenAny(Task.WhenAll(jobs), Task.Delay(6000)).ConfigureAwait(false);
            await FillInner(api, items).ConfigureAwait(false);
        }

        static readonly Dictionary<string, Task<Status>> KnownById = new Dictionary<string, Task<Status>>();

        /// <summary>
        /// A post that quotes a post that itself quotes another: the server gives only the number of the
        /// inner one (or only its web address), so fetch it. Goes down a few levels.
        /// </summary>
        static async Task FillInner(Mastodon api, List<Item> items)
        {
            for (int round = 0; round < 3; round++)
            {
                var jobs = new List<Task>();
                foreach (var post in items.Select(i => i.Post).Where(p => p != null).Take(40))
                {
                    var outer = post.Quote != null && post.Quote.QuotedStatus != null ? post.Quote.QuotedStatus : post.Linked;
                    for (int depth = 0; outer != null && depth < 4; depth++)
                    {
                        var at = outer;
                        if (at.Quote != null && at.Quote.QuotedStatus == null && at.Quote.State == "accepted" && !string.IsNullOrEmpty(at.Quote.QuotedStatusId))
                        {
                            var id = at.Quote.QuotedStatusId;
                            Task<Status> job;
                            lock (KnownById)
                            {
                                if (!KnownById.TryGetValue(id, out job)) KnownById[id] = job = Task.Run(() => api.GetStatus(id));
                            }
                            jobs.Add(job.ContinueWith(t => { if (t.Result != null && t.Result.Account != null) at.Quote.QuotedStatus = t.Result; }));
                        }
                        else if (at.Quote == null && at.Linked == null)
                        {
                            var url = PostText.LinkedAddress(at);
                            if (url != null)
                            {
                                Task<Status> job;
                                lock (Known)
                                {
                                    if (!Known.TryGetValue(url, out job))
                                        Known[url] = job = Task.Run(async () => { try { return await api.Resolve(url).ConfigureAwait(false); } catch (Exception) { return null; } });
                                }
                                jobs.Add(job.ContinueWith(t => { if (t.Result != null && t.Result.Account != null) at.Linked = t.Result; }));
                            }
                        }
                        outer = at.Quote != null && at.Quote.QuotedStatus != null ? at.Quote.QuotedStatus : at.Linked;
                    }
                }
                if (jobs.Count == 0) return;
                await Task.WhenAny(Task.WhenAll(jobs), Task.Delay(6000)).ConfigureAwait(false);
            }
        }

        public async Task<List<Item>> Load(Mastodon api, string myId, bool asked = true)
        {
            var items = await LoadCore(api, myId, asked);
            await FillLinks(api, items);
            return items;
        }

        async Task<List<Item>> LoadCore(Mastodon api, string myId, bool asked)
        {
            if (asked) _cleared.Clear();
            if (Kind == "thread" || Kind == "search")
            {
                var items = Merge(await Whole(api), false);
                Loaded = true;
                return items;
            }
            if (!Loaded)
            {
                var page = await api.Get(Path(myId));
                var items = Merge(Items(page.Body), true);
                _older = page.Older;
                _newer = page.Newer;
                Loaded = true;
                return items;
            }
            if (IsStream && _newer != null)
            {
                var fresh = new List<Item>();
                for (int i = 0; i < MostPages; i++)
                {
                    var page = await api.Get(_newer);
                    var items = Items(page.Body);
                    if (items.Count == 0) break;
                    fresh.InsertRange(0, Merge(items, false));
                    if (page.Newer == null) break;
                    _newer = page.Newer;
                }
                return fresh;
            }
            var latest = await api.Get(Path(myId));
            bool wasEmpty = All.Count == 0;
            var added = Merge(Items(latest.Body), false);
            if (wasEmpty) _older = latest.Older;
            if (latest.Newer != null) _newer = latest.Newer;
            return added;
        }

        public async Task<List<Item>> LoadOlder(Mastodon api)
        {
            // What was put away comes back first: it's older than everything shown, and newer than the server's next page.
            if (_putAway.Count > 0) return BringBackPutAway();
            if (_older == null) return new List<Item>();
            var page = await api.Get(_older);
            var items = Merge(Items(page.Body), true);
            _older = page.Older;
            await FillLinks(api, items);
            return items;
        }

        // ---- Telegram: filled from outside, not from a Mastodon server ----

        public void BringBackCleared() { _cleared.Clear(); _putAway.Clear(); }

        /// <summary>Adds messages not already here, keeping the newest first.</summary>
        public List<Item> AddMessages(IEnumerable<Item> items)
        {
            var have = new HashSet<string>(All.Select(i => i.Id).Concat(_cleared));
            var fresh = items.Where(i => have.Add(i.Id)).ToList();
            All.AddRange(fresh);
            All.Sort((a, b) => b.Message.Id.CompareTo(a.Message.Id));
            return fresh;
        }

        /// <summary>The chat list, newest first. Rows already there are kept, so you stay on yours.</summary>
        public void SetChats(IEnumerable<Item> chats)
        {
            var old = All.ToDictionary(i => i.Id);
            var next = chats.Where(i => !_cleared.Contains(i.Id)).Select(i =>
            {
                Item had;
                if (!old.TryGetValue(i.Id, out had)) return i;
                had.Chat = i.Chat;
                return had;
            }).ToList();
            All.Clear();
            All.AddRange(next);
        }

        public void MoveChatToTop(TgChat chat)
        {
            var row = All.FirstOrDefault(i => i.Id == chat.Key) ?? Item.Of(chat);
            All.Remove(row);
            All.Insert(0, row);
        }

        /// <summary>For buffers that open empty: puts away what was fetched at start. Newer things still arrive.</summary>
        public void StartEmpty()
        {
            PutAway();
            Place = null;
            _refillWhenEmpty = true;
        }

        /// <summary>Empties the buffer. New things still arrive; older ones can be loaded again, starting with these.</summary>
        public void Clear()
        {
            PutAway();
            Place = null;
            // You emptied it yourself, so it stays empty until something new comes or you ask for older.
            _refillWhenEmpty = false;
            if (_newer == null) Loaded = false;
        }

        bool _refillWhenEmpty;

        /// <summary>
        /// A buffer that started empty and is still empty when you come to it shows what was put away at start,
        /// instead of nothing. Once only: if you clear it later, it stays clear. Returns true if anything came back.
        /// </summary>
        public bool RefillIfEmpty(int showing)
        {
            if (!_refillWhenEmpty || showing > 0 || _putAway.Count == 0) return false;
            _refillWhenEmpty = false;
            return BringBackPutAway().Count > 0;
        }

        /// <summary>The newest page of what was put away, back in sight.</summary>
        List<Item> BringBackPutAway()
        {
            var back = _putAway.Take(PageSize).ToList();
            _putAway.RemoveRange(0, back.Count);
            foreach (var i in back) _cleared.Remove(i.Id);
            return Merge(back, true);
        }

        /// <summary>
        /// Takes everything out of sight, kept newest first, so loading older things brings it back before asking
        /// the server for what came before it. Without this, there was a gap where the put-away posts had been.
        /// </summary>
        void PutAway()
        {
            _cleared.UnionWith(All.Select(i => i.Id));
            _putAway.InsertRange(0, All);
            All.Clear();
        }

        /// <summary>The rows to show, in the chosen order, with filters applied.</summary>
        public List<Item> View(Settings s, string myServer)
        {
            var view = Filtered ? All.Where(i => !Filters.Hidden(i, s, myServer, HidesBoosts)).ToList() : new List<Item>(All);
            if (s.NewestAtBottom) view.Reverse();
            return view;
        }
    }
}
