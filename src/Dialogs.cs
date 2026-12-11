// Bark Park - small windows: ask for words, choose from a list, search, and filters.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace BarkPark
{
    /// <summary>A plain dialog laid out top to bottom, with standard controls that screen readers know.</summary>
    class Dialog : Form
    {
        protected readonly TableLayoutPanel Body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(12), AutoScroll = true };

        public Dialog(string title, int width, int height)
        {
            Text = title;
            Font = new Font(SystemFonts.MessageBoxFont.FontFamily, Look.DialogPoints);
            AutoScaleMode = AutoScaleMode.Font;
            var area = Screen.PrimaryScreen.WorkingArea;
            float k = Look.DialogPoints / SystemFonts.MessageBoxFont.Size;
            ClientSize = new Size(Math.Min((int)(width * k), area.Width - 80), Math.Min((int)(height * k), area.Height - 120));
            Load += (s, e) => Look.Theme(this);
            // When Bark Park is hidden, or you pressed a key for any program, the window still comes to the front.
            Shown += (s, e) => { Activate(); Foreground.Take(Handle); };
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false; MaximizeBox = false; ShowInTaskbar = false;
            Body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Controls.Add(Body);
        }

        /// <summary>A multiline text box ignores Ctrl+A by itself, so every window makes it select all, to copy.</summary>
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            var box = ActiveControl as TextBox;
            if (keyData == (Keys.Control | Keys.A) && box != null && box.Multiline) { box.SelectAll(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected T Add<T>(T c, string label = null) where T : Control
        {
            if (label != null)
            {
                Body.Controls.Add(new Label { Text = label, AutoSize = true });
                c.AccessibleName = label.Replace("&", "").TrimEnd(':');
            }
            if (!(c is Button) && !(c is CheckBox)) c.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            Body.Controls.Add(c);
            return c;
        }

        protected FlowLayoutPanel Buttons(params Button[] buttons)
        {
            var row = new FlowLayoutPanel { AutoSize = true };
            row.Controls.AddRange(buttons);
            Body.Controls.Add(row);
            return row;
        }

        protected static Button Button(string text, EventHandler click = null, DialogResult result = DialogResult.None)
        {
            var b = new Button { Text = text, AutoSize = true, DialogResult = result };
            if (click != null) b.Click += click;
            return b;
        }
    }

    static class Ask
    {
        /// <summary>Asks for a line of words. Null if cancelled.</summary>
        public static string Words(IWin32Window owner, string title, string label)
        {
            using (var d = new WordsDialog(title, label))
                return d.ShowDialog(owner) == DialogResult.OK ? d.Value.Trim() : null;
        }

        /// <summary>A list to arrow through. Returns the position chosen, or -1.</summary>
        public static int Choose(IWin32Window owner, string title, IList<string> choices)
        {
            using (var d = new ChooseDialog(title, choices))
                return d.ShowDialog(owner) == DialogResult.OK ? d.Index : -1;
        }

        class WordsDialog : Dialog
        {
            readonly TextBox _box = new TextBox();
            public string Value { get { return _box.Text; } }
            public WordsDialog(string title, string label) : base(title, 440, 130)
            {
                Add(_box, label);
                var ok = Button("OK", null, DialogResult.OK);
                var cancel = Button(S.CancelButton, null, DialogResult.Cancel);
                Buttons(ok, cancel);
                AcceptButton = ok; CancelButton = cancel;
            }
        }

        class ChooseDialog : Dialog
        {
            readonly ListBox _list = new ListBox { Height = 200 };
            public int Index { get { return _list.SelectedIndex; } }
            public ChooseDialog(string title, IList<string> choices) : base(title, 440, 280)
            {
                foreach (var c in choices) _list.Items.Add(c);
                if (choices.Count > 0) _list.SelectedIndex = 0;
                _list.AccessibleName = title;
                Add(_list);
                var ok = Button("OK", null, DialogResult.OK);
                var cancel = Button(S.CancelButton, null, DialogResult.Cancel);
                Buttons(ok, cancel);
                AcceptButton = ok; CancelButton = cancel;
                _list.DoubleClick += (s, e) => DialogResult = DialogResult.OK;
            }
        }
    }

    /// <summary>
    /// Text to read at your own pace: a read-only box you can arrow through line by line,
    /// instead of a message box that a screen reader reads all at once.
    /// </summary>
    class TextViewDialog : Dialog
    {
        readonly TextBox _text = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Height = 220, WordWrap = true };

        public TextViewDialog(string title, string text) : base(title, 480, 320)
        {
            _text.Text = (text ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n");
            Add(_text, title + ":");
            var close = Button(S.CloseButton, null, DialogResult.Cancel);
            Buttons(close);
            CancelButton = close;
            // Start at the top, with nothing selected, so reading begins on the first line.
            Shown += (s, e) => { _text.Focus(); _text.Select(0, 0); _text.ScrollToCaret(); };
        }

        public static void View(IWin32Window owner, string title, string text)
        {
            using (var d = new TextViewDialog(title, text)) d.ShowDialog(owner);
        }
    }

    class SearchDialog : Dialog
    {
        readonly TextBox _words = new TextBox();
        readonly ComboBox _kind = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        public string Words { get { return _words.Text.Trim(); } }
        public string Kind { get { return new[] { "accounts", "hashtags", "statuses" }[_kind.SelectedIndex]; } }

        public SearchDialog() : base(S.SearchTitle, 440, 180)
        {
            Add(_words, S.SearchLabel);
            _kind.Items.AddRange(S.SearchKinds);
            _kind.SelectedIndex = 0;
            Add(_kind, S.SearchKindLabel);
            var ok = Button("OK", null, DialogResult.OK);
            var cancel = Button(S.CancelButton, null, DialogResult.Cancel);
            Buttons(ok, cancel);
            AcceptButton = ok; CancelButton = cancel;
        }
    }

    class FiltersDialog : Dialog
    {
        readonly Settings _s;
        readonly ListBox _list = new ListBox { Height = 120 };
        readonly ComboBox _kind = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        readonly TextBox _value = new TextBox();

        public FiltersDialog(Settings settings) : base(S.FiltersTitle, 480, 500)
        {
            _s = settings;
            if (_s.Filters == null) _s.Filters = new List<Filter>();
            Add(_list, S.FiltersList);
            var remove = Button(S.FilterRemove, (s, e) => Remove());
            Buttons(remove);
            _kind.Items.AddRange(S.FilterKinds);
            _kind.SelectedIndex = 0;
            Add(_kind, S.FilterKindLabel);
            Add(_value, S.FilterValueLabel);
            var add = Button(S.FilterAdd, (s, e) => AddFilter());
            Buttons(add);
            Check(S.HideBoosts, _s.HideBoosts, v => _s.HideBoosts = v);
            Check(S.HideReplies, _s.HideReplies, v => _s.HideReplies = v);
            Check(S.HideNoDescription, _s.HideNoDescription, v => _s.HideNoDescription = v);
            var close = Button(S.CloseButton, null, DialogResult.Cancel);
            Buttons(close);
            CancelButton = close;
            _value.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; AddFilter(); } };
            _list.KeyDown += (s, e) => { if (e.KeyCode == Keys.Delete) Remove(); };
            Show_();
        }

        void Check(string text, bool on, Action<bool> set)
        {
            var box = new CheckBox { Text = text, Checked = on, AutoSize = true };
            box.CheckedChanged += (s, e) => set(box.Checked);
            Add(box);
        }

        void Show_()
        {
            int at = _list.SelectedIndex;
            _list.Items.Clear();
            foreach (var f in _s.Filters) _list.Items.Add(S.FilterKinds[f.Type] + ": " + f.Value);
            if (_list.Items.Count > 0) _list.SelectedIndex = Math.Max(0, Math.Min(at, _list.Items.Count - 1));
        }

        void AddFilter()
        {
            var type = (FilterType)_kind.SelectedIndex;
            var value = Filters.Tidy(type, _value.Text);
            if (value.Length == 0) { MessageBox.Show(this, S.FilterBad, Text); return; }
            _s.Filters.Add(new Filter { Type = (int)type, Value = value });
            _value.Clear();
            Show_();
            _list.SelectedIndex = _list.Items.Count - 1;
            Speech.Say(_list.Items[_list.SelectedIndex] + " added.");
        }

        void Remove()
        {
            if (_list.SelectedIndex < 0) return;
            var gone = (string)_list.Items[_list.SelectedIndex];
            _s.Filters.RemoveAt(_list.SelectedIndex);
            Show_();
            Speech.Say(gone + " removed.");
        }
    }

    class SoundsDialog : Dialog
    {
        readonly Settings _s;
        readonly ListBox _list = new ListBox { Height = 180 };

        public SoundsDialog(Settings settings) : base(S.SoundsTitle, 560, 330)
        {
            _s = settings;
            Add(_list, S.SoundsList);
            var play = Button(S.SoundPlay, (s, e) => Play());
            Buttons(play, Button(S.SoundPick, (s, e) => Pick()), Button(S.SoundNone, (s, e) => Set("")), Button(S.SoundUsual, (s, e) => Set(null)));
            var close = Button(S.CloseButton, null, DialogResult.Cancel);
            Buttons(close);
            CancelButton = close;
            AcceptButton = play;
            Fill(0);
        }

        string Current { get { return _list.SelectedIndex < 0 ? null : Sounds.Names[_list.SelectedIndex]; } }

        void Fill(int at)
        {
            _list.Items.Clear();
            foreach (var n in Sounds.Names) _list.Items.Add(Sounds.Describe(_s, n));
            _list.SelectedIndex = at;
        }

        void Play()
        {
            if (Current != null && !Sounds.PlayFile(Sounds.FileFor(_s, Current))) Speech.Say(S.SoundCannot);
        }

        void Pick()
        {
            if (Current == null) return;
            var now = Sounds.FileFor(_s, Current);
            using (var open = new OpenFileDialog
            {
                Filter = "Wave sounds|*.wav",
                InitialDirectory = now == null ? Sounds.WindowsMedia : System.IO.Path.GetDirectoryName(now)
            })
            {
                if (open.ShowDialog(this) != DialogResult.OK) return;
                Set(open.FileName);
                Play();
            }
        }

        void Set(string file)
        {
            if (Current == null) return;
            int at = _list.SelectedIndex;
            Sounds.Choose(_s, Current, file);
            Fill(at);
            _list.Focus();
        }
    }
}
