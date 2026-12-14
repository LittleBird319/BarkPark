// Bark Park - doing things: posting, people, hashtags, lists, search, attachments, updates.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BarkPark
{
    partial class MainForm
    {
        Item Selected { get { return _list.SelectedItem as Item; } }

        bool Ready()
        {
            if (_api != null && _me != null) return true;
            Speech.Say(S.NotSignedIn);
            return false;
        }

        Status SelectedPost()
        {
            if (Selected != null && (Selected.Message != null || Selected.Chat != null)) { Speech.Say(S.TgNotYet); return null; }
            if (!Ready()) return null;
            var post = Selected == null ? null : Selected.Post;
            if (post == null) Speech.Say(S.NoPost);
            return post;
        }

        // ---- posting ----

        string DefaultVisibility { get { return _me.Source == null || _me.Source.Privacy == null ? "public" : _me.Source.Privacy; } }

        void Compose(string title, string replyTo, string start, string warning, string visibility, string quoteId = null)
        {
            using (var d = new ComposeDialog(_api, _limit, title, replyTo, start, warning, visibility) { QuoteId = quoteId })
                if (d.ShowDialog(DialogOwner) != DialogResult.OK) return;
            Sounds.Play("sent");
            Speech.Say(S.Posted);
            if (quoteId != null) CheckQuoteSoon();
        }

        async void CheckQuoteSoon()
        {
            var api = _api;
            await Task.Delay(8000);
            if (api != _api || IsDisposed) return;
            if (_current != null && !IsTelegram(_current)) await Fetch(_current, true);
            await CheckQuotes();
        }

        void Quote()
        {
            if (!Ready()) return;
            var post = SelectedPost();
            if (post == null) return;
            if (!_canQuote) { Speech.Say(S.NoQuotes); return; }
            if (post.Visibility == "direct") { Speech.Say(S.NoQuoteDirect); return; }
            // Quoting a followers-only post keeps the new post followers only.
            var visibility = post.Visibility == "private" ? "private" : DefaultVisibility == "direct" ? "public" : DefaultVisibility;
            Compose(S.QuoteTitle(post.Account.Name), null, "", "", visibility, post.Id);
        }

        void NewPost()
        {
            // In Telegram, the same key writes a message to the chat.
            if (IsTelegram(_current)) { TgWrite(false); return; }
            if (Ready()) Compose(S.NewPostTitle, null, "", "", DefaultVisibility);
        }

        void Reply()
        {
            if (IsTelegram(_current)) { TgWrite(true); return; }
            var post = SelectedPost();
            if (post == null) return;
            // Everyone in the conversation, except you.
            var names = new List<string> { post.Account.Acct };
            if (post.Mentions != null) names.AddRange(post.Mentions.Select(m => m.Acct));
            var start = string.Join("", names.Distinct().Where(n => n != _me.Acct).Select(n => "@" + n + " "));
            Compose(S.ReplyTitle(post.Account.Name), post.Id, start, post.SpoilerText, post.Visibility ?? DefaultVisibility);
        }

        // ---- polls ----

        /// <summary>Votes, or shows the results if the poll is closed, yours, or already voted in.</summary>
        async void Vote()
        {
            if (IsTelegram(_current)) { TgVote(); return; }
            var post = SelectedPost();
            if (post == null) return;
            if (post.Poll == null) { Speech.Say(S.NoPollHere); return; }
            var api = _api;
            try
            {
                // Fetched again so the numbers are current.
                var poll = await api.Get<Poll>("/api/v1/polls/" + Uri.EscapeDataString(post.Poll.Id));
                if (api != _api) return;
                UpdatePoll(post.Id, poll);
                bool mine = _me != null && post.Account != null && post.Account.Id == _me.Id;
                if (mine || poll.Expired || poll.Voted == true)
                {
                    TextViewDialog.View(this, S.ResultsTitle, PostText.PollResults(post, poll, DateTime.UtcNow));
                    return;
                }
                var question = PostText.OneLine(PostText.FromHtml(post.Content));
                List<int> choices;
                using (var d = new VoteDialog(poll, question))
                {
                    if (d.ShowDialog(DialogOwner) != DialogResult.OK) return;
                    choices = d.Choices;
                }
                poll = await api.Vote(poll.Id, choices);
                if (api != _api) return;
                UpdatePoll(post.Id, poll);
                Sounds.Play("sent");
                Speech.Say(S.Voted + " " + PostText.PollLine(poll, DateTime.UtcNow));
            }
            catch (Exception ex) { if (api == _api) Failed(ex); }
        }

        void UpdatePoll(string postId, Poll poll)
        {
            foreach (var item in _buffers.SelectMany(b => b.All))
            {
                if (item.Status == null) continue;
                var post = item.Status.Reblog ?? item.Status;
                if (post.Id == postId) post.Poll = poll;
            }
            Redraw();
        }

        // ---- your own posts ----

        /// <summary>The post on this row, if you wrote it.</summary>
        Status OwnPost()
        {
            var post = SelectedPost();
            if (post == null) return null;
            if (_me == null || post.Account == null || post.Account.Id != _me.Id) { Speech.Say(S.NotYourPost); return null; }
            return post;
        }

        async void EditPost()
        {
            if (IsTelegram(_current)) { TgEdit(); return; }
            var post = OwnPost();
            if (post == null) return;
            // Saving an edit without the poll would remove the poll, so these are left alone.
            if (post.Poll != null) { Speech.Say(S.CannotEditPoll); return; }
            var api = _api;
            try
            {
                var source = await api.Get<StatusSource>("/api/v1/statuses/" + Uri.EscapeDataString(post.Id) + "/source");
                if (api != _api) return;
                Status edited;
                using (var d = new ComposeDialog(api, _limit, post, source))
                {
                    if (d.ShowDialog(DialogOwner) != DialogResult.OK) return;
                    edited = d.Edited;
                }
                foreach (var item in _buffers.SelectMany(b => b.All))
                {
                    if (item.Status == null) continue;
                    if (item.Status.Id == edited.Id) item.Status = edited;
                    else if (item.Status.Reblog != null && item.Status.Reblog.Id == edited.Id) item.Status.Reblog = edited;
                }
                Redraw();
                Sounds.Play("sent");
                Speech.Say(S.Saved);
            }
            catch (Exception ex) { if (api == _api) Failed(ex); }
        }

        async void DeletePost()
        {
            if (IsTelegram(_current)) { TgDeleteChat(); return; }
            var post = OwnPost();
            if (post == null) return;
            var words = PostText.OneLine(PostText.FromHtml(post.Content));
            if (words.Length > 100) words = words.Substring(0, 100) + "...";
            if (MessageBox.Show(this, S.DeleteQuestion(words), S.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            var api = _api;
            try
            {
                await api.Delete(post.Id);
                if (api != _api) return;
                Forget(post);
                Speech.Say(S.Deleted);
            }
            catch (Exception ex) { if (api == _api) Failed(ex); }
        }

        /// <summary>Takes a deleted post out of every buffer.</summary>
        void Forget(Status post)
        {
            int at = _list.SelectedIndex;
            foreach (var b in _buffers) b.All.RemoveAll(i => i.Status != null && (i.Status.Id == post.Id || i.Post.Id == post.Id));
            if (_current != null) _current.Place = null;
            ShowList(false);
            // Stay where you were, not back at the newest.
            if (_list.Items.Count > 0 && at >= 0) _list.SelectedIndex = Math.Min(at, _list.Items.Count - 1);
        }

        bool _switching;

        /// <summary>
        /// Mastodon can't change who sees a post, so this deletes it and posts it again with the other setting.
        /// </summary>
        async void SwitchVisibility()
        {
            if (_switching) return;
            var post = OwnPost();
            if (post == null) return;
            var to = Mastodon.Switched(post.Visibility);
            if (to == null) { Speech.Say(S.NoSwitchDirect); return; }
            // A poll's votes and a quoted post would be lost.
            if (post.Poll != null) { Speech.Say(S.NoSwitchPoll); return; }
            var quoteId = post.Quote == null || post.Quote.QuotedStatus == null ? null : post.Quote.QuotedStatus.Id;
            if (post.Quote != null && quoteId == null) { Speech.Say(S.NoSwitchQuote); return; }
            var words = PostText.OneLine(PostText.FromHtml(post.Content));
            if (words.Length > 100) words = words.Substring(0, 100) + "...";
            if (MessageBox.Show(this, S.SwitchQuestion(to, words), S.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            var api = _api;
            _switching = true;
            try
            {
                // Get the words before deleting anything.
                var source = await api.Get<StatusSource>("/api/v1/statuses/" + Uri.EscapeDataString(post.Id) + "/source");
                await api.Delete(post.Id);
                if (api == _api) Forget(post);
                var ids = (post.Attachments ?? new List<Media>()).Select(m => m.Id).ToList();
                var key = Guid.NewGuid().ToString();
                try
                {
                    for (int attempt = 1; ; attempt++)
                    {
                        try
                        {
                            await api.Publish(source.Text ?? "", post.InReplyTo, source.SpoilerText, to, ids, key, post.Sensitive, null, quoteId);
                            break;
                        }
                        catch (MastodonException ex)
                        {
                            // The server frees the old post's attachments a moment after deleting it.
                            if (ex.Code != 422 || ids.Count == 0 || attempt >= 6) throw;
                        }
                        await Task.Delay(attempt * 1000);
                    }
                }
                catch (Exception ex)
                {
                    Sounds.Play("error");
                    MessageBox.Show(this, S.SwitchFailed + ex.Message, S.AppName);
                    var text = (source.Text ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n");
                    using (var d = new ComposeDialog(api, _limit, S.NewPostTitle, post.InReplyTo, text, source.SpoilerText, to))
                    {
                        d.Rescue(post, key);
                        if (d.ShowDialog(DialogOwner) != DialogResult.OK) return;
                    }
                }
                Sounds.Play("sent");
                Speech.Say(S.Reposted(to));
                if (api == _api && _current != null) await Fetch(_current, true);
            }
            catch (Exception ex) { if (api == _api) Failed(ex); }
            finally { _switching = false; }
        }

        async void Toggle(string what)
        {
            // In Telegram, boosting's key forwards and favoriting's key reacts.
            if (IsTelegram(_current) && what == "reblog") { TgForward(); return; }
            if (IsTelegram(_current) && what == "favourite") { TgReact(); return; }
            var post = SelectedPost();
            if (post == null) return;
            bool on = what == "reblog" ? post.Boosted : what == "favourite" ? post.Favorited : post.Bookmarked;
            var api = _api;
            try
            {
                await api.Post("/api/v1/statuses/" + Uri.EscapeDataString(post.Id) + "/" + (on ? "un" : "") + what);
                if (what == "reblog") { post.Boosted = !on; Speech.Say(on ? S.Unboosted : S.BoostedNow); }
                else if (what == "favourite") { post.Favorited = !on; Speech.Say(on ? S.Unfavorited : S.FavoritedNow); }
                else { post.Bookmarked = !on; Speech.Say(on ? S.Unbookmarked : S.BookmarkedNow); }
                if (!on && what == "reblog") Sounds.Play("boost");
                if (!on && what == "favourite") Sounds.Play("favorite");
            }
            catch (Exception ex) { Failed(ex); }
        }

        void Thread_()
        {
            if (IsTelegram(_current)) { TgGoToReply(); return; }
            var post = SelectedPost();
            if (post != null) Open("thread:" + post.Id, S.ThreadBuffer + ": " + post.Account.Name);
        }

        // ---- people ----

        async void Person()
        {
            if (IsTelegram(_current)) { TgAbout(); return; }
            if (!Ready()) return;
            var item = Selected;
            var people = new List<Account>();
            if (item != null)
            {
                if (item.Person != null) people.Add(item.Person);
                if (item.Status != null && item.Status.Reblog != null) people.Add(item.Status.Account);
            }
            if (people.Count == 0) { Speech.Say(S.NoPost); return; }
            int which = people.Count == 1 ? 0 : Ask.Choose(this, S.PersonWhich, people.Select(a => a.Name + " (@" + a.Acct + ")").ToList());
            if (which < 0) return;
            var who = people[which];
            var api = _api;
            try
            {
                var id = Uri.EscapeDataString(who.Id);
                var relations = await api.Get<List<Relationship>>("/api/v1/accounts/relationships?id[]=" + id);
                var r = relations.FirstOrDefault() ?? new Relationship();
                var follow = r.Following || r.Requested ? S.PersonUnfollow : S.PersonFollow;
                var mute = r.Muting ? S.PersonUnmute : S.PersonMute;
                var block = r.Blocking ? S.PersonUnblock : S.PersonBlock;
                var choices = new List<string> { S.PersonPosts, S.PersonFollowing, S.PersonFollowers };
                if (who.Id != _me.Id) choices.AddRange(new[] { follow, mute, block });
                choices.Add(S.PersonToList);
                var title = who.Name + (r.FollowedBy ? ". " + S.FollowsYou(who.Name) : "");
                int choice = Ask.Choose(this, title, choices);
                if (choice < 0 || api != _api) return;
                if (choice == 0) Open("user:" + who.Id, S.PostsOf(who.Name));
                else if (choice == 1) Open("following:" + who.Id, S.FollowingOf(who.Name));
                else if (choice == 2) Open("followers:" + who.Id, S.FollowersOf(who.Name));
                else if (choices[choice] == S.PersonToList) await PutOnList(who);
                else
                {
                    var word = choices[choice];
                    if (word == S.PersonBlock && MessageBox.Show(this, S.BlockQuestion(who.Name), S.AppName, MessageBoxButtons.YesNo,
                            MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                    await api.Post("/api/v1/accounts/" + id + "/" + word.ToLowerInvariant());
                    Speech.Say(S.Done(word, who.Name));
                }
            }
            catch (Exception ex) { Failed(ex); }
        }

        // ---- one-key follow, block, mute and filter ----

        bool _personBusy;

        /// <summary>Does something to whoever the selected row is about, without opening the person menu.</summary>
        async void ForPerson(Func<Mastodon, Account, Task> act)
        {
            if (!Ready() || _personBusy) return;
            var item = Selected;
            var people = new List<Account>();
            if (item != null)
            {
                if (item.Person != null) people.Add(item.Person);
                // A boost has two people: who wrote it and who boosted it.
                if (item.Status != null && item.Status.Reblog != null && item.Status.Account != null &&
                    people.All(a => a.Id != item.Status.Account.Id)) people.Add(item.Status.Account);
            }
            if (people.Count == 0) { Speech.Say(S.NoPersonHere); return; }
            people.RemoveAll(a => a.Id == _me.Id);
            if (people.Count == 0) { Speech.Say(S.ThatIsYou); return; }
            var api = _api;
            _personBusy = true;
            try
            {
                int which = people.Count == 1 ? 0 : Ask.Choose(this, S.PersonWhich, people.Select(a => a.Name + " (@" + a.Acct + ")").ToList());
                if (which >= 0 && api == _api) await act(api, people[which]);
            }
            catch (Exception ex) { if (api == _api) Failed(ex); }
            finally { _personBusy = false; }
        }

        static async Task<Relationship> RelationTo(Mastodon api, Account who)
        {
            var list = await api.Get<List<Relationship>>("/api/v1/accounts/relationships?id[]=" + Uri.EscapeDataString(who.Id));
            return list.FirstOrDefault() ?? new Relationship();
        }

        static Task ChangeRelation(Mastodon api, Account who, string what)
        {
            return api.Post("/api/v1/accounts/" + Uri.EscapeDataString(who.Id) + "/" + what);
        }

        void ToggleFollow()
        {
            ForPerson(async (api, who) =>
            {
                var r = await RelationTo(api, who);
                if (api != _api) return;
                bool undo = r.Following || r.Requested;
                await ChangeRelation(api, who, undo ? "unfollow" : "follow");
                if (undo) { Speech.Say(r.Following ? S.Done(S.PersonUnfollow, who.Name) : S.RequestCancelled(who.Name)); return; }
                // A locked account only gets a request, so say which happened.
                var now = await RelationTo(api, who);
                Speech.Say(now.Requested ? S.RequestSent(who.Name) : S.Done(S.PersonFollow, who.Name));
            });
        }

        void ToggleBlock()
        {
            if (IsTelegram(_current)) { TgToggleBlock(); return; }
            ForPerson(async (api, who) =>
            {
                var r = await RelationTo(api, who);
                if (api != _api) return;
                if (!r.Blocking && MessageBox.Show(this, S.BlockQuestion(who.Name), S.AppName, MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                await ChangeRelation(api, who, r.Blocking ? "unblock" : "block");
                Speech.Say(S.Done(r.Blocking ? S.PersonUnblock : S.PersonBlock, who.Name));
            });
        }

        void ToggleMute()
        {
            if (IsTelegram(_current)) { TgMute(); return; }
            ForPerson(async (api, who) =>
            {
                var r = await RelationTo(api, who);
                if (api != _api) return;
                await ChangeRelation(api, who, r.Muting ? "unmute" : "mute");
                Speech.Say(S.Done(r.Muting ? S.PersonUnmute : S.PersonMute, who.Name));
            });
        }

        /// <summary>
        /// Asks what to hide: a word or phrase you type, one of the post's hashtags, or a person on the row.
        /// Choosing something already hidden unhides it. Filtering is Bark Park's own hiding: the server and the other person aren't told.
        /// </summary>
        void ToggleFilter()
        {
            if (!Ready() || _personBusy) return;
            if (_settings.Filters == null) _settings.Filters = new List<Filter>();
            var choices = Filters.Choices(Selected, _me == null ? null : _me.Acct, _settings.Filters);
            var rows = new List<string> { S.FilterTypeWord };
            rows.AddRange(choices.Select(c => c.Row));
            int which = Ask.Choose(this, S.FilterWhat, rows);
            if (which < 0) return;
            Filter filter;
            string shown;
            if (which == 0)
            {
                var typed = Ask.Words(this, S.FilterWhat, S.FilterWordPrompt);
                if (typed == null) return;
                var value = Filters.Tidy(FilterType.Word, typed);
                if (value.Length == 0) return;
                filter = new Filter { Type = (int)FilterType.Word, Value = value };
                shown = "\"" + value + "\"";
            }
            else
            {
                filter = choices[which - 1].Filter;
                shown = choices[which - 1].Shown;
            }
            bool undo = _settings.Filters.RemoveAll(f => f.Type == filter.Type &&
                string.Equals(f.Value, filter.Value, StringComparison.OrdinalIgnoreCase)) > 0;
            if (!undo) _settings.Filters.Add(filter);
            SaveSettings();
            RedrawInPlace();
            Speech.Say(undo ? S.Unfiltered(shown) : S.FilteredNow(shown));
        }

        /// <summary>Redraws and stays at the same spot, even if the selected row is now hidden.</summary>
        void RedrawInPlace()
        {
            int at = _list.SelectedIndex;
            var was = Selected;
            Redraw();
            if (was != null && !_list.Items.Contains(was) && at >= 0 && _list.Items.Count > 0)
                _list.SelectedIndex = Math.Min(at, _list.Items.Count - 1);
        }

        static async Task<List<Account>> AllPeople(Mastodon api, string path)
        {
            var all = new List<Account>();
            var address = path;
            for (int pages = 0; address != null && pages < 10; pages++)
            {
                var page = await api.Get(address);
                all.AddRange(Mastodon.Read<List<Account>>(page.Body));
                address = page.Older;
            }
            return all;
        }

        /// <summary>Blocked, muted and filtered people drop out of the timelines, so they are undone from here.</summary>
        async void HiddenPeople()
        {
            if (IsTelegram(_current)) { TgBlockedList(); return; }
            if (!Ready() || _personBusy) return;
            var api = _api;
            _personBusy = true;
            try
            {
                var blocked = await AllPeople(api, "/api/v1/blocks?limit=80");
                var muted = await AllPeople(api, "/api/v1/mutes?limit=80");
                if (api != _api) return;
                var rows = new List<string>();
                var acts = new List<Func<Task>>();
                Action<string, Account, string, string> add = (row, who, what, done) =>
                {
                    rows.Add(row + ": " + who.Name + " (@" + who.Acct + ")");
                    acts.Add(async () => { await ChangeRelation(api, who, what); Speech.Say(S.Done(done, who.Name)); });
                };
                foreach (var a in blocked) add(S.PersonUnblock, a, "unblock", S.PersonUnblock);
                foreach (var a in muted) add(S.PersonUnmute, a, "unmute", S.PersonUnmute);
                // Every filter, not only people: a hidden word or hashtag is undone from here too.
                var filtered = (_settings.Filters ?? new List<Filter>()).ToList();
                foreach (var f in filtered)
                {
                    var filter = f;
                    var shown = S.FilterShown(filter);
                    rows.Add(S.Unfilter + " " + S.FilterKinds[filter.Type].ToLowerInvariant() + ": " + shown);
                    acts.Add(() =>
                    {
                        _settings.Filters.Remove(filter);
                        SaveSettings();
                        RedrawInPlace();
                        Speech.Say(S.Unfiltered(shown));
                        return Task.FromResult(0);
                    });
                }
                if (rows.Count == 0) { Speech.Say(S.NoHiddenPeople); return; }
                int which = Ask.Choose(this, S.HiddenPeopleTitle, rows);
                if (which >= 0 && api == _api) await acts[which]();
            }
            catch (Exception ex) { if (api == _api) Failed(ex); }
            finally { _personBusy = false; }
        }

        // ---- hashtags, lists, search ----

        void OpenTag(string name) { Open("tag:" + name.ToLowerInvariant(), "#" + name); }

        void Hashtags()
        {
            if (!OnMastodon() || !Ready()) return;
            var item = Selected;
            var tags = new List<string>();
            if (item != null && item.Tag != null) tags.Add(item.Tag.Name);
            if (item != null && item.Post != null && item.Post.Tags != null) tags.AddRange(item.Post.Tags.Select(t => t.Name));
            string name = null;
            if (tags.Count > 0)
            {
                int i = Ask.Choose(this, S.HashtagTitle, tags.Select(t => "#" + t).Concat(new[] { S.TypeHashtag }).ToList());
                if (i < 0) return;
                if (i < tags.Count) name = tags[i];
            }
            if (name == null) name = Ask.Words(this, S.HashtagTitle, S.HashtagPrompt);
            if (name != null) TagActions(name.TrimStart('#'), new[] { S.TagFollow, S.TagOpen, S.TagUnfollow });
        }

        async void TagActions(string name, string[] choices)
        {
            if (name.Length == 0) return;
            int i = Ask.Choose(this, "#" + name, choices);
            if (i < 0) return;
            var choice = choices[i];
            if (choice == S.TagOpen) { OpenTag(name); return; }
            try
            {
                bool follow = choice == S.TagFollow;
                await _api.Post("/api/v1/tags/" + Uri.EscapeDataString(name) + (follow ? "/follow" : "/unfollow"));
                Speech.Say(S.Done(follow ? S.PersonFollow : S.PersonUnfollow, "#" + name));
                if (follow) OpenTag(name);
            }
            catch (Exception ex) { Failed(ex); }
        }

        async void FollowedTags()
        {
            if (!OnMastodon() || !Ready()) return;
            try
            {
                var tags = await _api.Get<List<Tag>>("/api/v1/followed_tags?limit=200");
                if (tags.Count == 0) { Speech.Say(S.NoFollowedTags); return; }
                int i = Ask.Choose(this, S.HashtagTitle, tags.Select(t => "#" + t.Name).ToList());
                if (i >= 0) TagActions(tags[i].Name, new[] { S.TagOpen, S.TagUnfollow });
            }
            catch (Exception ex) { Failed(ex); }
        }

        async void Lists()
        {
            if (!OnMastodon() || !Ready()) return;
            try
            {
                var lists = await _api.Get<List<UserList>>("/api/v1/lists");
                if (lists.Count == 0) { Speech.Say(S.NoLists); return; }
                int i = Ask.Choose(this, S.ListsTitle, lists.Select(l => l.Title).ToList());
                if (i >= 0) Open("list:" + lists[i].Id, lists[i].Title);
            }
            catch (Exception ex) { Failed(ex); }
        }

        /// <summary>People waiting for you to let them follow you (only happens if your account is locked).</summary>
        async void FollowRequests()
        {
            if (!Ready()) return;
            var api = _api;
            try
            {
                while (true)
                {
                    var people = await api.Get<List<Account>>("/api/v1/follow_requests");
                    if (api != _api) return;
                    if (people.Count == 0) { Speech.Say(S.NoRequests); return; }
                    int i = Ask.Choose(this, S.RequestsTitle, people.Select(p => PostText.OneLine(p.Name) + " (@" + p.Acct + ")").ToList());
                    if (i < 0) return;
                    int what = Ask.Choose(this, PostText.OneLine(people[i].Name), new[] { S.AcceptRequest, S.DeclineRequest });
                    if (what < 0) continue;
                    var yes = what == 0;
                    await api.Post("/api/v1/follow_requests/" + Uri.EscapeDataString(people[i].Id) + (yes ? "/authorize" : "/reject"));
                    Speech.Say(yes ? S.Accepted(PostText.OneLine(people[i].Name)) : S.Declined(PostText.OneLine(people[i].Name)));
                    await Task.Delay(1500);
                }
            }
            catch (Exception ex) { if (api == _api) Failed(ex); }
        }

        async void EditProfile()
        {
            if (!Ready()) return;
            var api = _api;
            try
            {
                // Fresh, so the bio and details are what the server has now.
                var me = await api.Me();
                if (api != _api) return;
                _me = me;
                Account saved;
                using (var d = new ProfileDialog(me))
                {
                    if (d.ShowDialog(DialogOwner) != DialogResult.OK) return;
                    Speech.Say(S.Saving);
                    saved = await api.UpdateProfile(d.DisplayName, d.Bio, d.Locked, d.Fields, d.Avatar, d.Header);
                }
                if (api != _api) return;
                _me = saved;
                Text = S.AppName + " - @" + saved.Acct;
                Sounds.Play("sent");
                Speech.Say(S.ProfileSaved);
            }
            catch (Exception ex) { if (api == _api) Failed(ex); }
        }

        void Search()
        {
            if (IsTelegram(_current)) { TgSearch(); return; }
            if (!Ready()) return;
            using (var d = new SearchDialog())
                if (d.ShowDialog(DialogOwner) == DialogResult.OK && d.Words.Length > 0)
                    Open("search:" + d.Kind + ":" + d.Words, S.SearchBuffer(d.Words));
        }

        // ---- looking and listening ----

        /// <summary>The player that is open, so the any-program stop key can close it.</summary>
        MediaDialog _player;

        async void ShowMedia(bool playNow = false)
        {
            if (Selected != null && (Selected.Message != null || Selected.Chat != null)) { TgPlay(); return; }
            var post = SelectedPost();
            if (post == null) return;
            if (post.Attachments == null || post.Attachments.Count == 0) { Speech.Say(S.NoMedia); return; }
            try
            {
                // A file you just uploaded may have been without its address when the post was made: ask the server again.
                if (_api != null && post.Attachments.Any(m => string.IsNullOrEmpty(m.Url) && string.IsNullOrEmpty(m.RemoteUrl)))
                {
                    var again = await _api.Get<Status>("/api/v1/statuses/" + Uri.EscapeDataString(post.Id));
                    if (again != null && again.Attachments != null && again.Attachments.Count > 0) post.Attachments = again.Attachments;
                }
            }
            catch (Exception) { }
            try { using (var d = new MediaDialog(post.Attachments, null, playNow)) { _player = d; d.ShowDialog(DialogOwner); } }
            catch (Exception ex) { Failed(ex); }
            finally { _player = null; }
        }

        void OpenInBrowser()
        {
            var item = Selected;
            if (item == null) { Speech.Say(S.NoPost); return; }
            var url = item.Tag != null ? item.Tag.Url : item.Post != null ? item.Post.Url : item.Person == null ? null : item.Person.Url;
            // Only web addresses are opened, whatever a server sends.
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u) || (u.Scheme != "https" && u.Scheme != "http")) return;
            try { Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true }); }
            catch (Exception ex) { Failed(ex); }
        }

        /// <summary>F1: the help page opens in your web browser, with headings to move between (H in a screen reader).</summary>
        void ShowKeys()
        {
            try
            {
                var page = System.IO.Path.Combine(Application.StartupPath, "Bark Park Help.html");
                if (System.IO.File.Exists(page))
                {
                    Process.Start(new ProcessStartInfo(page) { UseShellExecute = true });
                    return;
                }
            }
            catch (Exception) { }
            // No help page, or no browser: the keys as a plain text file, as before.
            try
            {
                var folder = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Bark Park");
                System.IO.Directory.CreateDirectory(folder);
                var file = System.IO.Path.Combine(folder, "Keyboard keys.txt");
                System.IO.File.WriteAllText(file, S.AppName + " keyboard keys\r\n\r\n" + S.Keys + "\r\n", new System.Text.UTF8Encoding(true));
                Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
            }
            catch (Exception)
            {
                MessageBox.Show(this, S.Keys, S.AppName);   // the old way, if no program opens text files
            }
        }

        void OpenSoundFolder()
        {
            try
            {
                Sounds.MakeFolder();
                Process.Start(new ProcessStartInfo(Sounds.Folder) { UseShellExecute = true });
            }
            catch (Exception ex) { Failed(ex); }
        }

        // ---- updates ----

        async Task CheckUpdate(bool asked)
        {
            try
            {
                var info = await Updater.Check();
                if (info == null || !Updater.IsNewer(info.Version, Mastodon.Version))
                {
                    if (asked) MessageBox.Show(this, info == null ? S.NoReleases : S.UpToDate, S.AppName);
                    return;
                }
                if (MessageBox.Show(this, S.UpdateQuestion(info.Version), S.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                Speech.Say(S.Downloading);
                await Updater.Install(info);
                Quit();
            }
            catch (Exception ex)
            {
                if (asked) MessageBox.Show(this, S.UpdateFailed + ex.Message, S.AppName);
            }
        }
    }
}
