// Bark Park - the Telegram windows: signing in, and writing a message.

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BarkPark
{
    /// <summary>One thing to type, with its explanation. Used for the code and the two-step password.</summary>
    class TgAskDialog : Dialog
    {
        readonly TextBox _box = new TextBox();
        public string Value { get { return _box.Text.Trim(); } }

        public TgAskDialog(string title, string label, bool secret) : base(title, 480, 150)
        {
            if (secret) _box.UseSystemPasswordChar = true;
            Add(_box, label);
            var ok = Button(S.TgContinue, null, DialogResult.OK);
            var cancel = Button(S.CancelButton, null, DialogResult.Cancel);
            Buttons(ok, cancel);
            AcceptButton = ok; CancelButton = cancel;
        }
    }

    /// <summary>Control+F in Telegram: the words, and where to look.</summary>
    class TgSearchDialog : Dialog
    {
        public enum Where { AllChats, ThisChat, People }

        readonly TextBox _words = new TextBox();
        readonly ComboBox _kind = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        readonly Where[] _kinds;

        public string Words { get { return _words.Text.Trim(); } }
        public Where Kind { get { return _kinds[_kind.SelectedIndex]; } }

        /// <param name="chat">The chat you're in or have selected, offered as a place to search; null for none.</param>
        /// <param name="inChat">True when you're in that chat, so searching it is the likely wish.</param>
        public TgSearchDialog(string chat, bool inChat) : base(S.TgSearchTitle, 440, 180)
        {
            Add(_words, S.SearchLabel);
            _kinds = chat == null ? new[] { Where.AllChats, Where.People } : new[] { Where.AllChats, Where.ThisChat, Where.People };
            foreach (var k in _kinds)
                _kind.Items.Add(k == Where.AllChats ? S.TgSearchAll : k == Where.ThisChat ? S.TgSearchIn(chat) : S.TgSearchPeople);
            _kind.SelectedIndex = chat != null && inChat ? 1 : 0;
            Add(_kind, S.SearchKindLabel);
            var ok = Button("OK", null, DialogResult.OK);
            var cancel = Button(S.CancelButton, null, DialogResult.Cancel);
            Buttons(ok, cancel);
            AcceptButton = ok; CancelButton = cancel;
        }
    }

    class TgSignInDialog : Dialog
    {
        readonly TextBox _id = new TextBox(), _hash = new TextBox { UseSystemPasswordChar = true }, _phone = new TextBox();
        readonly CheckBox _show = new CheckBox { Text = S.TgShowHash, AutoSize = true };
        readonly Button _go;
        readonly Action<TelegramAccount> _save;
        bool _busy;

        /// <summary>The signed-in connection, if it worked.</summary>
        public TelegramService Service { get; private set; }

        /// <summary>
        /// True when this build carries Bark Park's own api_id and api_hash, so people only type their phone number.
        /// Builds without one (from the public source) ask for your own, from my.telegram.org.
        /// </summary>
        static bool BuiltIn { get { return TelegramAppKey.Id > 0 && TelegramAppKey.Hash.Length == 32; } }

        public TgSignInDialog(Action<TelegramAccount> save) : base(S.TgSignInTitle, 520, BuiltIn ? 220 : 360)
        {
            _save = save;
            Body.Controls.Add(new Label { Text = BuiltIn ? S.TgIntroPhone : S.TgIntro, AutoSize = true, MaximumSize = new System.Drawing.Size(480, 0) });
            if (!BuiltIn)
            {
                Add(_id, S.TgIdLabel);
                Add(_hash, S.TgHashLabel);
                Add(_show);
            }
            Add(_phone, S.TgPhoneLabel);
            _show.CheckedChanged += (s, e) => _hash.UseSystemPasswordChar = !_show.Checked;
            _go = Button(S.TgContinue, (s, e) => Go());
            var cancel = Button(S.CancelButton, null, DialogResult.Cancel);
            Buttons(_go, cancel);
            AcceptButton = _go; CancelButton = cancel;
            FormClosing += (s, e) => { if (_busy) e.Cancel = true; };
        }

        async void Go()
        {
            if (_busy) return;
            int id = TelegramAppKey.Id;
            var hash = BuiltIn ? TelegramAppKey.Hash : _hash.Text.Trim();
            var phone = new string(_phone.Text.Where(c => char.IsDigit(c) || c == '+').ToArray());
            if (!BuiltIn)
            {
                if (!int.TryParse(_id.Text.Trim(), out id) || id <= 0) { Problem(S.TgNeedId, _id); return; }
                if (hash.Length != 32 || !hash.All(Uri.IsHexDigit)) { Problem(S.TgNeedHash, _hash); return; }
            }
            if (!phone.StartsWith("+") || phone.Length < 8) { Problem(S.TgNeedPhone, _phone); return; }
            _busy = true;
            _go.Enabled = false;
            Speech.Say(S.TgConnecting);
            // Nothing is written to the disk until the sign-in has worked.
            bool worked = false;
            var account = new TelegramAccount { ApiId = id, ApiHash = hash, Phone = phone };
            TelegramService service = null;
            try
            {
                string next;
                for (int attempt = 1; ; attempt++)
                {
                    service = new TelegramService(account, a => { if (worked) _save(a); });
                    try { next = await service.SignIn(phone); break; }
                    // The handshake with a Telegram server very occasionally fails its own check: start again quietly.
                    catch (Exception ex) when (attempt < 3 && TelegramService.HandshakeGlitch(ex))
                    {
                        service.Dispose();
                        service = null;
                        account.Session = null;
                    }
                }
                for (int tries = 0; next != null && tries < 6; tries++)
                {
                    if (next == "name") { MessageBox.Show(this, S.TgNoAccount, Text); return; }
                    var secret = next == "password";
                    if (next != "verification_code" && !secret) { MessageBox.Show(this, S.TgUnexpected(next), Text); return; }
                    using (var ask = new TgAskDialog(Text, secret ? S.TgPasswordLabel : S.TgCodeLabel, secret))
                    {
                        if (ask.ShowDialog(this) != DialogResult.OK) return;
                        Speech.Say(S.TgConnecting);
                        next = await service.SignIn(ask.Value);
                    }
                }
                if (next != null) { MessageBox.Show(this, S.TgGaveUp, Text); return; }
                worked = true;
                _save(account);
                Service = service;
                _busy = false;
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex) { MessageBox.Show(this, TelegramService.Explain(ex), Text); }
            finally
            {
                _busy = false;
                if (Service == null && service != null) service.Dispose();
                if (!IsDisposed) _go.Enabled = true;
            }
        }

        void Problem(string words, Control at)
        {
            MessageBox.Show(this, words, Text);
            at.Focus();
        }
    }

    class TgMessageDialog : Dialog
    {
        readonly TextBox _text = new TextBox { Multiline = true, Height = 130, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true };
        readonly Func<string, string, Task> _send;
        readonly Action _typing;
        readonly Button _attach;
        readonly string _was;
        readonly bool _mayBeEmpty;
        DateTime _toldTyping;
        bool _sending, _sent;
        /// <summary>The file to send with the words, or null.</summary>
        string _file;

        /// <summary>
        /// For a new message: closed without sending, the words are kept as the chat's draft (as Telegram's apps
        /// do) instead of asking whether to throw them away.
        /// </summary>
        readonly bool _drafts;

        /// <summary>The words as they were when the window closed without sending; null if it was sent.</summary>
        public string Unsent { get { return _sent ? null : _text.Text.Trim().Replace("\r\n", "\n"); } }

        /// <param name="send">Gets the words and the file chosen (null for none).</param>
        /// <param name="text">For editing: the words as they are now. Editing has no Attach button.</param>
        /// <param name="mayBeEmpty">For editing a picture or file: its words can all be taken away.</param>
        /// <param name="draft">For a new message: the chat's draft, to carry on with. Unsent words are kept as the draft.</param>
        public TgMessageDialog(string title, Func<string, string, Task> send, Action typing, string text = null, bool mayBeEmpty = false, string draft = null, bool drafts = false)
            : base(title, 520, 260)
        {
            _send = send;
            _typing = typing;
            _was = text;
            _mayBeEmpty = mayBeEmpty;
            _drafts = drafts && text == null;
            Add(_text, S.TgMessageLabel);
            if (text != null) _text.Text = text.Replace("\r\n", "\n").Replace("\n", "\r\n");
            else if (!string.IsNullOrEmpty(draft))
            {
                _text.Text = draft.Replace("\r\n", "\n").Replace("\n", "\r\n");
                // Carrying on from the end of it.
                _text.SelectionStart = _text.TextLength;
            }
            var go = Button(text != null ? S.SaveButton : S.SendButton, (s, e) => Go());
            var cancel = Button(S.CancelButton, null, DialogResult.Cancel);
            if (text == null)
            {
                _attach = Button(S.AttachButton, (s, e) => Attach());
                Buttons(go, _attach, cancel);
            }
            else Buttons(go, cancel);
            CancelButton = cancel;
            _text.TextChanged += (s, e) =>
            {
                if (_was != null || _text.TextLength == 0 || DateTime.UtcNow - _toldTyping < TimeSpan.FromSeconds(5)) return;
                _toldTyping = DateTime.UtcNow;
                _typing();
            };
            FormClosing += (s, e) =>
            {
                if (_sending) { e.Cancel = true; return; }
                if (_drafts)
                {
                    // The words become the draft; only a file would be lost.
                    if (!_sent && _file != null &&
                        MessageBox.Show(this, S.TgDiscardFile, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                            MessageBoxDefaultButton.Button2) != DialogResult.Yes) e.Cancel = true;
                    return;
                }
                bool changed = _was != null ? _text.Text.Trim() != _was.Trim() : _text.Text.Trim().Length > 0 || _file != null;
                if (!_sent && changed &&
                    MessageBox.Show(this, S.TgDiscard, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                        MessageBoxDefaultButton.Button2) != DialogResult.Yes) e.Cancel = true;
            };
        }

        /// <summary>One file at a time, as Telegram's own apps send them. Pressed again, it takes the file away.</summary>
        void Attach()
        {
            if (_sending) return;
            if (_file != null)
            {
                Speech.Say(S.TgFileRemoved(Path.GetFileName(_file)));
                _file = null;
                _attach.Text = S.AttachButton;
                return;
            }
            using (var open = new OpenFileDialog { Filter = S.TgFileTypes })
            {
                if (open.ShowDialog(this) != DialogResult.OK) return;
                var size = new FileInfo(open.FileName).Length;
                if (size == 0) { MessageBox.Show(this, S.TgFileEmpty, Text); return; }
                if (size > MostBytes) { MessageBox.Show(this, S.TgFileTooBig, Text); return; }
                _file = open.FileName;
            }
            var name = Path.GetFileName(_file);
            _attach.Text = S.TgRemoveFileButton(name.Replace("&", "&&"));
            Speech.Say(S.TgFileAttached(name));
            _text.Focus();
        }

        /// <summary>Telegram takes files up to 2 GB.</summary>
        const long MostBytes = 2000L * 1024 * 1024;

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.Enter)) { Go(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        async void Go()
        {
            if (_sending) return;
            var words = _text.Text.Trim().Replace("\r\n", "\n");
            if (words.Length == 0 && _file == null && !_mayBeEmpty) { Speech.Say(S.TgEmpty); return; }
            // Words under a picture or file can be shorter than a message.
            int most = _file != null || _mayBeEmpty ? 1024 : 4096;
            if (words.Length > most) { MessageBox.Show(this, S.TgTooLong(words.Length - most), Text); return; }
            if (_was != null && words == _was.Trim().Replace("\r\n", "\n")) { _sent = true; DialogResult = DialogResult.Cancel; return; }
            _sending = true;
            if (_file != null) Speech.Say(S.TgSendingFile);
            try
            {
                await _send(words, _file);
                _sent = true;
                _sending = false;
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                _sending = false;
                // The window stays open, so nothing you typed is lost.
                MessageBox.Show(this, (_was != null ? S.TgEditFailed : S.TgSendFailed) + TelegramService.Explain(ex), Text);
            }
        }
    }
}
