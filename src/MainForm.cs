// Bark Park - the main window: the home timeline as a list, and the full post below it.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BarkPark
{
    class MainForm : Form
    {
        class Row
        {
            public Status Post;
            public Settings Settings;
            public override string ToString() { return PostText.Line(Post, DateTime.UtcNow, (TimeStyle)Settings.Times); }
        }

        readonly ListBox _list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true, AccessibleName = S.HomeList };
        readonly TextBox _full = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, AccessibleName = S.PostText };
        readonly Label _status = new Label { Dock = DockStyle.Bottom, Height = 44, Padding = new Padding(4) };
        readonly Settings _settings = Storage.LoadSettings();
        ToolStripMenuItem _newestTop, _newestBottom;
        readonly ToolStripMenuItem[] _times = new ToolStripMenuItem[3];
        SignIn _signIn;
        Mastodon _api;
        bool _busy;

        public MainForm()
        {
            Text = S.AppName;
            Font = new Font(SystemFonts.MessageBoxFont.FontFamily, 11f);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(760, 540);
            StartPosition = FormStartPosition.CenterScreen;

            var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(6) };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            split.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 65));
            split.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 35));
            split.Controls.Add(new Label { Text = S.HomeList, AutoSize = true });
            split.Controls.Add(_list);
            split.Controls.Add(new Label { Text = S.PostText, AutoSize = true });
            split.Controls.Add(_full);

            var menu = Menus();
            Controls.Add(split);
            Controls.Add(_status);
            Controls.Add(menu);
            MainMenuStrip = menu;
            Speech.Attach(_status);

            _list.SelectedIndexChanged += (s, e) => ShowSelected();
            _list.DoubleClick += (s, e) => _full.Focus();
            Shown += Start;
        }

        MenuStrip Menus()
        {
            var menu = new MenuStrip();
            var account = new ToolStripMenuItem(S.MenuAccount);
            account.DropDownItems.Add(Item(S.MenuSignIn, Keys.Control | Keys.N, () => DoSignIn()));
            account.DropDownItems.Add(Item(S.MenuSignOut, Keys.None, () => DoSignOut()));
            account.DropDownItems.Add(Item(S.MenuExit, Keys.None, () => Close()));
            var timeline = new ToolStripMenuItem(S.MenuTimeline);
            timeline.DropDownItems.Add(Item(S.MenuRefresh, Keys.F5, async () => await Fetch(false)));
            timeline.DropDownItems.Add(Item(S.MenuOlder, Keys.Control | Keys.O, async () => await Fetch(true)));
            var open = Item(S.MenuOpen, Keys.None, () => OpenInBrowser());
            open.ShortcutKeyDisplayString = "Ctrl+Enter";
            timeline.DropDownItems.Add(open);
            var view = new ToolStripMenuItem(S.MenuView);
            _newestTop = Item(S.MenuNewestTop, Keys.None, () => SetOrder(false));
            _newestBottom = Item(S.MenuNewestBottom, Keys.None, () => SetOrder(true));
            view.DropDownItems.Add(_newestTop);
            view.DropDownItems.Add(_newestBottom);
            ShowOrderChoice();
            view.DropDownItems.Add(new ToolStripSeparator());
            _times[0] = Item(S.MenuTimeAgo, Keys.None, () => SetTimes(TimeStyle.Ago));
            _times[1] = Item(S.MenuTimeClock, Keys.None, () => SetTimes(TimeStyle.Clock));
            _times[2] = Item(S.MenuTimeBoth, Keys.None, () => SetTimes(TimeStyle.Both));
            view.DropDownItems.AddRange(_times);
            ShowTimeChoice();
            var help = new ToolStripMenuItem(S.MenuHelp);
            help.DropDownItems.Add(Item(S.MenuKeys, Keys.F1, () => MessageBox.Show(this, S.Keys, S.AppName)));
            help.DropDownItems.Add(Item(S.MenuAbout, Keys.None, () => MessageBox.Show(this, S.About(Mastodon.Version), S.AppName)));
            menu.Items.AddRange(new ToolStripItem[] { account, timeline, view, help });
            return menu;
        }

        void ShowOrderChoice()
        {
            _newestTop.Checked = !_settings.NewestAtBottom;
            _newestBottom.Checked = _settings.NewestAtBottom;
        }

        /// <summary>Turns the list around if needed. You stay on the same post.</summary>
        void SetOrder(bool newestAtBottom)
        {
            if (_settings.NewestAtBottom != newestAtBottom)
            {
                _settings.NewestAtBottom = newestAtBottom;
                var selected = _list.SelectedItem;
                var rows = new object[_list.Items.Count];
                _list.Items.CopyTo(rows, 0);
                Array.Reverse(rows);
                _list.BeginUpdate();
                _list.Items.Clear();
                _list.Items.AddRange(rows);
                _list.SelectedItem = selected;
                _list.EndUpdate();
            }
            ShowOrderChoice();
            Speech.Say(newestAtBottom ? S.NowNewestBottom : S.NowNewestTop);
            SaveSettings();
        }

        void ShowTimeChoice()
        {
            for (int i = 0; i < _times.Length; i++) _times[i].Checked = i == _settings.Times;
        }

        void SetTimes(TimeStyle style)
        {
            _settings.Times = (int)style;
            ShowTimeChoice();
            Redraw();
            Speech.Say(style == TimeStyle.Ago ? S.NowTimeAgo : style == TimeStyle.Clock ? S.NowTimeClock : S.NowTimeBoth);
            SaveSettings();
        }

        void SaveSettings()
        {
            try { Storage.SaveSettings(_settings); }
            catch (Exception ex) { MessageBox.Show(this, S.Crash(ex.Message), S.AppName); }
        }

        /// <summary>
        /// Writes every line of the list again, so times are right. The list otherwise keeps the words
        /// it was first given ("5 minutes ago" would never change). You stay on the same post.
        /// </summary>
        void Redraw()
        {
            if (_list.Items.Count == 0) return;
            int selected = _list.SelectedIndex, top = _list.TopIndex;
            var rows = new object[_list.Items.Count];
            _list.Items.CopyTo(rows, 0);
            _list.BeginUpdate();
            _list.Items.Clear();
            _list.Items.AddRange(rows);
            _list.SelectedIndex = selected;
            _list.TopIndex = top;
            _list.EndUpdate();
        }

        static ToolStripMenuItem Item(string text, Keys keys, Action act)
        {
            var item = new ToolStripMenuItem(text, null, (s, e) => act());
            if (keys != Keys.None) item.ShortcutKeys = keys;
            return item;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            bool onPost = _list.Focused || _full.Focused;
            if (keyData == (Keys.Control | Keys.Enter) && onPost) { OpenInBrowser(); return true; }
            if (keyData == Keys.Enter && _list.Focused)
            {
                if (_list.SelectedIndex < 0) Speech.Say(_signIn == null ? S.NotSignedIn : S.NoPost);
                else { _full.Focus(); _full.Select(0, 0); }
                return true;
            }
            if (keyData == Keys.Escape && _full.Focused) { _list.Focus(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        async void Start(object sender, EventArgs e)
        {
            _list.Focus();
            _signIn = Storage.Load();
            if (_signIn == null) { Speech.Say(S.Welcome); return; }
            _api = new Mastodon(_signIn.Server, _signIn.AccessToken);
            await Fetch(false);
        }

        void ShowSelected()
        {
            var row = _list.SelectedItem as Row;
            _full.Text = row == null ? "" : PostText.Full(row.Post, DateTime.UtcNow, (TimeStyle)_settings.Times);
        }

        async void DoSignIn()
        {
            using (var d = new SignInDialog())
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                _signIn = d.Result;
            }
            _api = new Mastodon(_signIn.Server, _signIn.AccessToken);
            _list.Items.Clear();
            _full.Text = "";
            _list.Focus();
            var api = _api;
            try { Storage.Save(_signIn); }
            catch (Exception ex) { MessageBox.Show(this, S.Crash(ex.Message), S.AppName); }
            try
            {
                var me = await api.Me();
                if (api != _api) return;
                Text = S.AppName + " - @" + me.Acct;
                Speech.Say(S.SignedInAs(me.Name));
            }
            catch (MastodonException ex) { Speech.Say(ex.Message); }
            _busy = false;
            await Fetch(false);
        }

        async void DoSignOut()
        {
            if (_signIn == null) { Speech.Say(S.NotSignedIn); return; }
            if (MessageBox.Show(this, S.SignOutQuestion, S.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            var api = _api;
            var old = _signIn;
            _signIn = null;
            _api = null;
            Storage.Forget();
            _list.Items.Clear();
            _full.Text = "";
            Text = S.AppName;
            Speech.Say(S.SignedOut);
            try { await api.Revoke(old); } catch (MastodonException) { }
        }

        /// <summary>Fetches newer (or older) posts. Your place in the list stays where it was.</summary>
        async Task Fetch(bool older)
        {
            if (_api == null) { Speech.Say(S.NotSignedIn); return; }
            if (_busy) { Speech.Say(S.Busy); return; }
            _busy = true;
            var api = _api;
            try
            {
                bool first = _list.Items.Count == 0;
                if (first) { older = false; Speech.Say(S.Fetching); }
                List<Status> posts;
                if (first) posts = await api.Latest();
                else if (older) posts = await api.Older(((Row)_list.Items[Order.Oldest(_list.Items.Count, _settings.NewestAtBottom)]).Post.Id);
                else posts = await api.Newer(((Row)_list.Items[Order.Newest(_list.Items.Count, _settings.NewestAtBottom)]).Post.Id);
                if (api != _api) return;   // signed out or switched while waiting

                // Pressing F5 or Control+O also brings "how long ago" up to date.
                if (posts.Count == 0 && (TimeStyle)_settings.Times != TimeStyle.Clock) Redraw();
                if (posts.Count == 0) { Speech.Say(first ? S.Empty : older ? S.NoOlder : S.NothingNew); return; }
                var selected = _list.SelectedItem;
                var rows = posts.ConvertAll(post => new Row { Post = post, Settings = _settings });
                _list.BeginUpdate();
                Order.Add(_list.Items, rows, older, _settings.NewestAtBottom);
                // Stay on the same post; the first time, start on the newest one.
                if (selected == null) _list.SelectedIndex = Order.Newest(_list.Items.Count, _settings.NewestAtBottom);
                else if (_list.SelectedItem != selected) _list.SelectedItem = selected;
                _list.EndUpdate();
                if (!first) Redraw();
                Speech.Say(first ? S.Loaded(posts.Count) : older ? S.OlderPosts(posts.Count) : S.NewPosts(posts.Count));
            }
            catch (MastodonException ex)
            {
                if (api == _api) Speech.Say(ex.Code == 401 ? ex.Message : S.FetchFailed + ex.Message);
            }
            finally { _busy = false; }
        }

        void OpenInBrowser()
        {
            var row = _list.SelectedItem as Row;
            if (row == null) { Speech.Say(S.NoPost); return; }
            var url = (row.Post.Reblog ?? row.Post).Url;
            // Only web addresses are opened, whatever a server sends.
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u) || (u.Scheme != "https" && u.Scheme != "http")) return;
            try { Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true }); }
            catch (Exception ex) { Speech.Say(S.Crash(ex.Message)); }
        }
    }
}
