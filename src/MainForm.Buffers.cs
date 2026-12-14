// Bark Park - opening, filling and showing buffers.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BarkPark
{
    partial class MainForm
    {
        const int MostRead = 5;

        readonly List<Timeline> _buffers = new List<Timeline>();
        Timeline _current;
        SignIn _signIn;
        Mastodon _api;
        Account _me;
        int _limit = 500;
        bool _canQuote;
        bool _checking;

        string MyServer { get { return _signIn == null ? "" : new Uri(_signIn.Server).Authority; } }

        

        static string TitleFor(string key, string title)
        {
            return key.IndexOf(':') < 0 ? S.BufferTitle(key) : title;
        }

        List<Item> View(Timeline b) { return b.View(_settings, MyServer); }

        // ---- signing in ----

        async void Start(object sender, EventArgs e)
        {
            Sounds.Play("startup");
            _list.Focus();
            _signIn = Storage.Load();
            // Telegram connects on its own, without waiting for Mastodon.
            if (_signIn == null) { if (Storage.LoadTelegram() == null) Speech.Say(S.Welcome); await ResumeTelegram(); }
            else { var mastodon = Connect(); await ResumeTelegram(); await mastodon; }
            if (!_settings.NoUpdateCheck) await CheckUpdate(false);
        }

        async Task Connect()
        {
            var api = _api = new Mastodon(_signIn.Server, _signIn.AccessToken);
            _me = null;
            _buffers.Clear();
            _current = null;
            var names = _settings.Buffers ?? new[] { "home", "mentions", "notifications", "messages" }.Select(k => new BufferName { Key = k }).ToList();
            if (!names.Any(n => n.Key == "home")) names.Insert(0, new BufferName { Key = "home" });
            foreach (var n in names) _buffers.Add(new Timeline(n.Key, TitleFor(n.Key, n.Title)));
            AddTelegramBuffer();
            // Opens on home, wherever you have moved it to, unless you asked to carry on where you were.
            var start = _settings.Resume ? _buffers.FirstOrDefault(b => b.Key == _settings.LastBuffer) : null;
            Switch(start ?? _buffers.First(b => b.Key == "home"), false);
            Speech.Say(S.Fetching);
            if (!await WhoAmI(api)) return;
            // A Telegram chat you left off in fills when Telegram connects, so there is nothing to report yet.
            await Fetch(_current, IsTelegram(_current));
            // The others fill quietly, so switching to them is quick.
            foreach (var b in _buffers.ToList())
                if (api == _api && !b.Loaded && (!IsTelegram(b) || _tg != null)) await Fetch(b, true);
            if (api == _api) { _timer.Start(); StartStream(api); }
        }

        // ---- Mastodon tells us when something new comes ----

        System.Threading.CancellationTokenSource _streamStop;
        readonly Timer _streamSoon = new Timer { Interval = 600 };
        readonly HashSet<string> _streamKinds = new HashSet<string>();

        /// <summary>Opens the server's live connection. What it announces is fetched at once, instead of at the next minute check.</summary>
        void StartStream(Mastodon api)
        {
            StopStream();
            var stop = _streamStop = new System.Threading.CancellationTokenSource();
            if (_streamSoon.Tag == null)
            {
                _streamSoon.Tag = "set";
                _streamSoon.Tick += async (s, e) => await StreamFetch();
            }
            var ignored = api.Stream(kind =>
            {
                try { BeginInvoke((Action)(() => { if (!stop.IsCancellationRequested) StreamEvent(kind); })); }
                catch (Exception) { }
            }, stop.Token);
        }

        void StopStream()
        {
            if (_streamStop != null) { _streamStop.Cancel(); _streamStop = null; }
            _streamSoon.Stop();
            _streamKinds.Clear();
        }

        void StreamEvent(string kind)
        {
            string buffer = kind == "notification" ? "notifications" : kind == "conversation" ? "messages" : "home";
            _streamKinds.Add(buffer);
            // Several things at once (a boost, then its notification) are fetched together.
            if (!_streamSoon.Enabled) _streamSoon.Start();
        }

        async Task StreamFetch()
        {
            _streamSoon.Stop();
            if (_streamKinds.Count == 0 || _api == null) return;
            if (_checking) { _streamSoon.Start(); return; }   // one is already looking: try again in a moment
            var kinds = _streamKinds.ToList();
            _streamKinds.Clear();
            await CheckForNew(b => kinds.Contains(b.Kind));
        }

        /// <summary>Learns whose account this is. Tried again later if the server can't be reached.</summary>
        async Task<bool> WhoAmI(Mastodon api)
        {
            if (_me != null) return true;
            try
            {
                var me = await api.Me();
                if (api != _api) return false;
                _me = me;
                Text = S.AppName + " - @" + me.Acct;
                _timer.Start();
            }
            catch (Exception ex) { if (api == _api) Failed(ex); return false; }
            try
            {
                var info = await api.Get<InstanceInfo>("/api/v2/instance");
                _canQuote = Mastodon.AtLeast(info.Version, 4, 5);
                ComposeDialog.Polls = info.Configuration != null && info.Configuration.Polls != null ? info.Configuration.Polls : new PollLimits();
                if (info.Configuration != null && info.Configuration.Statuses != null && info.Configuration.Statuses.MaxCharacters > 0)
                    _limit = info.Configuration.Statuses.MaxCharacters;
            }
            catch (Exception) { }   // the usual 500 will do
            return api == _api;
        }

        async void DoSignIn()
        {
            using (var d = new SignInDialog())
            {
                if (d.ShowDialog(DialogOwner) != DialogResult.OK) return;
                _signIn = d.Result;
            }
            try { Storage.Save(_signIn); }
            catch (Exception ex) { MessageBox.Show(this, S.Crash(ex.Message), S.AppName); }
            _settings.Buffers = null;
            _list.Focus();
            await Connect();
        }

        async void DoSignOut()
        {
            if (_signIn == null) { Speech.Say(S.NotSignedIn); return; }
            if (MessageBox.Show(this, S.SignOutQuestion, S.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            var api = _api;
            var old = _signIn;
            _timer.Stop();
            StopStream();
            _signIn = null; _api = null; _me = null;
            Storage.Forget();
            _settings.Buffers = null;
            SaveSettings();
            _buffers.Clear();
            _current = null;
            // Telegram stays: signing out of Mastodon doesn't touch it.
            AddTelegramBuffer();
            if (_buffers.Count > 0)
            {
                Switch(_buffers[0], false);
                if (_tg != null) await FetchTelegram(_buffers[0], true);
            }
            else { FillBufferList(); ShowList(false); }
            Text = S.AppName;
            Speech.Say(S.SignedOut);
            try { await api.Revoke(old); } catch (Exception) { }
        }

        void Failed(Exception ex)
        {
            Sounds.Play("error");
            var m = ex as MastodonException;
            Speech.Say(m != null && m.Code == 401 ? ex.Message : S.FetchFailed + ex.Message);
        }

        // ---- showing ----

        /// <summary>
        /// Makes the buffer list match, touching only what changed. Emptying and refilling it made the screen
        /// reader announce the last buffer every time you switched.
        /// </summary>
        /// <summary>
        /// The buffers on the side you're on: Mastodon's, or Telegram's. The two are kept apart; Control+Shift+T
        /// is the only way across. Left and Right, the buffer list and moving buffers all stay on this side.
        /// </summary>
        List<Timeline> Side
        {
            get
            {
                bool tg = IsTelegram(_current);
                return _buffers.Where(b => IsTelegram(b) == tg).ToList();
            }
        }

        void FillBufferList()
        {
            _showing = true;
            _bufferList.BeginUpdate();
            var rows = _bufferList.Items;
            var side = Side;
            // So a screen reader says which side's list this is.
            _bufferList.AccessibleName = IsTelegram(_current) ? S.TgBufferList : S.BufferList;
            for (int i = 0; i < side.Count; i++)
            {
                var title = side[i].Title;
                if (i >= rows.Count) rows.Add(title);
                else if ((string)rows[i] != title)
                {
                    if (i + 1 < rows.Count && (string)rows[i + 1] == title) rows.RemoveAt(i);   // one was dismissed
                    else rows[i] = title;
                }
            }
            while (rows.Count > side.Count) rows.RemoveAt(rows.Count - 1);
            int at = side.IndexOf(_current);
            if (_bufferList.SelectedIndex != at) _bufferList.SelectedIndex = at;
            _bufferList.EndUpdate();
            _showing = false;
        }

        void Switch(Timeline b, bool say)
        {
            if (_current != null) _current.Place = _list.SelectedItem as Item;
            _current = b;
            if (IsTelegram(b)) _lastTelegram = b; else _lastMastodon = b;
            FillBufferList();
            // A buffer that started empty and has had nothing new shows what was put away, instead of nothing.
            if (!IsTelegram(b)) b.RefillIfEmpty(View(b).Count);
            ShowList(false);
            if (_autoReadItem != null) Checked(_autoReadItem, S.MenuAutoRead, AutoReads(b));
            if (_startItem != null) Checked(_startItem, S.MenuClearStart, StartsEmpty(b));
            if (say) Speech.Say(S.SwitchedTo(b.Title, _list.Items.Count));
            MarkSeen(b);
        }

        void Step(int by)
        {
            var side = Side;
            if (side.Count == 0) return;
            int i = (side.IndexOf(_current) + by + side.Count) % side.Count;
            Switch(side[i], true);
        }

        /// <summary>
        /// Makes the list match the buffer, changing as little as possible so the screen reader isn't disturbed.
        /// You stay on the same row; a buffer seen for the first time starts at its newest.
        /// </summary>
        void ShowList(bool keep)
        {
            var wanted = _current == null ? new List<Item>() : View(_current);
            var selected = keep ? _list.SelectedItem as Item : (_current == null ? null : _current.Place);
            int top = _list.TopIndex;
            // Named first: the screen reader reads the list's name as its rows change, and it has to be the new buffer's.
            _listLabel.Text = _current == null ? "" : _current.Title;
            if (_list.AccessibleName != _listLabel.Text) _list.AccessibleName = _listLabel.Text;
            _showing = true;
            _list.BeginUpdate();
            if (!keep) _list.Items.Clear();
            var set = new HashSet<Item>(wanted);
            for (int i = _list.Items.Count - 1; i >= 0; i--)
                if (!set.Contains((Item)_list.Items[i])) _list.Items.RemoveAt(i);
            for (int i = 0; i < wanted.Count; i++)
                if (i >= _list.Items.Count || _list.Items[i] != wanted[i]) _list.Items.Insert(i, wanted[i]);
            while (_list.Items.Count > wanted.Count) _list.Items.RemoveAt(_list.Items.Count - 1);
            if (wanted.Count > 0)
            {
                int at = selected == null ? -1 : wanted.IndexOf(selected);
                if (at < 0)
                {
                    bool newestFirst = _current.Kind != "thread";
                    at = _settings.NewestAtBottom == newestFirst ? wanted.Count - 1 : 0;
                }
                if (_list.SelectedIndex != at) _list.SelectedIndex = at;
                if (keep && top < _list.Items.Count && _list.SelectedItem != selected) _list.TopIndex = top;
            }
            _list.EndUpdate();
            _showing = false;
            ShowSelected();
        }

        void ShowSelected()
        {
            var item = _list.SelectedItem as Item;
            var text = item == null ? "" : item.Full(DateTime.UtcNow);
            if (_full.Text != text) _full.Text = text;
            ShowPicture(item);
            // A little sound when you land on a post or message with a picture, audio, a video or a voice message
            // (once, not on every refresh).
            var post = item == null ? null : item.Post;
            var message = item == null ? null : item.Message;
            var id = post != null ? post.Id : message != null ? message.ChatKey + "/" + message.Id : null;
            if (id != _soundedPost)
            {
                _soundedPost = id;
                if (message != null && message.Sponsored) TgSponsoredShown(message);
                var kind = message != null ? MessageSound(message) : PostText.MediaKind(post);
                if (kind != null) Sounds.Play(kind);
            }
        }

        string _soundedPost;

        void ShowPicture(Item item)
        {
            var post = item == null ? null : item.Post;
            Media picture = null;
            // Never before you've chosen to look: not behind a content warning or a sensitive mark.
            if (!InlinePictures && !_settings.NoPictures && post != null && post.Attachments != null && !post.Sensitive && string.IsNullOrWhiteSpace(post.SpoilerText))
                picture = post.Attachments.FirstOrDefault(m => m.PreviewUrl != null && m.PreviewUrl.StartsWith("https://"));
            if (picture == null && _settings.Fun && !_settings.NoPictures)
            {
                // Fun mode: a dog when there is no picture to show. Asleep when nothing is selected.
                bool sleepy = item == null;
                if ((string)_picture.Tag != (sleepy ? "dog-sleepy" : "dog-happy"))
                {
                    _picture.Tag = sleepy ? "dog-sleepy" : "dog-happy";
                    var old = _picture.Image;
                    _picture.Image = Look.Dog(220, sleepy);
                    if (old != null) old.Dispose();
                }
                _picture.AccessibleName = sleepy ? S.DogSleepy : S.DogHappy;
                _picture.Visible = true;
                return;
            }
            if (picture == null) { _picture.Visible = false; _picture.Tag = null; return; }
            _picture.Visible = true;
            _picture.AccessibleName = picture.Description ?? S.NoDescription;
            if ((string)_picture.Tag == picture.PreviewUrl) return;
            _picture.Tag = picture.PreviewUrl;
            _picture.Image = null;
            _picture.LoadAsync(picture.PreviewUrl);
        }

        /// <summary>Shift+Enter: the whole post, even when Enter would play it.</summary>
        // The any-program key, pressed from somewhere else: there is nothing to focus, so the post is read out.
        void SayPost()
        {
            var item = _list.SelectedItem as Item;
            Speech.Say(item == null ? S.NothingHere : item.Full(DateTime.UtcNow));
        }

        void ReadFull()
        {
            var item = _list.SelectedItem as Item;
            if (item == null || item.Chat != null || item.Tag != null || IsTgSearch(_current)) { ReadSelected(); return; }
            _full.Focus();
            _full.Select(0, 0);
        }

        /// <summary>Enter: opens what the row is, and plays its sound or video.</summary>
        void ReadSelected()
        {
            var item = _list.SelectedItem as Item;
            if (item == null) { Speech.Say(_signIn == null && !IsTelegram(_current) ? S.NotSignedIn : S.NothingHere); return; }
            if (IsTgSearch(_current)) { OpenTgResult(item); return; }
            if (item.Chat != null) { OpenChat(item.Chat); return; }
            if (item.Tag != null) { OpenTag(item.Tag.Name); return; }
            if (IsTelegram(_current) && TgEnter(item)) return;
            // Behind a content warning, Enter reads first: nothing plays until you have heard the warning.
            var post = item.Post;
            var kind = PostText.MediaKind(post);
            if ((kind == "audio" || kind == "video") && string.IsNullOrWhiteSpace(post.SpoilerText)) { ShowMedia(true); return; }
            _full.Focus();
            _full.Select(0, 0);
        }

        /// <summary>
        /// Writes every line of the list again, so times and words are right. The list otherwise keeps
        /// the words it was first given. You stay on the same row.
        /// </summary>
        void Redraw()
        {
            if (_current != null) _current.Place = _list.SelectedItem as Item;
            ShowList(false);
        }

        // ---- opening and closing ----

        void RememberBuffers()
        {
            // Conversations and searches are for now; they aren't brought back next time.
            _settings.Buffers = _buffers.Where(b => b.Kind != "thread" && b.Kind != "search" && !IsTgSearch(b))
                .Select(b => new BufferName { Key = b.Key, Title = b.RawTitle }).ToList();
            SaveSettings();
        }

        /// <summary>
        /// Mastodon buffers open only from Mastodon. In Telegram this says to go back first, so you never
        /// land in Mastodon by surprise. True if you're on the Mastodon side.
        /// </summary>
        bool OnMastodon()
        {
            if (!IsTelegram(_current)) return true;
            Speech.Say(S.TgGoBackFirst);
            return false;
        }

        async void Open(string key, string title)
        {
            if (!OnMastodon()) return;
            if (_api == null) { Speech.Say(S.NotSignedIn); return; }
            var b = _buffers.FirstOrDefault(x => x.Key == key);
            if (b == null)
            {
                b = new Timeline(key, TitleFor(key, title));
                _buffers.Add(b);
                RememberBuffers();
                Sounds.Play("open");
            }
            Switch(b, true);
            _list.Focus();
            if (!b.Loaded) await Fetch(b);
        }

        void Dismiss()
        {
            if (_current == null) return;
            if (_current.Kind == "home") { Speech.Say(S.CannotDismissHome); return; }
            var side = Side;
            var gone = _current;
            int i = side.IndexOf(gone);
            side.Remove(gone);
            Timeline next;
            if (side.Count > 0) next = side[Math.Min(i, side.Count - 1)];
            // The last Telegram buffer gone: back to Mastodon, the only time you cross without Control+Shift+T.
            else if (IsTelegram(gone)) next = _buffers.Contains(_lastMastodon) ? _lastMastodon : _buffers.FirstOrDefault(x => !IsTelegram(x));
            else next = null;
            if (next == null) { Speech.Say(S.CannotDismissOnly); return; }
            _buffers.Remove(gone);
            _current = null;
            Switch(next, false);
            RememberBuffers();
            Sounds.Play("dismiss");
            Speech.Say(S.Dismissed(gone.Title) + " " + S.SwitchedTo(_current.Title, _list.Items.Count));
        }

        /// <summary>Moves the buffer you're in one place up or down the list. The order is remembered.</summary>
        void MoveBuffer(int by)
        {
            if (_current == null) return;
            // Moves within this side: it swaps places with its neighbour on this side, wherever that is in the whole list.
            var side = Side;
            int i = side.IndexOf(_current), j = i + by;
            if (j < 0 || j >= side.Count) { Speech.Say(by < 0 ? S.AlreadyFirst : S.AlreadyLast); return; }
            var other = side[j];
            int a = _buffers.IndexOf(_current), b = _buffers.IndexOf(other);
            _buffers[a] = other;
            _buffers[b] = _current;
            _showing = true;
            _bufferList.Items.RemoveAt(i);
            _bufferList.Items.Insert(j, _current.Title);
            _bufferList.SelectedIndex = j;
            _showing = false;
            RememberBuffers();
            Speech.Say(S.Moved(_current.Title, j + 1, side.Count));
        }

        void ClearBuffer()
        {
            if (_current == null) return;
            _current.Clear();
            ShowList(false);
            Speech.Say(S.Cleared(_current.Title));
        }

        // ---- fetching ----

        /// <summary>Gets new things for one buffer. Quiet means no speech unless auto-read is on.</summary>
        async Task<List<Item>> Fetch(Timeline b, bool quiet = false)
        {
            var nothing = new List<Item>();
            if (IsTelegram(b)) return await FetchTelegram(b, quiet);
            if (_api == null || b == null) { if (!quiet) Speech.Say(S.NotSignedIn); return nothing; }
            if (b.Busy) { if (!quiet) Speech.Say(S.Busy); return nothing; }
            var api = _api;
            b.Busy = true;
            try
            {
                if (!await WhoAmI(api)) return nothing;
                bool first = !b.Loaded;
                var fresh = await b.Load(api, _me.Id, !quiet);
                if (api != _api || !_buffers.Contains(b)) return nothing;
                // Chosen buffers open empty: what was there at start is put away, and only newer things show.
                if (!b.StartChecked)
                {
                    b.StartChecked = true;
                    if (first && StartsEmpty(b))
                    {
                        b.StartEmpty();
                        fresh = new List<Item>();
                        // Opening on it: it would be blank, so what was put away shows straight away.
                        if (b == _current && b.RefillIfEmpty(0)) fresh = new List<Item>(b.All);
                    }
                }
                // Before the list is first shown, go back to where you were.
                bool found = first && await FindPlace(b, api);
                if (api != _api || !_buffers.Contains(b)) return nothing;
                var shown = View(b);
                var visible = fresh.Where(shown.Contains).ToList();
                if (b == _current)
                {
                    if (found) ShowList(false);
                    else if (quiet) ShowList(true);
                    else
                    {
                        _current.Place = _list.SelectedItem as Item;
                        ShowList(false);
                    }
                }
                if (!quiet)
                    Speech.Say(first ? (visible.Count == 0 ? S.NothingHere : S.Loaded(visible.Count))
                                     : visible.Count == 0 ? S.NothingNew : S.NewItems(visible.Count, b.Title));
                // Only when you asked: automatic checks have their own sounds, and a new buffer has just made one.
                if (!quiet && !first && visible.Count > 0) Sounds.Play("update");
                if (!first && AutoReads(b)) ReadAloud(b, visible);
                return first ? nothing : visible;
            }
            catch (Exception ex)
            {
                if (api == _api && !quiet) Failed(ex);
                return nothing;
            }
            finally { b.Busy = false; }
        }

        // ---- where you left off ----

        // Places still to be gone back to, from last time.
        Dictionary<string, string> _resume;

        Dictionary<string, string> ResumePlaces
        {
            get
            {
                if (_resume == null)
                {
                    _resume = new Dictionary<string, string>();
                    if (_settings.Resume && _settings.Places != null)
                        foreach (var p in _settings.Places)
                            if (p.Buffer != null && p.Row != null) _resume[p.Buffer] = p.Row;
                }
                return _resume;
            }
        }

        /// <summary>The row to be on: the one remembered, or if that one is hidden now, the next one shown.</summary>
        bool PlaceOn(Timeline b, string row)
        {
            int at = b.All.FindIndex(i => i.Id == row);
            if (at < 0) return false;
            var shown = new HashSet<Item>(View(b));
            var item = b.All.Skip(at).FirstOrDefault(shown.Contains) ?? b.All.Take(at).LastOrDefault(shown.Contains);
            if (item == null) return false;
            b.Place = item;
            return true;
        }

        /// <summary>Gets older posts, a few pages at most, until the one you were on turns up.</summary>
        async Task<bool> FindPlace(Timeline b, Mastodon api)
        {
            string row;
            if (!ResumePlaces.TryGetValue(b.Key, out row) || StartsEmpty(b)) return false;
            ResumePlaces.Remove(b.Key);
            try
            {
                for (int page = 0; page < 10 && b.IsStream && b.All.All(i => i.Id != row); page++)
                    if ((await b.LoadOlder(api)).Count == 0) break;
            }
            catch (Exception) { }   // what has been fetched is still shown
            if (PlaceOn(b, row)) return true;
            if (b == _current) Speech.Say(S.PlaceNotFound);
            return false;
        }

        void RememberPlaces()
        {
            if (!_settings.Resume || _current == null) return;
            _current.Place = _list.SelectedItem as Item;
            var places = (_settings.Places ?? new List<SavedPlace>()).Where(p => _buffers.Any(b => b.Key == p.Buffer)).ToList();
            foreach (var b in _buffers.Where(x => x.Kind != "thread" && x.Kind != "search" && x.Place != null))
            {
                places.RemoveAll(p => p.Buffer == b.Key);
                places.Add(new SavedPlace { Buffer = b.Key, Row = b.Place.Id });
            }
            _settings.Places = places;
            if (_current.Kind != "thread" && _current.Kind != "search") _settings.LastBuffer = _current.Key;
            SaveSettings();
        }

        // ---- settings ----

        void EditSettings()
        {
            var size = _settings.TextSize;
            using (var d = new SettingsDialog(_settings))
                if (d.ShowDialog(DialogOwner) != DialogResult.OK)
                {
                    // Filters and sounds are their own windows: what you changed there stays.
                    SaveSettings();
                    ApplyKeys(false);
                    Redraw();
                    return;
                }
            S.Fun = _settings.Fun;
            Emoji.Hide = _settings.NoEmojis;
            Look.High = _settings.HighContrast;
            if (_settings.TextSize != size) ApplyTextSize();
            Look.Theme(this);
            if (!_settings.Resume) { _settings.Places = null; _settings.LastBuffer = null; }
            SaveSettings();
            ApplyKeys(false);
            int at = _list.SelectedIndex;
            var was = _list.SelectedItem as Item;
            Retitle();
            if (was != null && !_list.Items.Contains(was) && _list.Items.Count > 0)
                _list.SelectedIndex = Math.Max(0, Math.Min(at, _list.Items.Count - 1));
            MenuChanged();
            Speech.Say(S.SettingsSaved);
        }

        async void FetchOlder()
        {
            var b = _current;
            if (IsTelegram(b)) { FetchOlderTelegram(b); return; }
            if (_api == null || b == null) { Speech.Say(S.NotSignedIn); return; }
            if (!b.Loaded) { await Fetch(b); return; }
            if (b.Busy) { Speech.Say(S.Busy); return; }
            var api = _api;
            b.Busy = true;
            try
            {
                var older = await b.LoadOlder(api);
                if (api != _api) return;
                var shown = View(b);
                int count = older.Count(shown.Contains);
                if (b == _current) ShowList(true);
                if (count > 0) Sounds.Play("update");
                Speech.Say(count == 0 ? S.NoOlder : S.OlderItems(count));
            }
            catch (Exception ex) { if (api == _api) Failed(ex); }
            finally { b.Busy = false; }
        }

        /// <summary>Every minute: look for new things, and play one sound for the most important kind.</summary>
        async Task CheckForNew(Func<Timeline, bool> only = null)
        {
            if (_checking || _settings.NoAutoFetch || _api == null) return;
            _checking = true;
            try
            {
                var found = new HashSet<string>();
                // Telegram sends new things by itself, so it isn't asked.
                foreach (var b in _buffers.Where(x => !IsTelegram(x) && (only == null || only(x))).ToList())
                {
                    var fresh = await Fetch(b, true);
                    if (fresh.Count == 0) continue;
                    if (b.Kind == "messages") found.Add("message");
                    else if (fresh.Any(i => i.Notification != null && i.Notification.Type == "mention")) found.Add("mention");
                    else if (b.Kind == "notifications") found.Add("notification");
                    else if (b.Kind == "thread" || b.Kind == "search") found.Add("update");
                    // These mostly change because of something you did, so they update without a sound.
                    else if (b.IsStream) found.Add("newpost");
                }
                var sound = new[] { "message", "mention", "notification", "newpost", "update" }.FirstOrDefault(found.Contains);
                if (sound != null) Sounds.Play(sound);
                await CheckQuotes();
            }
            finally { _checking = false; }
        }

        /// <summary>
        /// A quote of someone on another server shows as not approved until their server answers, usually within
        /// seconds. The post was fetched before that, so ask about those again.
        /// </summary>
        async Task CheckQuotes()
        {
            var api = _api;
            if (api == null) return;
            var waiting = _buffers.SelectMany(x => x.All).Select(i => i.Post)
                .Where(p => p != null && p.Quote != null && p.Quote.State == "pending" && Recent(p))
                .ToList();
            bool changed = false;
            foreach (var same in waiting.GroupBy(p => p.Id).Take(5))
            {
                var now = await api.GetStatus(same.Key);
                if (api != _api) return;
                if (now == null || now.Quote == null || now.Quote.State == "pending") continue;
                foreach (var p in same) p.Quote = now.Quote;
                changed = true;
            }
            if (changed) RedrawInPlace();
        }

        static bool Recent(Status p)
        {
            DateTime when;
            return DateTime.TryParse(p.CreatedAt, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal, out when)
                && DateTime.UtcNow - when < TimeSpan.FromDays(2);
        }

        // ---- auto-read ----

        bool StartsEmpty(Timeline b) { return b != null && _settings.ClearAtStart != null && _settings.ClearAtStart.Contains(b.Key); }

        void ToggleStartEmpty()
        {
            if (_current == null) { Speech.Say(S.NotSignedIn); return; }
            if (_settings.ClearAtStart == null) _settings.ClearAtStart = new List<string>();
            bool on = !_settings.ClearAtStart.Remove(_current.Key);
            if (on) _settings.ClearAtStart.Add(_current.Key);
            SaveSettings();
            MenuChanged();
            var name = S.ClearStartName + _current.Title;
            Speech.Say(on ? S.On(name) : S.Off(name));
        }

        bool AutoReads(Timeline b) { return b != null && _settings.AutoRead != null && _settings.AutoRead.Contains(b.Key); }

        void ToggleAutoRead()
        {
            if (_current == null) { Speech.Say(S.NotSignedIn); return; }
            if (_settings.AutoRead == null) _settings.AutoRead = new List<string>();
            bool on = !_settings.AutoRead.Remove(_current.Key);
            if (on) _settings.AutoRead.Add(_current.Key);
            SaveSettings();
            MenuChanged();
            var name = "Auto-read for " + _current.Title;
            Speech.Say(on ? S.On(name) : S.Off(name));
        }

        /// <summary>Reads new things, oldest first. Sound and video are only mentioned, never played.</summary>
        void ReadAloud(Timeline b, List<Item> fresh)
        {
            if (fresh.Count == 0) return;
            var oldestFirst = Enumerable.Reverse(fresh).ToList();
            var now = DateTime.UtcNow;
            var words = b.Title + ". " + string.Join(". ", oldestFirst.Take(MostRead).Select(i => i.Line(now)));
            if (fresh.Count > MostRead) words += ". " + S.AndMore(fresh.Count - MostRead);
            Speech.Say(words);
        }

        // ---- choices ----

        void SetOrder(bool newestAtBottom)
        {
            var selected = _list.SelectedItem as Item;
            _settings.NewestAtBottom = newestAtBottom;
            if (_current != null) _current.Place = selected;
            ShowList(false);
            Speech.Say(newestAtBottom ? S.NowNewestBottom : S.NowNewestTop);
            SaveSettings();
            MenuChanged();
        }

        void SetTimes(TimeStyle style)
        {
            _settings.Times = (int)style;
            Redraw();
            Speech.Say(style == TimeStyle.Ago ? S.NowTimeAgo : style == TimeStyle.Clock ? S.NowTimeClock : S.NowTimeBoth);
            SaveSettings();
            MenuChanged();
        }

        void EditFilters()
        {
            using (var d = new FiltersDialog(_settings)) d.ShowDialog(DialogOwner);
            SaveSettings();
            Redraw();
        }

        void Retitle()
        {
            foreach (var b in _buffers) b.Title = TitleFor(b.Key, b.RawTitle);
            FillBufferList();
            Redraw();
        }

        void SaveSettings()
        {
            try { Storage.SaveSettings(_settings); }
            catch (Exception ex) { MessageBox.Show(this, S.Crash(ex.Message), S.AppName); }
        }
    }
}
