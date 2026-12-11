// Bark Park - Telegram windows for looking after a group: choosing from a list, ticking what is allowed, and topics.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BarkPark
{
    /// <summary>A short list to choose one thing from. Enter chooses, Escape cancels.</summary>
    class TgPickDialog : Dialog
    {
        readonly ListBox _list = new ListBox { Height = 220 };
        /// <summary>The chosen row, or -1.</summary>
        public int Index { get { return _list.SelectedIndex; } }

        public TgPickDialog(string title, string label, IList<string> items, int selected = 0) : base(title, 520, 380)
        {
            foreach (var i in items) _list.Items.Add(i);
            if (_list.Items.Count > 0) _list.SelectedIndex = Math.Max(0, Math.Min(selected, _list.Items.Count - 1));
            Add(_list, label);
            var ok = Button("OK", null, DialogResult.OK);
            var cancel = Button(S.CancelButton, null, DialogResult.Cancel);
            Buttons(ok, cancel);
            AcceptButton = ok; CancelButton = cancel;
            _list.DoubleClick += (s, e) => { if (_list.SelectedIndex >= 0) DialogResult = DialogResult.OK; };
        }

        /// <summary>Asks, and returns the row chosen, or -1 if cancelled.</summary>
        public static int Choose(IWin32Window owner, string title, string label, IList<string> items, int selected = 0)
        {
            using (var d = new TgPickDialog(title, label, items, selected))
                return d.ShowDialog(owner) == DialogResult.OK ? d.Index : -1;
        }
    }

    /// <summary>A list of things to tick. Space ticks and unticks.</summary>
    class TgChecksDialog : Dialog
    {
        readonly CheckedListBox _list = new CheckedListBox { Height = 260, CheckOnClick = true };
        public List<bool> Ticked { get { return Enumerable.Range(0, _list.Items.Count).Select(i => _list.GetItemChecked(i)).ToList(); } }

        public TgChecksDialog(string title, string label, IList<string> names, IList<bool> ticked) : base(title, 520, 440)
        {
            for (int i = 0; i < names.Count; i++) _list.Items.Add(names[i], ticked[i]);
            if (_list.Items.Count > 0) _list.SelectedIndex = 0;
            Add(_list, label);
            var ok = Button("OK", null, DialogResult.OK);
            var cancel = Button(S.CancelButton, null, DialogResult.Cancel);
            Buttons(ok, cancel);
            AcceptButton = ok; CancelButton = cancel;
        }

        /// <summary>Asks, and returns which are ticked, or null if cancelled.</summary>
        public static List<bool> Choose(IWin32Window owner, string title, string label, IList<string> names, IList<bool> ticked)
        {
            using (var d = new TgChecksDialog(title, label, names, ticked))
                return d.ShowDialog(owner) == DialogResult.OK ? d.Ticked : null;
        }
    }

    /// <summary>The topics of a group: open one, make one, rename, close or pin.</summary>
    class TgTopicsDialog : Dialog
    {
        readonly TelegramService _tg;
        readonly string _key;
        readonly ListBox _list = new ListBox { Height = 240 };
        bool _busy;
        List<TgTopic> _topics;

        /// <summary>The topic to open, if one was chosen.</summary>
        public TgTopic Opened;

        public TgTopicsDialog(TelegramService tg, string key, string group, List<TgTopic> topics) : base("Topics in " + group, 540, 440)
        {
            _tg = tg;
            _key = key;
            Add(_list, "Topics (Enter opens one)");
            Show_(topics);
            Buttons(Button("&Open", (s, e) => Open()), Button("&New topic...", (s, e) => Create()), Button("&Rename...", (s, e) => Rename()));
            Buttons(Button("&Close or reopen", (s, e) => CloseOrOpen()), Button("&Pin or unpin", (s, e) => Pin()));
            var close = Button(S.CloseButton, null, DialogResult.Cancel);
            Buttons(close);
            CancelButton = close;
            _list.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Open(); } };
            _list.DoubleClick += (s, e) => Open();
        }

        void Show_(List<TgTopic> topics)
        {
            _topics = topics;
            int at = _list.SelectedIndex;
            _list.Items.Clear();
            foreach (var t in topics) _list.Items.Add(t);
            if (_list.Items.Count > 0) _list.SelectedIndex = Math.Max(0, Math.Min(at, _list.Items.Count - 1));
        }

        TgTopic Here()
        {
            var t = _list.SelectedItem as TgTopic;
            if (t == null) Speech.Say("Choose a topic first.");
            return t;
        }

        void Open()
        {
            var t = Here();
            if (t == null) return;
            Opened = t;
            DialogResult = DialogResult.OK;
        }

        async Task Do(Func<Task<string>> act)
        {
            if (_busy) { Speech.Say(S.Busy); return; }
            _busy = true;
            try
            {
                var said = await act();
                if (!IsDisposed) Show_(await _tg.Topics(_key));
                if (said != null) Speech.Say(said);
            }
            catch (Exception ex)
            {
                Sounds.Play("error");
                if (!IsDisposed) MessageBox.Show(this, TelegramService.Explain(ex), Text);
            }
            finally { _busy = false; }
        }

        async void Create()
        {
            var name = Ask.Words(this, "New topic", "Name of the new topic:");
            if (string.IsNullOrEmpty(name)) return;
            await Do(async () => { await _tg.NewTopic(_key, name); return "Topic made: " + name + "."; });
        }

        async void Rename()
        {
            var t = Here();
            if (t == null) return;
            var name = Ask.Words(this, "Rename the topic", "New name:");
            if (string.IsNullOrEmpty(name)) return;
            await Do(async () => { await _tg.EditTopic(_key, t.Id, name, null); return "Renamed to " + name + "."; });
        }

        async void CloseOrOpen()
        {
            var t = Here();
            if (t == null) return;
            await Do(async () => { await _tg.EditTopic(_key, t.Id, null, !t.Closed); return t.Closed ? "Topic opened again." : "Topic closed."; });
        }

        async void Pin()
        {
            var t = Here();
            if (t == null) return;
            await Do(async () => { await _tg.PinTopic(_key, t.Id, !t.Pinned); return t.Pinned ? "Topic unpinned." : "Topic pinned."; });
        }
    }
}
