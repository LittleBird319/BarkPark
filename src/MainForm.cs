// Bark Park - the main window: buffers on the left, the current buffer as a list, and the full post below.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BarkPark
{
    partial class MainForm : Form
    {
        readonly ListBox _bufferList = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, AccessibleName = S.BufferList };
        readonly ListBox _list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true };
        readonly Label _listLabel = new Label { AutoSize = true };
        readonly TextBox _full = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, AccessibleName = S.PostText };
        readonly PictureBox _picture = new PictureBox { Dock = DockStyle.Right, Width = 220, SizeMode = PictureBoxSizeMode.Zoom, Visible = false };
        readonly Label _status = new Label { Dock = DockStyle.Bottom, Height = 44, Padding = new Padding(4) };
        readonly Timer _timer = new Timer { Interval = 60000 };
        readonly Settings _settings = Storage.LoadSettings();
        MenuStrip _menu;
        ToolStripMenuItem _autoReadItem, _startItem;
        TableLayoutPanel _table;
        bool _showing;
        bool _inMenu;   // the menu bar or a menu is in use, so the arrow keys belong to it

        public MainForm()
        {
            Item.Look = _settings;
            Emoji.Hide = _settings.NoEmojis;
            S.Fun = _settings.Fun;
            Look.Size = _settings.TextSize;
            Look.High = _settings.HighContrast;
            Text = S.AppName;
            Font = new Font(SystemFonts.MessageBoxFont.FontFamily, Look.MainPoints);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(960, 600);
            StartPosition = FormStartPosition.CenterScreen;

            var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, Padding = new Padding(6) };
            _table = table;
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, (int)(220 * Look.Scale)));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 62));
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 38));
            var lower = new Panel { Dock = DockStyle.Fill };
            lower.Controls.Add(_full);
            lower.Controls.Add(_picture);
            table.Controls.Add(new Label { Text = S.BufferList, AutoSize = true }, 0, 0);
            table.Controls.Add(_bufferList, 0, 1);
            table.SetRowSpan(_bufferList, 3);
            table.Controls.Add(_listLabel, 1, 0);
            table.Controls.Add(_list, 1, 1);
            table.Controls.Add(new Label { Text = S.PostText, AutoSize = true }, 1, 2);
            table.Controls.Add(lower, 1, 3);
            // Tab goes: posts, full post, buffers.
            _list.TabIndex = 0;
            lower.TabIndex = 1;
            _bufferList.TabIndex = 2;

            Controls.Add(table);
            Controls.Add(_status);
            BuildMenu();
            Look.Theme(this);
            if (_settings.TextSize > 0) WindowState = FormWindowState.Maximized;
            Speech.Attach(_status);
            SetUpWindowing();
            FormClosed += (s, e) => { try { if (System.IO.Directory.Exists(_playFolder)) System.IO.Directory.Delete(_playFolder, true); } catch (Exception) { } };

            Pictures.Start();
            Pictures.Arrived += () => _list.Invalidate();
            _list.DrawMode = DrawMode.OwnerDrawVariable;
            _list.HorizontalScrollbar = false;
            _list.MeasureItem += MeasureRow;
            _list.DrawItem += DrawRow;
            _list.SelectedIndexChanged += (s, e) => { if (!_showing) ShowSelected(); };
            _list.DoubleClick += (s, e) => ReadSelected();
            _bufferList.SelectedIndexChanged += (s, e) =>
            {
                var side = Side;
                if (!_showing && _bufferList.SelectedIndex >= 0 && _bufferList.SelectedIndex < side.Count) Switch(side[_bufferList.SelectedIndex], false);
            };
            _timer.Tick += async (s, e) => await CheckForNew();
            Shown += (s, e) => StartOnce();
            FormClosing += (s, e) => RememberPlaces();
        }

        // ---- menus ----

        static ToolStripMenuItem Item_(string text, Action act, Keys keys = Keys.None, string shown = null)
        {
            var item = new ToolStripMenuItem(text, null, (s, e) => act());
            if (keys != Keys.None) item.ShortcutKeys = keys;
            if (shown != null) item.ShortcutKeyDisplayString = shown;
            return item;
        }

        static ToolStripMenuItem Menu_(string text, params ToolStripItem[] items)
        {
            var m = new ToolStripMenuItem(text);
            m.DropDownItems.AddRange(items);
            return m;
        }

        // Screen readers don't reliably speak a menu check mark, so the words say the state too.
        static ToolStripMenuItem Checked(ToolStripMenuItem item, string text, bool on)
        {
            item.Checked = on;
            item.Text = text + (on ? S.StateOn : S.StateOff);
            return item;
        }

        static ToolStripMenuItem Choice_(string text, Action act, bool chosen)
        {
            var item = Item_(text + (chosen ? S.StateChosen : S.StateNotChosen), act);
            item.Checked = chosen;
            return item;
        }

        /// <summary>Built again whenever a choice changes, so check marks and words are always right.</summary>
        void BuildMenu()
        {
            var account = Menu_(S.MenuAccount,
                Item_(S.MenuSignIn, DoSignIn, Keys.Control | Keys.N),
                Item_(S.MenuProfile, EditProfile),
                Item_(S.MenuSignOut, DoSignOut),
                Item_(S.MenuExit, Quit));
            var post = Menu_(S.MenuPost,
                Item_(S.MenuNew, NewPost, Keys.Control | Keys.P),
                Item_(S.MenuReply, Reply, Keys.Control | Keys.R),
                Item_(S.MenuQuote, Quote, Keys.Control | Keys.Q),
                Item_(S.MenuEdit, EditPost, Keys.Control | Keys.E),
                Item_(S.MenuDelete, DeletePost, Keys.None, "Delete"),
                Item_(S.MenuSwitch, SwitchVisibility, Keys.Control | Keys.Shift | Keys.P),
                Item_(S.MenuBoost, () => Toggle("reblog"), Keys.Control | Keys.B),
                Item_(S.MenuFavorite, () => Toggle("favourite"), Keys.Control | Keys.L),
                Item_(S.MenuBookmark, () => Toggle("bookmark"), Keys.Control | Keys.K),
                Item_(S.MenuVote, Vote, Keys.Control | Keys.V),
                new ToolStripSeparator(),
                Item_(S.MenuThread, Thread_, Keys.Control | Keys.T),
                Item_(S.MenuPerson, Person, Keys.Control | Keys.I),
                Item_(S.MenuFollow, ToggleFollow, Keys.Control | Keys.Shift | Keys.F),
                Item_(S.MenuBlock, ToggleBlock, Keys.Control | Keys.Shift | Keys.B),
                Item_(S.MenuMute, ToggleMute, Keys.Control | Keys.Shift | Keys.M),
                Item_(S.MenuFilterPerson, ToggleFilter, Keys.Control | Keys.Shift | Keys.H),
                Item_(S.MenuHiddenPeople, HiddenPeople, Keys.Control | Keys.Shift | Keys.U),
                Item_(S.MenuHashtag, Hashtags, Keys.Control | Keys.H),
                Item_(S.MenuMedia, () => ShowMedia(), Keys.Control | Keys.M),
                Item_(S.MenuOpen, OpenInBrowser, Keys.None, "Ctrl+Enter"));

            var buffers = Menu_(S.MenuBuffers);
            var kinds = new[] { "home", "mentions", "notifications", "messages", "local", "federated", "favorites", "bookmarks", "sent", "following", "followers" };
            for (int i = 0; i < kinds.Length; i++)
            {
                var kind = kinds[i];
                var keys = i < 9 ? Keys.Control | (Keys.D1 + i) : Keys.Control | Keys.Shift | (Keys.D1 + (i - 9));
                buffers.DropDownItems.Add(Item_(S.BufferTitle(kind), () => Open(kind, null), keys));
            }
            buffers.DropDownItems.AddRange(new ToolStripItem[]
            {
                new ToolStripSeparator(),
                Item_(S.MenuLists, Lists),
                Item_(S.MenuManageLists, ManageLists),
                Item_(S.MenuFollowedTags, FollowedTags),
                Item_(S.MenuRequests, FollowRequests),
                Item_(S.MenuSearch, Search, Keys.Control | Keys.F),
                new ToolStripSeparator(),
                Item_(S.MenuRefresh, async () => await Fetch(_current), Keys.F5),
                Item_(S.MenuOlder, FetchOlder, Keys.Control | Keys.O),
                _autoReadItem = Checked(Item_(S.MenuAutoRead, ToggleAutoRead, Keys.None, "Ctrl+Shift+A"), S.MenuAutoRead, AutoReads(_current)),
                _startItem = Checked(Item_(S.MenuClearStart, ToggleStartEmpty), S.MenuClearStart, StartsEmpty(_current)),
                Item_(S.MenuDismiss, Dismiss, Keys.Control | Keys.W),
                Item_(S.MenuMoveUp, () => MoveBuffer(-1), Keys.None, "Shift+Left"),
                Item_(S.MenuMoveDown, () => MoveBuffer(1), Keys.None, "Shift+Right"),
                Item_(S.MenuClear, ClearBuffer, Keys.None, "Ctrl+Delete")
            });

            var view = Menu_(S.MenuView,
                Choice_(S.MenuNewestTop, () => SetOrder(false), !_settings.NewestAtBottom),
                Choice_(S.MenuNewestBottom, () => SetOrder(true), _settings.NewestAtBottom),
                new ToolStripSeparator(),
                Choice_(S.MenuTimeAgo, () => SetTimes(TimeStyle.Ago), _settings.Times == 0),
                Choice_(S.MenuTimeClock, () => SetTimes(TimeStyle.Clock), _settings.Times == 1),
                Choice_(S.MenuTimeBoth, () => SetTimes(TimeStyle.Both), _settings.Times == 2),
                new ToolStripSeparator(),
                Switch_(S.MenuShowApp, !_settings.NoApp, on => { _settings.NoApp = !on; Redraw(); }),
                Switch_(S.MenuHideBoosts, _settings.HideBoosts, on => { _settings.HideBoosts = on; RedrawInPlace(); }),
                Switch_(S.MenuNoEmojis, _settings.NoEmojis, on => { _settings.NoEmojis = on; Emoji.Hide = on; Retitle(); }),
                new ToolStripSeparator(),
                Choice_(S.MenuTextNormal, () => SetTextSize(0), _settings.TextSize == 0),
                Choice_(S.MenuTextLarger, () => SetTextSize(1), _settings.TextSize == 1),
                Choice_(S.MenuTextLargest, () => SetTextSize(2), _settings.TextSize == 2),
                Switch_(S.MenuContrast, _settings.HighContrast, on => { _settings.HighContrast = on; Look.High = on; Look.Theme(this); }));

            var options = Menu_(S.MenuOptions,
                Item_(S.MenuSettings, EditSettings, Keys.Control | Keys.Shift | Keys.S),
                Item_(S.MenuFilters, EditFilters),
                Switch_(S.MenuAutoFetch, !_settings.NoAutoFetch, on => _settings.NoAutoFetch = !on),
                Switch_(S.MenuFun, _settings.Fun, on => { _settings.Fun = on; S.Fun = on; Retitle(); }),
                Switch_(S.MenuSounds, !_settings.NoSounds, on => _settings.NoSounds = !on),
                Item_(S.MenuChooseSounds, () => { using (var d = new SoundsDialog(_settings)) d.ShowDialog(DialogOwner); SaveSettings(); }),
                Item_(S.MenuSoundFolder, OpenSoundFolder),
                Switch_(S.MenuPictures, !_settings.NoPictures, on => { _settings.NoPictures = !on; Redraw(); }),
                Switch_(S.MenuInlinePictures, !_settings.NoInlinePictures, on => { _settings.NoInlinePictures = !on; Redraw(); }),
                Switch_(S.MenuCheckAtStart, !_settings.NoUpdateCheck, on => _settings.NoUpdateCheck = !on),
                Switch_(S.MenuStartWithWindows, StartWithWindows.On, on => StartWithWindows.Set(on)),
                Switch_(S.MenuKeepOpen, _settings.KeepWindowOpen, on => _settings.KeepWindowOpen = on),
                Switch_(S.MenuGlobalKeys, !_settings.NoGlobalKeys, on => { _settings.NoGlobalKeys = !on; ApplyKeys(false); }),
                Item_(S.MenuChooseKeys, ChooseKeys));

            var telegram = Menu_(S.MenuTelegram,
                Item_(S.MenuTgSignIn, TgSignIn),
                Item_(S.MenuTgChats, OpenChats, Keys.Control | Keys.Shift | Keys.T),
                Item_(S.MenuTgWrite, () => TgWrite(false), Keys.None, "Ctrl+P"),
                Item_(S.MenuTgEdit, TgEdit, Keys.None, "Ctrl+E"),
                Item_(S.MenuTgForward, TgForward, Keys.None, "Ctrl+B"),
                Item_(S.MenuTgReact, TgReact, Keys.None, "Ctrl+L"),
                Item_(S.MenuTgVoice, TgRecordVoice, Keys.Control | Keys.Shift | Keys.R),
                Item_(S.MenuTgSpeed(S.TgSpeedName(VoiceSpeed)), TgNextSpeed, Keys.Control | Keys.Shift | Keys.X),
                Item_(S.MenuTgReplyTo, TgGoToReply, Keys.None, "Ctrl+T"),
                Item_(S.MenuTgFirstUnread, TgFirstUnread, Keys.Control | Keys.U),
                Item_(S.MenuTgAbout, TgAbout, Keys.None, "Ctrl+I"),
                Item_(S.MenuTgVote, TgVote, Keys.None, "Ctrl+V"),
                Item_(S.MenuTgMute, TgMute, Keys.None, "Ctrl+Shift+M"),
                Item_(S.MenuTgMedia, TgPlay, Keys.None, "Ctrl+M"),
                Item_(S.MenuTgPin, TgPin, Keys.Control | Keys.Shift | Keys.I),
                Item_(S.MenuTgPinned, TgShowPinned, Keys.Control | Keys.Shift | Keys.L),
                new ToolStripSeparator(),
                Item_(S.MenuTgNewGroup, TgNewGroup, Keys.Control | Keys.Shift | Keys.N),
                Item_(S.MenuTgGroup, TgGroup, Keys.Control | Keys.Shift | Keys.G),
                Item_(S.MenuTgTopics, TgTopics, Keys.Control | Keys.Shift | Keys.O),
                Item_(S.MenuTgReport, TgReport, Keys.Control | Keys.Shift | Keys.J),
                new ToolStripSeparator(),
                Item_(S.MenuTgBlock, TgToggleBlock, Keys.None, "Ctrl+Shift+B"),
                Item_(S.MenuTgBlocked, TgBlockedList, Keys.None, "Ctrl+Shift+U"),
                Item_(S.MenuTgDeleteChat, TgDeleteChat, Keys.None, "Delete"),
                Item_(S.MenuTgDeleteMessage, TgDeleteMessage, Keys.None, "Shift+Delete"),
                Item_(S.MenuTgSignOut, TgSignOut));

            var help = Menu_(S.MenuHelp,
                Item_(S.MenuKeys, ShowKeys, Keys.F1),
                Item_(S.MenuUpdate, async () => await CheckUpdate(true)),
                Item_(S.MenuAbout, () => MessageBox.Show(this, S.About(Mastodon.Version), S.AppName)));

            var menu = new MenuStrip();
            menu.Items.AddRange(new ToolStripItem[] { account, post, buffers, telegram, view, options, help });
            menu.Font = Font;
            foreach (ToolStripItem i in menu.Items) SizeItem(i);
            Look.Theme(menu);
            // While the menu bar is in use the arrow keys, Enter and Escape are the menu's, not the lists'.
            menu.MenuActivate += (s, e) => _inMenu = true;
            menu.MenuDeactivate += (s, e) => _inMenu = false;
            _inMenu = false;
            if (_menu != null) { Controls.Remove(_menu); _menu.Dispose(); }
            _menu = menu;
            Controls.Add(menu);
            MainMenuStrip = menu;
        }

        /// <summary>Rebuilds the menu after the current click has finished with it.</summary>
        void SizeItem(ToolStripItem i)
        {
            i.Font = Font;
            var m = i as ToolStripMenuItem;
            if (m == null) return;
            m.DropDown.Font = Font;
            foreach (ToolStripItem d in m.DropDownItems) SizeItem(d);
        }

        void SetTextSize(int size)
        {
            _settings.TextSize = size;
            SaveSettings();
            ApplyTextSize();
            MenuChanged();
            Speech.Say(size == 0 ? S.MenuTextNormal : size == 1 ? S.MenuTextLarger : S.MenuTextLargest);
        }

        void ApplyTextSize()
        {
            int size = _settings.TextSize;
            Look.Size = size;
            Font = new Font(SystemFonts.MessageBoxFont.FontFamily, Look.MainPoints);
            _table.ColumnStyles[0].Width = (int)(220 * Look.Scale);
            _picture.Width = (int)(220 * Look.Scale);
            // Bigger text needs the room.
            if (size == 0) { WindowState = FormWindowState.Normal; ClientSize = new Size(960, 600); CenterToScreen(); }
            else WindowState = FormWindowState.Maximized;
        }

        void MenuChanged() { BeginInvoke((Action)BuildMenu); }

        ToolStripMenuItem Switch_(string text, bool on, Action<bool> set)
        {
            return Checked(Item_(text, () =>
            {
                set(!on);
                SaveSettings();
                MenuChanged();
                var name = text.Replace("&", "");
                Speech.Say(on ? S.Off(name) : S.On(name));
            }), text, on);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (_inMenu || (_menu != null && _menu.ContainsFocus)) return base.ProcessCmdKey(ref msg, keyData);
            if (_list.Focused)
            {
                if (keyData == Keys.Left) { Step(-1); return true; }
                if (keyData == Keys.Right) { Step(1); return true; }
                if (keyData == Keys.Enter) { ReadSelected(); return true; }
                if (keyData == (Keys.Shift | Keys.Enter)) { ReadFull(); return true; }
                if (keyData == Keys.Delete) { DeletePost(); return true; }
                if (keyData == (Keys.Shift | Keys.Delete) && IsTelegram(_current)) { TgDeleteMessage(); return true; }
            }
            if (_list.Focused || _bufferList.Focused)
            {
                // Ctrl+Shift+A, since screen readers say "select all" for Ctrl+A. Ctrl+A still works.
                if (keyData == (Keys.Control | Keys.Shift | Keys.A) || keyData == (Keys.Control | Keys.A)) { ToggleAutoRead(); return true; }
                if (keyData == (Keys.Control | Keys.Delete)) { ClearBuffer(); return true; }
                if (keyData == (Keys.Shift | Keys.Left)) { MoveBuffer(-1); return true; }
                if (keyData == (Keys.Shift | Keys.Right)) { MoveBuffer(1); return true; }
            }
            // A multiline text box ignores Ctrl+A by itself. In the post's text, it selects all of it, to copy.
            if (keyData == (Keys.Control | Keys.A) && _full.Focused) { _full.SelectAll(); return true; }
            if (keyData == (Keys.Control | Keys.Enter) && (_list.Focused || _full.Focused)) { OpenInBrowser(); return true; }
            if (keyData == Keys.Escape && (_full.Focused || _bufferList.Focused)) { _list.Focus(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
