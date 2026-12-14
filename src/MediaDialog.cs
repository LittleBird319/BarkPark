// Bark Park - viewing pictures and playing sound and video. Nothing plays until you ask.
// Playing: the file is fetched to a temporary folder and played with Windows' own media command interface (winmm).
// If that can't play it, the default player on your computer opens it instead.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BarkPark
{
    class MediaDialog : Dialog
    {
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        static extern int mciSendString(string command, StringBuilder reply, int replySize, IntPtr callback);
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        static extern bool mciGetErrorString(int error, StringBuilder text, int size);

        readonly List<Media> _media;
        readonly ListBox _list = new ListBox { Height = 60 };
        readonly TextBox _description = new TextBox { Multiline = true, ReadOnly = true, Height = 60, ScrollBars = ScrollBars.Vertical };
        readonly Panel _screen = new Panel { Height = 260 };
        readonly PictureBox _picture = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom };
        readonly NumericUpDown _volume = new NumericUpDown { Minimum = 0, Maximum = 100, Increment = 10, Value = 80 };
        readonly Button _play, _back, _ahead;
        readonly Timer _watch = new Timer { Interval = 500 };
        readonly Dictionary<string, string> _files = new Dictionary<string, string>();
        readonly string _folder = Path.Combine(Path.GetTempPath(), "Bark Park media");
        const string Alias = "barkparkmedia";
        bool _playing, _open, _busy;
        Uri _address;
        // For files that aren't at a web address (Telegram): fetches one to the folder given.
        readonly Func<Media, string, Task<string>> _get;
        readonly Action _played;

        static readonly int[] Speeds = { 100, 150, 200 };
        readonly ComboBox _speed = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        readonly Action<int> _speedChosen;
        /// <summary>The file at normal speed, and how much faster the file that is open has been made.</summary>
        string _base;
        int _stretched = 100;

        int Percent { get { return Speeds[Math.Max(0, _speed.SelectedIndex)]; } }

        public MediaDialog(List<Media> media, Func<Media, string, Task<string>> get = null, bool playNow = false, Action played = null,
            int speed = 100, Action<int> speedChosen = null)
            : base(S.MediaTitle, 520, 650)
        {
            _media = media;
            _get = get;
            _played = played;
            for (int i = 0; i < media.Count; i++)
                _list.Items.Add((i + 1) + ". " + media[i].Type + ": " + Described(media[i]));
            Add(_list, S.MediaList);
            Add(_description, S.PostText);
            _description.AccessibleName = "Description";
            _screen.Controls.Add(_picture);
            Add(_screen);
            _play = Button(S.PlayButton, (s, e) => PlayPause());
            _back = Button(S.BackButton, (s, e) => Skip(-10));
            _ahead = Button(S.AheadButton, (s, e) => Skip(10));
            Buttons(_play, _back, _ahead);
            foreach (var s in Speeds) _speed.Items.Add(S.TgSpeedName(s));
            _speed.SelectedIndex = Math.Max(0, Array.IndexOf(Speeds, speed));
            _speedChosen = speedChosen;
            Add(_speed, S.SpeedLabel);
            Add(_volume, S.VideoVolume);
            var browser = Button(S.BrowserButton, (s, e) => Browse());
            var close = Button(S.CloseButton, null, DialogResult.Cancel);
            if (get == null) Buttons(browser, close); else Buttons(close);
            CancelButton = close;
            _volume.ValueChanged += (s, e) => Volume();
            _watch.Tick += (s, e) => Watch();
            _list.SelectedIndexChanged += (s, e) => ShowSelected();
            // Start on the sound or video, if there is one.
            _list.SelectedIndex = Math.Max(0, media.FindIndex(x => x.Type != "image"));
            _speed.SelectedIndexChanged += (s, e) => SpeedChanged();
            if (playNow && !IsPicture) Shown += (s, e) => { _play.Focus(); PlayPause(); };
            FormClosed += (s, e) => { _watch.Stop(); Stop(); try { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); } catch (Exception) { } };
        }

        static string Described(Media m) { return string.IsNullOrWhiteSpace(m.Description) ? S.NoDescription : PostText.OneLine(m.Description); }

        static Uri Web(string address)
        {
            Uri u;
            return Uri.TryCreate(address, UriKind.Absolute, out u) && (u.Scheme == "https" || u.Scheme == "http") ? u : null;
        }

        Media Current { get { return _list.SelectedIndex < 0 ? null : _media[_list.SelectedIndex]; } }

        // ---- the media command interface ----

        static string Say(string command, out int error)
        {
            var reply = new StringBuilder(128);
            error = mciSendString(command, reply, reply.Capacity, IntPtr.Zero);
            return reply.ToString();
        }

        static string Reason(int error)
        {
            var text = new StringBuilder(256);
            return mciGetErrorString(error, text, text.Capacity) ? text.ToString() : "error " + error;
        }

        static string Ask(string command) { int e; return Say(command, out e); }

        void Stop()
        {
            _playing = false;
            if (!_open) return;
            _open = false;
            Ask("close " + Alias);
        }

        void Volume()
        {
            if (_open) Ask("setaudio " + Alias + " volume to " + (int)(_volume.Value * 10));
        }

        /// <summary>When a file reaches its end, it goes back to the start, ready to play again.</summary>
        void Watch()
        {
            if (!_open || !_playing) return;
            if (Ask("status " + Alias + " mode") == "stopped") { _playing = false; Ask("seek " + Alias + " to start"); }
        }

        bool IsPicture { get { var m = Current; return m != null && m.Type == "image"; } }

        void ShowSelected()
        {
            var m = Current;
            if (m == null) return;
            Stop();
            _description.Text = Described(m);
            bool picture = m.Type == "image";
            _picture.Visible = picture;
            _play.Enabled = _back.Enabled = _ahead.Enabled = _speed.Enabled = !picture;
            if (_get != null) { if (picture) ShowFetched(m); return; }
            var address = _address = Web(m.Url) ?? Web(m.RemoteUrl);
            if (address == null) return;
            if (picture) _picture.LoadAsync((Web(m.PreviewUrl) ?? address).AbsoluteUri);
        }

        /// <summary>Nothing to play yet: the server may still be processing a file that was just uploaded.</summary>
        bool NotReady()
        {
            if (_get != null || _address != null) return false;
            Speech.Say(S.MediaNotReady);
            return true;
        }

        void Record(string text)
        {
            try
            {
                var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Bark Park");
                Directory.CreateDirectory(folder);
                File.AppendAllText(Path.Combine(folder, "errors.txt"), DateTime.Now + "\r\n" + text + "\r\n\r\n");
            }
            catch (Exception) { }
        }

        async void ShowFetched(Media m)
        {
            try
            {
                var path = await Fetch();
                if (!IsDisposed && Current == m) _picture.Image = Image.FromStream(new MemoryStream(File.ReadAllBytes(path)));
            }
            catch (Exception ex) { Record(ex.ToString()); if (!IsDisposed) Speech.Say(S.MediaFailedBecause("", ex.Message)); }
        }

        async Task<string> Fetch()
        {
            string have;
            var m = Current;
            var key = _get != null ? m.Id : _address.AbsoluteUri;
            if (_files.TryGetValue(key, out have) && File.Exists(have)) return have;
            Directory.CreateDirectory(_folder);
            if (_get != null)
            {
                Speech.Say(S.MediaGetting);
                var file = await _get(m, _folder);
                var got = await Task.Run(() => MediaFiles.Playback(file));
                _files[key] = got;
                return got;
            }
            var ext = MediaFiles.Extension(Path.GetExtension(_address.AbsolutePath), m.Type);
            var path = Path.Combine(_folder, "file" + _files.Count + ext);
            Speech.Say(S.MediaGetting);
            using (var web = new HttpClient { Timeout = TimeSpan.FromMinutes(5) })
            using (var response = await web.GetAsync(_address, HttpCompletionOption.ResponseHeadersRead))
            {
                response.EnsureSuccessStatusCode();
                using (var to = File.Create(path))
                    await (await response.Content.ReadAsStreamAsync()).CopyToAsync(to);
            }
            var saved = path;
            path = await Task.Run(() => MediaFiles.Playback(saved));
            _files[key] = path;
            return path;
        }

        bool Open(string path)
        {
            Stop();
            int error;
            var video = Current != null && (Current.Type == "video" || Current.Type == "gifv");
            // As "mpegvideo" a .wav obeys the volume box too.
            var as_ = path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) ? " type mpegvideo" : "";
            Say("open \"" + path + "\"" + as_ + " alias " + Alias + (video ? " style child parent " + _screen.Handle.ToInt64() : ""), out error);
            if (error != 0) { Record("Could not open " + path + ": " + Reason(error)); return false; }
            _open = true;
            Ask("set " + Alias + " time format milliseconds");
            if (video) Ask("put " + Alias + " destination at 0 0 " + _screen.ClientSize.Width + " " + _screen.ClientSize.Height);
            Volume();
            if (Percent != _stretched && _stretched == 100)
            {
                Say("set " + Alias + " speed " + Percent * 10, out error);
                if (error != 0) Speech.Say(S.SpeedNotHere);
            }
            return true;
        }

        /// <summary>A new speed: carry on from the same moment.</summary>
        async void SpeedChanged()
        {
            if (_speedChosen != null) _speedChosen(Percent);
            Speech.Say(S.PlayingAt(S.TgSpeedName(Percent)));
            if (!_open || _busy || _base == null) return;
            bool was = _playing;
            try
            {
                _busy = true;
                long at;
                long.TryParse(Ask("status " + Alias + " position"), out at);
                // Where that is in the recording at normal speed.
                double moment = at * _stretched / 100.0;
                var path = await Prepare(_base);
                if (IsDisposed || !Open(path)) return;
                Ask("seek " + Alias + " to " + (long)(moment * 100 / _stretched));
                if (was) { Ask("play " + Alias); _playing = true; _watch.Start(); }
            }
            catch (Exception ex) { Record(ex.ToString()); }
            finally { _busy = false; }
        }

        async Task<string> Prepare(string path)
        {
            int percent = Percent, stretched = 100;
            var ready = await Task.Run(() => MediaFiles.ForSpeed(path, percent, out stretched));
            _stretched = stretched;
            return ready;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (!IsPicture)
            {
                if (keyData == (Keys.Control | Keys.Left)) { Skip(-10); return true; }
                if (keyData == (Keys.Control | Keys.Right)) { Skip(10); return true; }
                if (keyData == (Keys.Control | Keys.Space)) { PlayPause(); return true; }
                if (keyData == (Keys.Control | Keys.Shift | Keys.X)) { _speed.SelectedIndex = (_speed.SelectedIndex + 1) % Speeds.Length; return true; }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        async void PlayPause()
        {
            if (NotReady() || _busy) return;
            try
            {
                if (_open && _playing) { Ask("pause " + Alias); _playing = false; Speech.Say(S.MediaPaused); return; }
                if (_open) { Ask("play " + Alias); _playing = true; _watch.Start(); return; }
                _busy = true;
                _base = await Fetch();
                if (IsDisposed) return;
                var path = await Prepare(_base);
                if (IsDisposed) return;
                int error = 0;
                if (Open(path)) { Say("play " + Alias, out error); if (error == 0) { _playing = true; _watch.Start(); if (_played != null) _played(); return; } Record("Could not play " + path + ": " + Reason(error)); Stop(); }
                // Windows' own player can't do it: the player you have on your computer will.
                Speech.Say(S.MediaDefaultPlayer);
                if (_played != null) _played();
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Record(ex.ToString());
                Speech.Say(S.MediaFailedBecause("", ex.Message));
            }
            finally { _busy = false; }
        }

        void Skip(int seconds)
        {
            if (NotReady() || !_open) return;
            long at, length;
            if (!long.TryParse(Ask("status " + Alias + " position"), out at)) return;
            if (!long.TryParse(Ask("status " + Alias + " length"), out length)) length = long.MaxValue;
            var to = Math.Max(0, Math.Min(length, at + seconds * 1000L));
            Ask("seek " + Alias + " to " + to);
            if (_playing) Ask("play " + Alias);
        }

        void Browse()
        {
            var m = Current;
            var address = m == null ? null : Web(m.Url) ?? Web(m.RemoteUrl);
            if (address != null) Process.Start(new ProcessStartInfo(address.AbsoluteUri) { UseShellExecute = true });
        }
    }
}
