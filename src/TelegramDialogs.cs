// Bark Park - the Telegram windows: signing in, and writing a message.

using System;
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

        public TgSignInDialog(Action<TelegramAccount> save) : base(S.TgSignInTitle, 520, 360)
        {
            _save = save;
            Body.Controls.Add(new Label { Text = S.TgIntro, AutoSize = true, MaximumSize = new System.Drawing.Size(480, 0) });
            Add(_id, S.TgIdLabel);
            Add(_hash, S.TgHashLabel);
            Add(_show);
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
            int id;
            var hash = _hash.Text.Trim();
            var phone = new string(_phone.Text.Where(c => char.IsDigit(c) || c == '+').ToArray());
            if (!int.TryParse(_id.Text.Trim(), out id) || id <= 0) { Problem(S.TgNeedId, _id); return; }
            if (hash.Length != 32 || !hash.All(Uri.IsHexDigit)) { Problem(S.TgNeedHash, _hash); return; }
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
                service = new TelegramService(account, a => { if (worked) _save(a); });
                var next = await service.SignIn(phone);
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
        readonly Func<string, Task> _send;
        readonly Action _typing;
        DateTime _toldTyping;
        bool _sending, _sent;

        public TgMessageDialog(string title, Func<string, Task> send, Action typing) : base(title, 520, 260)
        {
            _send = send;
            _typing = typing;
            Add(_text, S.TgMessageLabel);
            var go = Button(S.SendButton, (s, e) => Go());
            var cancel = Button(S.CancelButton, null, DialogResult.Cancel);
            Buttons(go, cancel);
            CancelButton = cancel;
            _text.TextChanged += (s, e) =>
            {
                if (_text.TextLength == 0 || DateTime.UtcNow - _toldTyping < TimeSpan.FromSeconds(5)) return;
                _toldTyping = DateTime.UtcNow;
                _typing();
            };
            FormClosing += (s, e) =>
            {
                if (_sending) { e.Cancel = true; return; }
                if (!_sent && _text.Text.Trim().Length > 0 &&
                    MessageBox.Show(this, S.TgDiscard, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                        MessageBoxDefaultButton.Button2) != DialogResult.Yes) e.Cancel = true;
            };
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.Enter)) { Go(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        async void Go()
        {
            if (_sending) return;
            var words = _text.Text.Trim().Replace("\r\n", "\n");
            if (words.Length == 0) { Speech.Say(S.TgEmpty); return; }
            if (words.Length > 4096) { MessageBox.Show(this, S.TgTooLong(words.Length - 4096), Text); return; }
            _sending = true;
            try
            {
                await _send(words);
                _sent = true;
                _sending = false;
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                _sending = false;
                // The window stays open, so nothing you typed is lost.
                MessageBox.Show(this, S.TgSendFailed + TelegramService.Explain(ex), Text);
            }
        }
    }
}
