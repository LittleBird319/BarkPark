// Bark Park - writing a post or a reply, or editing one of yours.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace BarkPark
{
    class ComposeDialog : Dialog
    {
        static readonly string[] Codes = { "public", "unlisted", "private", "direct" };

        class Attachment
        {
            public string File, Description, Id;
            public override string ToString() { return Path.GetFileName(File) + ": " + (Description.Length > 0 ? Description : S.NoDescription); }
        }

        readonly Mastodon _api;
        readonly string _replyTo;
        readonly int _limit;
        string _key = Guid.NewGuid().ToString();
        bool _sensitive;
        readonly TextBox _text = new TextBox { Multiline = true, Height = 130, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true };
        readonly TextBox _warning = new TextBox();
        readonly ComboBox _who = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        readonly ListBox _files = new ListBox { Height = 60 };
        readonly Label _count = new Label { AutoSize = true };
        readonly Button _send;
        string _original, _originalWarning, _originalFiles;
        bool _sending, _sent;
        Status _editing;
        NewPoll _poll;
        /// <summary>The post being quoted, if any.</summary>
        public string QuoteId;
        Button _pollButton;

        /// <summary>What the server allows in a poll.</summary>
        public static PollLimits Polls = new PollLimits();

        /// <summary>The post as the server has it after an edit.</summary>
        public Status Edited { get; private set; }

        public ComposeDialog(Mastodon api, int limit, string title, string replyTo, string start, string warning, string visibility)
            : base(title, 520, 530)
        {
            _api = api; _limit = limit; _replyTo = replyTo; _original = start; _originalWarning = warning ?? ""; _originalFiles = "";
            Add(_text, S.PostLabel);
            Body.Controls.Add(_count);
            Add(_warning, S.WarningLabel);
            _who.Items.AddRange(S.Visibilities);
            _who.SelectedIndex = Math.Max(0, Array.IndexOf(Codes, visibility));
            Add(_who, S.VisibilityLabel);
            Add(_files, S.AttachmentsLabel);
            _pollButton = Button(S.AddPollButton, (s, e) => EditPoll());
            Buttons(Button(S.AttachButton, (s, e) => Attach()), Button(S.RemoveButton, (s, e) => RemoveFile()), _pollButton);
            _send = Button(S.SendButton, (s, e) => Send());
            var cancel = Button(S.CancelButton, null, DialogResult.Cancel);
            Buttons(_send, cancel);
            CancelButton = cancel;
            _text.TextChanged += (s, e) => Count();
            _warning.TextChanged += (s, e) => Count();
            _text.Text = start;
            _warning.Text = warning ?? "";
            _text.Select(_text.TextLength, 0);
            Count();
            FormClosing += Closing_;
        }

        /// <summary>Editing: the same window, filled with what you typed before.</summary>
        public ComposeDialog(Mastodon api, int limit, Status post, StatusSource source)
            : this(api, limit, S.EditTitle, null, (source.Text ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n"), source.SpoilerText, post.Visibility)
        {
            _editing = post;
            _who.Enabled = false;
            _pollButton.Visible = false;
            _send.Text = S.SaveButton;
            if (post.Attachments != null)
                foreach (var m in post.Attachments)
                    _files.Items.Add(new Attachment { Id = m.Id, File = S.AlreadyAttached(m.Type), Description = m.Description ?? "" });
            _originalFiles = Files();
        }

        /// <summary>
        /// For a post that was deleted to be posted again but didn't go out: put its attachments back,
        /// and ask before throwing any of it away.
        /// </summary>
        public void Rescue(Status post, string key)
        {
            _key = key;
            _sensitive = post.Sensitive;
            _original = "";
            _originalWarning = "";
            if (post.Attachments != null)
                foreach (var m in post.Attachments)
                    _files.Items.Add(new Attachment { Id = m.Id, File = S.AlreadyAttached(m.Type), Description = m.Description ?? "" });
        }

        void SwitchWho()
        {
            if (_editing != null) { Speech.Say(S.NoSwitchWhileEditing); return; }
            var to = Mastodon.Switched(Codes[_who.SelectedIndex]);
            if (to == null) { Speech.Say(S.NoSwitchDirect); return; }
            _who.SelectedIndex = Array.IndexOf(Codes, to);
            Speech.Say(S.NowWho(to));
        }

        string Files() { return string.Join("|", _files.Items.Cast<Attachment>().Select(a => a.Id ?? a.File)); }

        /// <summary>Counted the way Mastodon does: links count as 23, and a mention's server doesn't count.</summary>
        public static int Length(string text, string warning)
        {
            var t = Regex.Replace(text.Replace("\r\n", "\n"), @"https?://\S+", new string('x', 23));
            t = Regex.Replace(t, @"(?<![\w/])@(\w+)@[\w.-]+\w", "@$1");
            var all = t + warning;
            return all.Length - all.Count(char.IsLowSurrogate);
        }

        void Count() { _count.Text = S.Characters(Length(_text.Text, _warning.Text), _limit); }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.Enter)) { Send(); return true; }
            if (keyData == (Keys.Control | Keys.Shift | Keys.P)) { SwitchWho(); return true; }
            if (keyData == Keys.F2) { Speech.Say(_count.Text); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void Attach()
        {
            if (_sending) return;
            if (_poll != null) { Speech.Say(S.PollOrFiles); return; }
            if (_files.Items.Count >= 4) { Speech.Say(S.TooManyFiles); return; }
            using (var open = new OpenFileDialog
            {
                Filter = "Pictures, sound and video|*.jpg;*.jpeg;*.png;*.gif;*.webp;*.mp3;*.wav;*.ogg;*.opus;*.m4a;*.flac;*.mp4;*.m4v;*.mov;*.webm|All files|*.*"
            })
            {
                if (open.ShowDialog(this) != DialogResult.OK) return;
                var description = Ask.Words(this, Path.GetFileName(open.FileName), S.DescribePrompt);
                if (description == null) return;
                _files.Items.Add(new Attachment { File = open.FileName, Description = description });
                _files.SelectedIndex = _files.Items.Count - 1;
            }
        }

        void EditPoll()
        {
            if (_sending) return;
            if (_files.Items.Count > 0) { Speech.Say(S.PollOrFiles); return; }
            using (var d = new PollDialog(_poll, Polls))
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                _poll = d.Result;
            }
            _pollButton.Text = _poll == null ? S.AddPollButton : S.ChangePollButton(_poll.Answers.Count);
            Speech.Say(_poll == null ? S.PollRemoved : S.PollAdded(_poll.Answers.Count));
        }

        void RemoveFile()
        {
            if (!_sending && _files.SelectedIndex >= 0) _files.Items.RemoveAt(_files.SelectedIndex);
        }

        async void Send()
        {
            if (_sending) return;
            var text = _text.Text.Replace("\r\n", "\n").Trim();
            if (text.Length == 0 && _files.Items.Count == 0) { Speech.Say(S.NothingToPost); return; }
            if (_poll != null && text.Length == 0) { Speech.Say(S.PollNeedsQuestion); _text.Focus(); return; }
            _sending = true;
            _send.Enabled = false;
            Speech.Say(_editing == null ? S.Posting : S.Saving);
            try
            {
                var ids = new List<string>();
                foreach (Attachment a in _files.Items)
                {
                    if (a.Id == null) a.Id = await _api.Upload(a.File, a.Description);
                    ids.Add(a.Id);
                }
                var warning = _warning.Text.Trim();
                if (_editing == null) await _api.Publish(text, _replyTo, warning, Codes[_who.SelectedIndex], ids, _key, _sensitive, _poll, QuoteId);
                else Edited = await _api.Edit(_editing.Id, text, warning, _editing.Sensitive || warning.Length > 0, ids);
                _sent = true;
                if (!IsDisposed) DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                _sending = false;
                _send.Enabled = true;
                Sounds.Play("error");
                MessageBox.Show(this, S.FetchFailed + ex.Message, Text);
                _text.Focus();
            }
        }

        void Closing_(object sender, FormClosingEventArgs e)
        {
            if (_sent) return;
            if (_sending) { e.Cancel = true; Speech.Say(S.Posting); return; }
            if ((_text.Text.Trim() != _original.Trim() || _warning.Text.Trim() != _originalWarning.Trim() || Files() != _originalFiles || _poll != null) &&
                MessageBox.Show(this, S.DiscardQuestion, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                e.Cancel = true;
        }
    }
}
