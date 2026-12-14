// Bark Park - the window that can be hidden: the tray icon, showing and hiding, and the keys that work in any program.

using System;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace BarkPark
{
    partial class MainForm
    {
        NotifyIcon _tray;
        GlobalKeys _keys;
        RegisteredWaitHandle _secondStart;
        bool _quitting, _started, _inKey;

        /// <summary>Where windows of Bark Park's own go: over the main window, or on their own when it is hidden.</summary>
        IWin32Window DialogOwner { get { return Visible && WindowState != FormWindowState.Minimized ? this : null; } }

        void SetUpWindowing()
        {
            Speech.IsHidden = () => IsDisposed || !Visible || WindowState == FormWindowState.Minimized;
            try
            {
                Icon icon = null;
                try { icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
                var menu = new ContextMenuStrip();
                menu.Items.Add(S.TrayShow, null, (s, e) => ShowWindow());
                menu.Items.Add(S.TrayNewPost, null, (s, e) => Key("newpost"));
                menu.Items.Add(S.TrayExit, null, (s, e) => Quit());
                _tray = new NotifyIcon { Text = S.AppName, Icon = icon ?? SystemIcons.Application, ContextMenuStrip = menu, Visible = true };
                _tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowWindow(); };
            }
            catch (Exception) { _tray = null; }
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                try
                {
                    _keys = new GlobalKeys();
                    _keys.Pressed += Key;
                }
                catch (Exception) { _keys = null; }
            }
            // Starting Bark Park a second time shows the one that is already running.
            if (Program.ShowSignal != null)
                _secondStart = ThreadPool.RegisterWaitForSingleObject(Program.ShowSignal, (state, timedOut) =>
                {
                    try { if (IsHandleCreated && !IsDisposed) BeginInvoke((Action)ShowWindow); } catch (Exception) { }
                }, null, -1, false);
            FormClosed += (s, e) =>
            {
                if (_secondStart != null) _secondStart.Unregister(null);
                if (_keys != null) _keys.Dispose();
                if (_tray != null) { _tray.Visible = false; _tray.Dispose(); }
                // The program has no main window to end it, so ending Bark Park ends it here.
                Application.ExitThread();
            };
        }

        /// <summary>
        /// Opens Bark Park. The window is not shown, unless it was asked to stay open: the program runs without a main window,
        /// so there is nothing to flash on the screen before it hides.
        /// </summary>
        internal void Prepare()
        {
            // Everything that speaks needs its window handle, even with nothing to see.
            if (!IsHandleCreated) CreateHandle();
            foreach (var c in new Control[] { _status, _list, _bufferList, _full }) { var handle = c.Handle; }
            ApplyKeys(false);
            if (_settings.KeepWindowOpen) { Show(); return; }
            BeginInvoke((Action)(() => { StartOnce(); SayRunning(); }));
        }

        void StartOnce()
        {
            if (_started) return;
            _started = true;
            Start(this, EventArgs.Empty);
        }

        void SayRunning()
        {
            var keys = HotkeyText.Spoken(HotkeyText.Current(_settings, "showhide"));
            if (_settings.NoGlobalKeys || keys == "") return;
            Speech.Say(S.RunningHidden(keys));
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // The close button puts Bark Park away instead of ending it. Exit (in the Account menu or on the tray icon) ends it.
            if (!_quitting && e.CloseReason == CloseReason.UserClosing && !_settings.KeepWindowOpen)
            {
                e.Cancel = true;
                HideWindow();
                Speech.Say(S.WindowHidden);
                return;
            }
            base.OnFormClosing(e);
        }

        void Quit()
        {
            _quitting = true;
            Close();
        }

        void ShowWindow()
        {
            if (IsDisposed) return;
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = _settings.TextSize > 0 ? FormWindowState.Maximized : FormWindowState.Normal;
            Activate();
            Foreground.Take(Handle);
            if (Foreground.IsFree(this)) _list.Focus();
        }

        void HideWindow()
        {
            if (_settings.KeepWindowOpen) WindowState = FormWindowState.Minimized;
            else Hide();
        }

        /// <summary>After the settings change: the keys are registered again, and Windows says which it refused.</summary>
        void ApplyKeys(bool say)
        {
            if (_keys == null) return;
            var failed = _keys.Apply(_settings);
            if (failed.Count > 0)
            {
                var words = S.KeysRefused(failed.Select(S.HkName).ToList());
                // At start nobody is waiting at the window, so it is said, not put in a box that holds everything up.
                if (say) MessageBox.Show(DialogOwner, words, S.AppName); else Speech.Say(words);
            }
            else if (say) Speech.Say(S.KeysReady);
        }

        /// <summary>The window for choosing the keys that work in any program (Options menu, and Settings).</summary>
        void ChooseKeys()
        {
            using (var d = new HotkeysDialog(_settings))
            {
                if (d.ShowDialog(DialogOwner) != DialogResult.OK) return;
                _settings.Hotkeys = d.Result;
            }
            SaveSettings();
            ApplyKeys(true);
        }

        // ---- the keys ----

        void Key(string action)
        {
            if (IsDisposed) return;
            if (action == "tgstop" && _player != null) { _player.Close(); Speech.Say(S.MediaStopped); return; }
            // Another window of Bark Park is open (the writing window, say): it comes first.
            if (_inKey || !Foreground.IsFree(this)) { Speech.Hot = true; try { Speech.Say(S.HkBusy); } finally { Speech.Hot = false; } return; }
            _inKey = true;
            Speech.Hot = true;
            var before = Foreground.Current();
            bool away = !Visible || WindowState == FormWindowState.Minimized || !ContainsFocus;
            try
            {
                switch (action)
                {
                    case "showhide":
                        if (Visible && WindowState != FormWindowState.Minimized && ContainsFocus) HideWindow(); else ShowWindow();
                        break;
                    case "nextpost": MovePost(1); break;
                    case "prevpost": MovePost(-1); break;
                    case "nextbuffer": MoveBuffer_(1); break;
                    case "prevbuffer": MoveBuffer_(-1); break;
                    case "newpost": Write(false); break;
                    case "reply": Write(true); break;
                    case "firstpost": GoToPost(true); break;
                    case "lastpost": GoToPost(false); break;
                    case "readpost": if (ContainsFocus) ReadSelected(); else SayPost(); break;
                    case "boost": Toggle("reblog"); break;
                    case "favorite": Toggle("favourite"); break;
                    case "bookmark": Toggle("bookmark"); break;
                    case "quote": Quote(); break;
                    case "edit": EditPost(); break;
                    case "deletepost": DeletePost(); break;
                    case "deletemessage": TgDeleteMessage(); break;
                    case "vote": Vote(); break;
                    case "thread": Thread_(); break;
                    case "person": Person(); break;
                    case "follow": ToggleFollow(); break;
                    case "block": ToggleBlock(); break;
                    case "mute": ToggleMute(); break;
                    case "filterperson": ToggleFilter(); break;
                    case "hiddenpeople": HiddenPeople(); break;
                    case "hashtags": Hashtags(); break;
                    case "media": ShowMedia(); break;
                    case "openbrowser": OpenInBrowser(); break;
                    case "visibility": SwitchVisibility(); break;
                    case "search": Search(); break;
                    case "refresh": var fetching = Fetch(_current); break;
                    case "older": FetchOlder(); break;
                    case "autoread": ToggleAutoRead(); break;
                    case "dismiss": Dismiss(); break;
                    case "clearbuffer": ClearBuffer(); break;
                    case "lists": Lists(); break;
                    case "managelists": ManageLists(); break;
                    case "followedtags": FollowedTags(); break;
                    case "requests": FollowRequests(); break;
                    case "settings": EditSettings(); break;
                    case "choosekeys": ChooseKeys(); break;
                    case "help": ShowKeys(); break;
                    case "quit": Quit(); break;
                    case "tgchats": OpenChats(); break;
                    case "tgvoice": TgRecordVoice(); break;
                    case "tgspeed": TgNextSpeed(); break;
                    case "tgfirstunread": TgFirstUnread(); break;
                    case "tgpin": TgPin(); break;
                    case "tgpinned": TgShowPinned(); break;
                    case "tggroup": TgGroup(); break;
                    case "tgblocked": TgBlockedList(); break;
                    case "tgstop": Speech.Say(S.NothingPlaying); break;
                    case "signin": DoSignIn(); break;
                    case "profile": EditProfile(); break;
                    case "signout": DoSignOut(); break;
                    case "tgsignin": TgSignIn(); break;
                    case "tgsignout": TgSignOut(); break;
                    case "moveup": MoveBuffer(-1); break;
                    case "movedown": MoveBuffer(1); break;
                    case "startempty": ToggleStartEmpty(); break;
                    case "neworder": SetOrder(!_settings.NewestAtBottom); break;
                    case "times": SetTimes((TimeStyle)((_settings.Times + 1) % 3)); break;
                    case "hideboosts": Flip(S.MenuHideBoosts, () => _settings.HideBoosts, on => { _settings.HideBoosts = on; RedrawInPlace(); }); break;
                    case "noemojis": Flip(S.MenuNoEmojis, () => _settings.NoEmojis, on => { _settings.NoEmojis = on; Emoji.Hide = on; Retitle(); }); break;
                    case "showapp": Flip(S.MenuShowApp, () => !_settings.NoApp, on => { _settings.NoApp = !on; Redraw(); }); break;
                    case "textsize": SetTextSize((_settings.TextSize + 1) % 3); break;
                    case "contrast": Flip(S.MenuContrast, () => _settings.HighContrast, on => { _settings.HighContrast = on; Look.High = on; Look.Theme(this); }); break;
                    case "sounds": Flip(S.MenuSounds, () => !_settings.NoSounds, on => _settings.NoSounds = !on); break;
                    case "pictures": Flip(S.MenuPictures, () => !_settings.NoPictures, on => { _settings.NoPictures = !on; Redraw(); }); break;
                    case "inlinepictures": Flip(S.MenuInlinePictures, () => !_settings.NoInlinePictures, on => { _settings.NoInlinePictures = !on; Redraw(); }); break;
                    case "fun": Flip(S.MenuFun, () => _settings.Fun, on => { _settings.Fun = on; S.Fun = on; Retitle(); }); break;
                    case "autofetch": Flip(S.MenuAutoFetch, () => !_settings.NoAutoFetch, on => _settings.NoAutoFetch = !on); break;
                    case "checkatstart": Flip(S.MenuCheckAtStart, () => !_settings.NoUpdateCheck, on => _settings.NoUpdateCheck = !on); break;
                    case "startwithwindows": Flip(S.MenuStartWithWindows, () => StartWithWindows.On, on => StartWithWindows.Set(on)); break;
                    case "keepopen": Flip(S.MenuKeepOpen, () => _settings.KeepWindowOpen, on => _settings.KeepWindowOpen = on); break;
                    case "globalkeys": Flip(S.MenuGlobalKeys, () => !_settings.NoGlobalKeys, on => { _settings.NoGlobalKeys = !on; ApplyKeys(false); }); break;
                    case "choosesounds": using (var d = new SoundsDialog(_settings)) d.ShowDialog(DialogOwner); SaveSettings(); break;
                    case "soundfolder": OpenSoundFolder(); break;
                    case "filters": EditFilters(); break;
                    case "checkupdate": var checking = CheckUpdate(true); break;
                    case "about": MessageBox.Show(DialogOwner, S.About(Mastodon.Version), S.AppName); break;
                    case "tgtopics": TgTopics(); break;
                    case "tgreport": TgReport(); break;
                    case "tgnewgroup": TgNewGroup(); break;
                    default:
                        if (action.StartsWith("buffer")) GoToBuffer(action[6] - '1');
                        break;
                }
            }
            catch (Exception ex) { Failed(ex); }
            finally
            {
                Speech.Hot = false; _inKey = false;
                // A window that opened for the key (a dialog, the writing window) must not leave you somewhere else.
                if (away && action != "showhide" && action != "quit" && action != "newpost" && action != "reply" && !IsDisposed) Foreground.Restore(before);
            }
        }

        /// <summary>Down or up the list from wherever you are, saying the post.</summary>
        void MovePost(int by)
        {
            int count = _list.Items.Count;
            if (count == 0) { Speech.Say(_signIn == null && !IsTelegram(_current) ? S.NotSignedIn : S.NothingHere); return; }
            int at = _list.SelectedIndex;
            int to = at < 0 ? (by > 0 ? 0 : count - 1) : at + by;
            if (to < 0) { Speech.Say(S.HkTop); return; }
            if (to >= count) { Speech.Say(S.HkEnd); return; }
            _list.SelectedIndex = to;
            var item = _list.SelectedItem as Item;
            if (item != null) Speech.Say(item.Line(DateTime.UtcNow));
        }

        /// <summary>A switch of the Options or View menu, turned from a key.</summary>
        void Flip(string menuText, Func<bool> get, Action<bool> set)
        {
            bool now = !get();
            set(now);
            SaveSettings();
            MenuChanged();
            var name = menuText.Replace("&", "");
            Speech.Say(now ? S.On(name) : S.Off(name));
        }

        /// <summary>The first or the last post of the buffer, said.</summary>
        void GoToPost(bool first)
        {
            int count = _list.Items.Count;
            if (count == 0) { Speech.Say(_signIn == null && !IsTelegram(_current) ? S.NotSignedIn : S.NothingHere); return; }
            _list.SelectedIndex = first ? 0 : count - 1;
            var item = _list.SelectedItem as Item;
            if (item != null) Speech.Say(item.Line(DateTime.UtcNow));
        }

        /// <summary>Buffer number n (counting from 0) in the list you are using.</summary>
        void GoToBuffer(int n)
        {
            var side = Side;
            if (n < 0 || n >= side.Count) { Speech.Say(S.HkNoBuffer(n + 1)); return; }
            Switch(side[n], true);
        }

        void MoveBuffer_(int by)
        {
            if (Side.Count == 0) { Speech.Say(S.NothingHere); return; }
            Step(by);
        }

        /// <summary>A new post or a reply, from any program. When it is done you are back where you were.</summary>
        void Write(bool reply)
        {
            var before = Foreground.Current();
            bool away = !Visible || WindowState == FormWindowState.Minimized || !ContainsFocus;
            try { if (reply) Reply(); else NewPost(); }
            finally { if (away) Foreground.Restore(before); }
        }
    }
}
