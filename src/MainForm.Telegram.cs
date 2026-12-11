// Bark Park - Telegram in the main window: the chat list, chats, writing, and what arrives.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BarkPark
{
    partial class MainForm
    {
        TelegramService _tg;
        readonly Dictionary<string, TgChat> _tgChats = new Dictionary<string, TgChat>();
        readonly Timer _tgTimer = new Timer { Interval = 5000 };
        bool _tgWatching, _tgResuming;

        static bool IsTelegram(Timeline b) { return b != null && (b.Kind == "telegram" || b.Kind == "tg" || IsTgSearch(b)); }

        /// <summary>A saved Telegram sign-in puts the chat list among the buffers.</summary>
        void AddTelegramBuffer()
        {
            if (Storage.LoadTelegram() == null || _buffers.Any(b => b.Key == "telegram")) return;
            _buffers.Add(new Timeline("telegram", S.BufferTitle("telegram")));
        }

        async Task ResumeTelegram()
        {
            WatchWindow();
            var account = Storage.LoadTelegram();
            if (account == null || _tg != null || _tgResuming) return;
            _tgResuming = true;
            AddTelegramBuffer();
            if (_signIn == null && _settings.Buffers != null)
                foreach (var n in _settings.Buffers.Where(x => x.Key.StartsWith("tg:") && _buffers.All(b => b.Key != x.Key)))
                    _buffers.Add(new Timeline(n.Key, n.Title));
            if (_current == null)
                Switch((_settings.Resume ? _buffers.FirstOrDefault(b => b.Key == _settings.LastBuffer) : null) ?? _buffers.First(b => b.Key == "telegram"), false);
            else FillBufferList();
            TelegramService tg = null;
            try
            {
                tg = new TelegramService(account, Storage.SaveTelegram);
                Hook(tg);
                await tg.Resume();
                _tg = tg;
                if (Form.ActiveForm == this) SetOnline(true);
                foreach (var b in _buffers.Where(IsTelegram).ToList()) await FetchTelegram(b, true);
            }
            catch (Exception ex)
            {
                if (tg != null) tg.Dispose();
                if (TelegramService.SignInGone(ex)) Storage.ForgetTelegram();
                Sounds.Play("error");
                Speech.Say(S.TgFailed + TelegramService.Explain(ex));
            }
            finally { _tgResuming = false; }
        }

        void WatchWindow()
        {
            if (_tgWatching) return;
            _tgWatching = true;
            // Telegram shows others when you're here, as its own apps do.
            Activated += (s, e) => { SetOnline(true); MarkSeen(_current); };
            Deactivate += (s, e) => BeginInvoke((Action)(() => { if (Form.ActiveForm == null) SetOnline(false); }));
            FormClosing += (s, e) => { if (_tg != null) _tg.Dispose(); };
            _tgTimer.Tick += (s, e) => { RemoveExpired(); EndMutes(); };
            _tgTimer.Start();
        }

        async void SetOnline(bool online)
        {
            if (_tg == null) return;
            try { await _tg.Online(online); } catch (Exception) { }
        }

        void Hook(TelegramService tg)
        {
            tg.Arrived += m => OnUi(tg, () => Arrived(m));
            tg.Edited += m => OnUi(tg, () => TgEdited(m));
            tg.Deleted += (chat, ids) => OnUi(tg, () => TgRemove(i => ids.Contains(i.Message.Id) &&
                (chat == null ? !i.Message.ChatKey.StartsWith("s") : i.Message.ChatKey == chat)));
            tg.Pins += (chat, ids, pinned) => OnUi(tg, () => TgPinsChanged(chat, ids, pinned));
            tg.Reacted += (chat, id, reactions) => OnUi(tg, () => TgReactionsChanged(chat, id, reactions));
            tg.MuteChanged += (chat, until) => OnUi(tg, () => TgMuteChanged(chat, until));
            tg.SeenUpTo += (chat, max) => OnUi(tg, () => TgSeenUpTo(chat, max));
            tg.DraftChanged += (chat, words) => OnUi(tg, () => TgDraftChanged(chat, words));
            tg.Unread += (key, n) => OnUi(tg, () => SetUnread(key, n));
            // Shown on the status line only: speaking it would talk over you.
            tg.Typing += (key, who) => OnUi(tg, () => { if (_current != null && _current.Key == "tg:" + key) _status.Text = S.TgTyping(who); });
            tg.Lost += () => OnUi(tg, () => { Sounds.Play("error"); Speech.Say(S.TgLost); Reconnect(); });
        }

        /// <summary>Runs on the window's own thread, and only if that connection is still the one in use.</summary>
        void OnUi(TelegramService from, Action act)
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke((Action)(() => { if (_tg == from) act(); }));
        }

        async void Reconnect()
        {
            var old = _tg;
            _tg = null;
            if (old != null) old.Dispose();
            await Task.Delay(15000);
            if (!IsDisposed) await ResumeTelegram();
        }

        // ---- signing in and out ----

        async void TgSignIn()
        {
            if (Storage.LoadTelegram() != null)
            {
                if (_tg != null) { Speech.Say(S.TgAlready); return; }
                await ResumeTelegram();
                if (_tg != null || Storage.LoadTelegram() != null) return;
            }
            WatchWindow();
            TelegramService tg;
            using (var d = new TgSignInDialog(Storage.SaveTelegram))
            {
                if (d.ShowDialog(DialogOwner) != DialogResult.OK) return;
                tg = d.Service;
            }
            _tg = tg;
            Hook(tg);
            AddTelegramBuffer();
            RememberBuffers();
            var chats = _buffers.First(b => b.Key == "telegram");
            Switch(chats, false);
            _list.Focus();
            Speech.Say(S.TgSignedIn);
            await FetchTelegram(chats, false);
        }

        async void TgSignOut()
        {
            if (Storage.LoadTelegram() == null) { Speech.Say(S.TgNotSignedIn); return; }
            if (MessageBox.Show(this, S.TgSignOutQuestion, S.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            var tg = _tg;
            _tg = null;
            bool told = false;
            if (tg != null)
            {
                try { await tg.SignOut(); told = true; } catch (Exception) { }
                tg.Dispose();
            }
            Storage.ForgetTelegram();
            _tgChats.Clear();
            bool wasHere = IsTelegram(_current);
            _buffers.RemoveAll(IsTelegram);
            if (wasHere) _current = null;
            if (_current == null && _buffers.Count > 0) Switch(_buffers[0], false);
            else { FillBufferList(); ShowList(false); }
            RememberBuffers();
            Speech.Say(told ? S.TgSignedOut : S.TgSignedOutHereOnly);
        }

        // ---- opening and fetching ----

        // Where Control+Shift+T takes you back to, on each side.
        Timeline _lastMastodon, _lastTelegram;

        /// <summary>
        /// The only way between the two sides: to Telegram, where you last were in it (the chats list the first time),
        /// or from anywhere in Telegram back to the Mastodon buffer you came from.
        /// </summary>
        async void OpenChats()
        {
            if (IsTelegram(_current))
            {
                var back = _buffers.Contains(_lastMastodon) ? _lastMastodon : _buffers.FirstOrDefault(x => x.Key == "home");
                if (back != null)
                {
                    Switch(back, true);
                    _list.Focus();
                    return;
                }
            }
            if (Storage.LoadTelegram() == null) { Speech.Say(S.TgNotSignedIn); return; }
            AddTelegramBuffer();
            var b = _buffers.Contains(_lastTelegram) ? _lastTelegram : _buffers.First(x => x.Key == "telegram");
            Switch(b, true);
            _list.Focus();
            if (!b.Loaded) await FetchTelegram(b, false);
        }

        async void OpenChat(TgChat chat)
        {
            var key = "tg:" + chat.Key;
            var b = _buffers.FirstOrDefault(x => x.Key == key);
            if (b == null)
            {
                b = new Timeline(key, chat.Title);
                _buffers.Add(b);
                RememberBuffers();
                Sounds.Play("open");
            }
            Switch(b, true);
            _list.Focus();
            if (!b.Loaded) await FetchTelegram(b, false);
        }

        /// <summary>A chat's messages, or a topic's.</summary>
        Task<List<TgMessage>> HistoryOf(TelegramService tg, Timeline b, int before)
        {
            return b.Topic != 0 ? tg.TopicHistory(b.Argument, b.Topic, before) : tg.History(b.Argument, before);
        }

        async Task<List<Item>> FetchTelegram(Timeline b, bool quiet)
        {
            if (IsTgSearch(b)) return await FetchTgSearch(b, quiet);
            var nothing = new List<Item>();
            var tg = _tg;
            if (tg == null) { if (!quiet) Speech.Say(Storage.LoadTelegram() == null ? S.TgNotSignedIn : S.TgNotConnected); return nothing; }
            if (b.Busy) { if (!quiet) Speech.Say(S.Busy); return nothing; }
            b.Busy = true;
            try
            {
                bool first = !b.Loaded;
                if (!quiet) b.BringBackCleared();
                List<Item> fresh;
                // A chat can only be read once the chat list has said who it is with.
                if (b.Kind == "telegram" || !_tgChats.ContainsKey(b.Argument))
                {
                    var chats = await tg.Chats();
                    if (tg != _tg) return nothing;
                    foreach (var c in chats) _tgChats[c.Key] = c;
                    var list = _buffers.FirstOrDefault(x => x.Key == "telegram");
                    if (list != null) list.SetChats(chats.Select(c => Item.Of(_tgChats[c.Key])));
                    string chatRow;
                    bool back = list != null && !list.Loaded && ResumePlaces.TryGetValue("telegram", out chatRow) && PlaceOn(list, chatRow);
                    if (back) ResumePlaces.Remove("telegram");
                    if (list == _current) { if (back) ShowList(false); else Redraw(); }
                }
                if (b.Kind == "telegram") fresh = nothing;
                else
                {
                    var messages = await HistoryOf(tg, b, 0);
                    if (tg != _tg || !_buffers.Contains(b)) return nothing;
                    fresh = b.AddMessages(messages.Select(Item.Of));
                    await TgAddSponsored(tg, b);
                    if (tg != _tg || !_buffers.Contains(b)) return nothing;
                    // Back to the message you were on last time.
                    string row;
                    if (first && !StartsEmpty(b) && ResumePlaces.TryGetValue(b.Key, out row))
                    {
                        ResumePlaces.Remove(b.Key);
                        int wanted;
                        if (int.TryParse(row, out wanted)) await OlderUntil(tg, b, wanted);
                        if (tg != _tg || !_buffers.Contains(b)) return nothing;
                        if (PlaceOn(b, row)) { if (b == _current) { ShowList(false); } first = false; }
                    }
                    if (b == _current) { if (first) { b.Place = null; ShowList(false); } else ShowList(true); }
                    // Chosen buffers open empty, as with Mastodon.
                    if (!b.StartChecked && first && StartsEmpty(b)) { MarkSeen(b); b.StartEmpty(); fresh = nothing; ShowList(false); }
                    else MarkSeen(b);
                    b.StartChecked = true;
                }
                b.Loaded = true;
                if (!quiet)
                {
                    int count = View(b).Count;
                    Speech.Say(count == 0 ? S.NothingHere : first || b.Kind == "telegram" ? S.Loaded(count)
                        : fresh.Count == 0 ? S.NothingNew : S.NewItems(fresh.Count, b.Title));
                }
                return fresh;
            }
            catch (Exception ex)
            {
                if (!quiet) { Sounds.Play("error"); Speech.Say(S.TgFailed + TelegramService.Explain(ex)); }
                return nothing;
            }
            finally { b.Busy = false; }
        }

        async void FetchOlderTelegram(Timeline b)
        {
            var tg = _tg;
            if (tg == null) { Speech.Say(S.TgNotConnected); return; }
            if (b.Kind == "telegram" || IsTgSearch(b)) { Speech.Say(S.NoOlder); return; }
            if (!b.Loaded || b.All.Count == 0) { await FetchTelegram(b, false); return; }
            if (b.Busy) { Speech.Say(S.Busy); return; }
            b.Busy = true;
            try
            {
                var older = b.AddMessages((await HistoryOf(tg, b, b.All.Min(i => i.Message.Id))).Select(Item.Of));
                if (tg != _tg) return;
                if (b == _current) { _current.Place = _list.SelectedItem as Item; ShowList(false); }
                if (older.Count > 0) Sounds.Play("update");
                Speech.Say(older.Count == 0 ? S.NoOlder : S.OlderItems(older.Count));
            }
            catch (Exception ex) { Sounds.Play("error"); Speech.Say(S.TgFailed + TelegramService.Explain(ex)); }
            finally { b.Busy = false; }
        }

        /// <summary>Marks a chat as read only when you are actually looking at it.</summary>
        async void MarkSeen(Timeline b)
        {
            if (_tg == null || b == null || b != _current || b.Kind != "tg" || b.Topic != 0 || Form.ActiveForm != this) return;
            var newest = b.All.Where(i => !i.Message.Mine && !i.Message.Sponsored).Select(i => i.Message.Id).DefaultIfEmpty(0).Max();
            TgChat chat;
            if (newest == 0 || !_tgChats.TryGetValue(b.Argument, out chat) || chat.Unread == 0) return;
            // Remembered for Ctrl+U before they count as read.
            b.UnreadAfter = chat.ReadInboxMax;
            b.UnreadCount = chat.Unread;
            chat.ReadInboxMax = newest;
            chat.Unread = 0;
            try { await _tg.MarkRead(b.Argument, newest); } catch (Exception) { }
        }

        // ---- what arrives ----

        void Arrived(TgMessage m)
        {
            TgChat chat;
            if (!_tgChats.TryGetValue(m.ChatKey, out chat))
                _tgChats[m.ChatKey] = chat = new TgChat { Key = m.ChatKey, Title = m.ChatTitle ?? m.Sender, IsGroup = !m.ChatKey.StartsWith("u") };
            var buffer = _buffers.FirstOrDefault(b => b.Key == "tg:" + m.ChatKey);
            // What you send from here is already shown; this is the same message coming back.
            if (buffer != null && buffer.All.Any(i => i.Message.Id == m.Id)) return;
            if (chat.Last != null && chat.Last.Id == m.Id) return;
            chat.Last = m;
            if (m.Mine) chat.Unread = 0; else chat.Unread++;
            var item = Item.Of(m);
            if (buffer != null)
            {
                buffer.AddMessages(new[] { item });
                if (buffer == _current) { ShowList(true); MarkSeen(buffer); }
            }
            // A topic of this group that is open shows its own messages as well.
            if (m.TopicId != 0)
                foreach (var tb in _buffers.Where(x => x.Kind == "tg" && x.Topic == m.TopicId && x.Argument == m.ChatKey).ToList())
                {
                    if (tb.All.Any(i => i.Message.Id == m.Id)) continue;
                    tb.AddMessages(new[] { Item.Of(m) });
                    if (tb == _current) ShowList(true);
                }
            var list = _buffers.FirstOrDefault(b => b.Key == "telegram");
            if (list != null)
            {
                list.MoveChatToTop(chat);
                if (list == _current) Redraw();
            }
            if (m.Mine || (chat.Muted && !m.MentionsMe)) return;
            // Which chat it came from is said by the sound; media has its own sound when you arrow onto it.
            Sounds.Play(ArrivalSound(m, chat));
            // Voice messages are announced, never played.
            if (AutoReads(buffer) || AutoReads(list))
                Speech.Say((chat.IsGroup ? TgText.Name(chat.Title) + ". " : "") + TgText.Name(m.Sender) + ": " + TgText.Body(m));
        }

        void TgEdited(TgMessage m)
        {
            bool reacted = false;
            TgChanged(m.ChatKey, m.Id, was =>
            {
                reacted |= OthersReacted(was, m.Reactions);
                // Search results keep saying which chat they're in.
                var now = m.Copy();
                now.ShowChat = was.ShowChat;
                return now;
            });
            if (reacted) ReactionSound(m.ChatKey);
        }

        void TgReactionsChanged(string key, int id, List<TgReaction> reactions)
        {
            if (key == null || reactions == null) return;
            bool reacted = false;
            TgChanged(key, id, was =>
            {
                reacted |= OthersReacted(was, reactions);
                var now = was.Copy();
                now.Reactions = reactions;
                return now;
            });
            if (reacted) ReactionSound(key);
        }

        /// <summary>Someone else added a reaction to your message. Your own reactions don't count.</summary>
        static bool OthersReacted(TgMessage was, List<TgReaction> now)
        {
            if (!was.Mine || now == null) return false;
            Func<List<TgReaction>, int> others = list => list == null ? 0 : list.Sum(r => r.Count) - list.Count(r => r.Mine);
            return others(now) > others(was.Reactions);
        }

        /// <summary>Played once, whichever buffers show the message; not in a muted chat.</summary>
        void ReactionSound(string key)
        {
            TgChat chat;
            if (_tgChats.TryGetValue(key, out chat) && chat.Muted) return;
            Sounds.Play("tgreaction");
        }

        /// <summary>
        /// Puts a changed message everywhere it's shown: its chat, search results and the chat list.
        /// The list is redrawn only if you're looking at it, keeping your place.
        /// </summary>
        void TgChanged(string key, int id, Func<TgMessage, TgMessage> change)
        {
            bool shown = false;
            foreach (var b in _buffers.Where(x => x.Key == "tg:" + key || x.Kind == "tgsearch"))
                foreach (var i in b.All.Where(i => i.Message != null && i.Message.ChatKey == key && i.Message.Id == id))
                {
                    i.Message = change(i.Message);
                    shown |= b == _current;
                }
            TgChat chat;
            if (_tgChats.TryGetValue(key, out chat) && chat.Last != null && chat.Last.Id == id)
            {
                chat.Last = change(chat.Last);
                shown |= _current != null && _current.Key == "telegram";
            }
            if (shown) RedrawInPlace();
        }

        void SetUnread(string key, int count)
        {
            TgChat chat;
            if (key == null || !_tgChats.TryGetValue(key, out chat) || chat.Unread == count) return;
            chat.Unread = count;
            if (_current != null && _current.Key == "telegram") Redraw();
        }

        void TgRemove(Func<Item, bool> gone)
        {
            bool here = false;
            // Chats and message search results; "find people" rows have no message.
            foreach (var b in _buffers.Where(x => x.Kind == "tg" || x.Kind == "tgsearch"))
                if (b.All.RemoveAll(i => i.Message != null && gone(i)) > 0) here |= b == _current;
            foreach (var chat in _tgChats.Values)
                if (chat.Last != null && gone(Item.Of(chat.Last)))
                {
                    chat.Last = null;
                    here |= _current != null && _current.Key == "telegram";
                }
            if (!here) return;
            int at = _list.SelectedIndex;
            var was = _list.SelectedItem as Item;
            Redraw();
            if (was != null && !_list.Items.Contains(was) && at >= 0 && _list.Items.Count > 0)
                _list.SelectedIndex = Math.Min(at, _list.Items.Count - 1);
        }

        /// <summary>Disappearing messages go when their time is up.</summary>
        void RemoveExpired()
        {
            var now = DateTime.UtcNow;
            TgRemove(i => i.Message.Expires != null && i.Message.Expires.Value.ToUniversalTime() <= now);
        }

        // ---- writing ----

        /// <summary>Writes to the chat you're in, or the one selected in the chat list.</summary>
        void TgWrite(bool replying)
        {
            var tg = _tg;
            if (tg == null) { Speech.Say(Storage.LoadTelegram() == null ? S.TgNotSignedIn : S.TgNotConnected); return; }
            var item = _list.SelectedItem as Item;
            var chat = HereChat();
            if (chat == null) { Speech.Say(S.TgPickChat); return; }
            var key = chat.Key;
            if (chat.CantPost) { Speech.Say(S.TgCantPost); return; }
            var to = replying && item != null && item.Message != null && !item.Message.Sponsored ? item.Message : null;
            var title = to != null ? S.ReplyTitle(to.Mine ? S.TgYou : TgText.Name(to.Sender)) : S.TgWriteTitle(TgText.Name(chat.Title));
            var draft = chat.Draft;
            string unsent;
            using (var d = new TgMessageDialog(title, async (words, file) =>
            {
                // In a topic, what you write goes into that topic.
                int topic = _current != null && _current.Kind == "tg" && _current.Argument == key ? _current.Topic : 0;
                int replyTo = to != null ? to.Id : topic;
                var sent = file == null ? await tg.Send(key, words, replyTo) : await tg.SendFile(key, file, words, replyTo);
                if (topic != 0 && sent.TopicId == 0) sent.TopicId = topic;
                if (tg == _tg) Arrived(sent);
            }, async () => { try { await tg.SendTyping(key); } catch (Exception) { } }, draft: draft, drafts: true))
            {
                var answer = d.ShowDialog(DialogOwner);
                unsent = d.Unsent;
                if (answer == DialogResult.OK)
                {
                    // Sending clears the draft, on Telegram's side too.
                    if (chat.Draft != null) { chat.Draft = null; RedrawChatList(); }
                    Sounds.Play("tgsent");
                    Speech.Say(S.TgSent);
                    return;
                }
            }
            KeepDraft(tg, chat, unsent);
        }

        /// <summary>Unsent words become the chat's draft on all your devices; no words remove it.</summary>
        async void KeepDraft(TelegramService tg, TgChat chat, string words)
        {
            var now = string.IsNullOrWhiteSpace(words) ? null : words;
            if (now == chat.Draft) return;
            var had = chat.Draft;
            chat.Draft = now;
            RedrawChatList();
            Speech.Say(now == null ? S.TgDraftRemoved : S.TgDraftKept);
            try { await tg.SaveDraft(chat.Key, now); }
            catch (Exception ex)
            {
                // Kept here for now, so nothing is lost; Telegram didn't take it.
                Sounds.Play("error");
                Speech.Say(S.TgDraftFailed + TelegramService.Explain(ex));
                if (had != null && now == null) chat.Draft = had;
            }
        }

        void RedrawChatList()
        {
            if (_current != null && _current.Key == "telegram") RedrawInPlace();
        }

        /// <summary>A draft changed, here or on another device.</summary>
        void TgDraftChanged(string key, string words)
        {
            TgChat chat;
            if (key == null || !_tgChats.TryGetValue(key, out chat) || chat.Draft == words) return;
            chat.Draft = words;
            RedrawChatList();
        }

        /// <summary>Someone read your messages: they stop saying "not seen yet".</summary>
        void TgSeenUpTo(string key, int max)
        {
            TgChat chat;
            bool listShown = false;
            if (_tgChats.TryGetValue(key, out chat) && chat.Last != null && chat.Last.Unseen && chat.Last.Id <= max)
            {
                chat.Last = chat.Last.Copy();
                chat.Last.Unseen = false;
                listShown = _current != null && _current.Key == "telegram";
            }
            bool shown = false;
            foreach (var b in _buffers.Where(x => x.Key == "tg:" + key || x.Kind == "tgsearch"))
                foreach (var i in b.All.Where(i => i.Message != null && i.Message.ChatKey == key && i.Message.Unseen && i.Message.Id <= max))
                {
                    i.Message = i.Message.Copy();
                    i.Message.Unseen = false;
                    shown |= b == _current;
                }
            if (shown || listShown) RedrawInPlace();
        }
    }
}
