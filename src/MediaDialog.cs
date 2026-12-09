// Bark Park - viewing pictures and playing sound and video. Nothing plays until you ask.
// Playing uses the player built into Windows (WPF's MediaElement), loaded only when this window opens.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace BarkPark
{
    class MediaDialog : Dialog
    {
        readonly List<Media> _media;
        readonly ListBox _list = new ListBox { Height = 60 };
        readonly TextBox _description = new TextBox { Multiline = true, ReadOnly = true, Height = 60, ScrollBars = ScrollBars.Vertical };
        readonly Panel _screen = new Panel { Height = 260 };
        readonly PictureBox _picture = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom };
        const string Wpf = ", Version=4.0.0.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35";
        readonly Control _host;
        readonly dynamic _player;
        readonly NumericUpDown _volume = new NumericUpDown { Minimum = 0, Maximum = 100, Increment = 10, Value = 80 };
        readonly Button _play, _back, _ahead;
        bool _playing;
        Uri _address;

        public MediaDialog(List<Media> media) : base(S.MediaTitle, 520, 600)
        {
            _media = media;
            for (int i = 0; i < media.Count; i++)
                _list.Items.Add((i + 1) + ". " + media[i].Type + ": " + Described(media[i]));
            Add(_list, S.MediaList);
            Add(_description, S.PostText);
            _description.AccessibleName = "Description";
            _host = (Control)Create("System.Windows.Forms.Integration.ElementHost, WindowsFormsIntegration");
            _host.Dock = DockStyle.Fill;
            _host.TabStop = false;
            object player = Create("System.Windows.Controls.MediaElement, PresentationFramework");
            Set(player, "LoadedBehavior", "Manual");
            Set(player, "UnloadedBehavior", "Close");
            _player = player;
            _screen.Controls.Add(_picture);
            _screen.Controls.Add(_host);
            Add(_screen);
            _host.GetType().GetProperty("Child").SetValue(_host, player, null);
            _play = Button(S.PlayButton, (s, e) => PlayPause());
            _back = Button(S.BackButton, (s, e) => Skip(-10));
            _ahead = Button(S.AheadButton, (s, e) => Skip(10));
            Buttons(_play, _back, _ahead);
            Add(_volume, S.VideoVolume);
            var browser = Button(S.BrowserButton, (s, e) => Browse());
            var close = Button(S.CloseButton, null, DialogResult.Cancel);
            Buttons(browser, close);
            CancelButton = close;
            _player.Volume = 0.8;
            _volume.ValueChanged += (s, e) => _player.Volume = (double)_volume.Value / 100;
            On(player, "MediaEnded", "Ended");
            On(player, "MediaFailed", "Broke");
            _list.SelectedIndexChanged += (s, e) => ShowSelected();
            _list.SelectedIndex = 0;
            FormClosed += (s, e) => { try { _player.Close(); } catch (Exception) { } };
        }

        static object Create(string type) { return Activator.CreateInstance(Type.GetType(type + Wpf, true)); }

        static void Set(object target, string property, string value)
        {
            var p = target.GetType().GetProperty(property);
            p.SetValue(target, Enum.Parse(p.PropertyType, value), null);
        }

        void On(object target, string name, string method)
        {
            var e = target.GetType().GetEvent(name);
            var handler = Delegate.CreateDelegate(e.EventHandlerType, this,
                typeof(MediaDialog).GetMethod(method, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance));
            e.AddEventHandler(target, handler);
        }

        void Ended(object sender, EventArgs e) { try { _player.Stop(); } catch (Exception) { } _playing = false; }
        void Broke(object sender, EventArgs e)
        {
            _playing = false;
            string why = "";
            try { dynamic args = e; Exception inner = args.ErrorException; if (inner != null) why = inner.Message; } catch (Exception) { }
            var kind = _address == null ? "" : System.IO.Path.GetExtension(_address.AbsolutePath).TrimStart('.');
            Record("The player could not open " + (_address == null ? "(no address)" : _address.AbsoluteUri) + ": " + why);
            Speech.Say(S.MediaFailedBecause(kind, why));
        }

        static void Record(string text)
        {
            try
            {
                var folder = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Bark Park");
                System.IO.Directory.CreateDirectory(folder);
                System.IO.File.AppendAllText(System.IO.Path.Combine(folder, "errors.txt"), DateTime.Now + "\r\n" + text + "\r\n\r\n");
            }
            catch (Exception) { }
        }

        static string Described(Media m) { return string.IsNullOrWhiteSpace(m.Description) ? S.NoDescription : PostText.OneLine(m.Description); }

        static Uri Web(string address)
        {
            Uri u;
            return Uri.TryCreate(address, UriKind.Absolute, out u) && (u.Scheme == "https" || u.Scheme == "http") ? u : null;
        }

        Media Current { get { return _list.SelectedIndex < 0 ? null : _media[_list.SelectedIndex]; } }

        void ShowSelected()
        {
            var m = Current;
            if (m == null) return;
            try { _player.Close(); } catch (Exception) { }
            _playing = false;
            _description.Text = Described(m);
            bool picture = m.Type == "image";
            _picture.Visible = picture;
            _host.Visible = !picture;
            _play.Enabled = _back.Enabled = _ahead.Enabled = !picture;
            var address = _address = Web(m.Url) ?? Web(m.RemoteUrl);
            if (address == null) return;
            if (picture) _picture.LoadAsync((Web(m.PreviewUrl) ?? address).AbsoluteUri);
            else { try { _player.Source = address; } catch (Exception ex) { Trouble(ex); } }
        }

        /// <summary>Nothing to play yet: the server may still be processing a file that was just uploaded.</summary>
        bool NotReady()
        {
            if (_address != null) return false;
            Speech.Say(S.MediaNotReady);
            return true;
        }

        void Trouble(Exception ex)
        {
            _playing = false;
            Record(ex.ToString());
            Speech.Say(S.MediaFailedBecause("", ex.GetType().Name + ": " + ex.Message));
        }

        void PlayPause()
        {
            if (NotReady()) return;
            try
            {
                if (_playing) _player.Pause(); else _player.Play();
                _playing = !_playing;
            }
            catch (Exception ex) { Trouble(ex); }
        }

        void Skip(int seconds)
        {
            if (NotReady()) return;
            try
            {
                var to = _player.Position + TimeSpan.FromSeconds(seconds);
                _player.Position = to < TimeSpan.Zero ? TimeSpan.Zero : to;
            }
            catch (Exception ex) { Trouble(ex); }
        }

        void Browse()
        {
            var m = Current;
            var address = m == null ? null : Web(m.Url) ?? Web(m.RemoteUrl);
            if (address != null) Process.Start(new ProcessStartInfo(address.AbsoluteUri) { UseShellExecute = true });
        }
    }
}
