// Bark Park - writing a poll and voting in one.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace BarkPark
{
    class PollDialog : Dialog
    {
        static readonly int[] Lengths = { 300, 1800, 3600, 21600, 43200, 86400, 259200, 604800 };

        readonly List<TextBox> _answers = new List<TextBox>();
        readonly List<int> _seconds;
        readonly ComboBox _length = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        readonly CheckBox _multiple = new CheckBox { Text = S.PollMultiple, AutoSize = true };

        /// <summary>The poll after OK. Null if it was removed.</summary>
        public NewPoll Result { get; private set; }

        public PollDialog(NewPoll poll, PollLimits limits) : base(S.PollTitle, 440, 460)
        {
            Result = poll;
            int count = limits.MaxOptions > 1 ? limits.MaxOptions : 4;
            int letters = limits.MaxCharacters > 0 ? limits.MaxCharacters : 50;
            for (int i = 0; i < count; i++)
            {
                var box = new TextBox { MaxLength = letters };
                if (poll != null && i < poll.Answers.Count) box.Text = poll.Answers[i];
                _answers.Add(box);
                Add(box, S.PollAnswer(i + 1));
            }
            _seconds = Lengths.Where(s => s >= limits.MinExpiration && (limits.MaxExpiration == 0 || s <= limits.MaxExpiration)).ToList();
            foreach (var s in _seconds) _length.Items.Add(S.PollLength(s));
            _length.SelectedIndex = Math.Max(0, _seconds.IndexOf(poll == null ? 86400 : poll.Seconds));
            Add(_length, S.PollLengthLabel);
            _multiple.Checked = poll != null && poll.Multiple;
            Add(_multiple);
            var ok = Button("OK", (s, e) => Done());
            var cancel = Button(S.CancelButton, null, DialogResult.Cancel);
            if (poll == null) Buttons(ok, cancel);
            else Buttons(ok, Button(S.PollRemove, (s, e) => { Result = null; DialogResult = DialogResult.OK; }), cancel);
            AcceptButton = ok; CancelButton = cancel;
        }

        void Done()
        {
            var answers = _answers.Select(b => b.Text.Trim()).Where(t => t.Length > 0).ToList();
            if (answers.Count < 2) { Complain(S.PollNeedsTwo); return; }
            if (answers.Distinct().Count() < answers.Count) { Complain(S.PollSame); return; }
            Result = new NewPoll { Answers = answers, Seconds = _seconds[_length.SelectedIndex], Multiple = _multiple.Checked };
            DialogResult = DialogResult.OK;
        }

        void Complain(string words)
        {
            MessageBox.Show(this, words, Text);
            _answers[0].Focus();
        }
    }

    /// <summary>
    /// Nothing is picked to begin with, because a vote can't be taken back. One answer is a list;
    /// several are check boxes, which screen readers report as checked or not checked.
    /// </summary>
    class VoteDialog : Dialog
    {
        readonly ListBox _list = new ListBox { Height = 120 };
        readonly List<CheckBox> _boxes = new List<CheckBox>();

        public List<int> Choices { get; private set; }

        public VoteDialog(Poll poll, string question) : base(S.VoteTitle, 440, 360)
        {
            if (question.Length > 0) Body.Controls.Add(new Label { Text = question, AutoSize = true, MaximumSize = new System.Drawing.Size(400, 0), UseMnemonic = false });
            if (poll.Multiple)
                foreach (var o in poll.Options)
                {
                    var box = new CheckBox { Text = o.Title, AutoSize = true, UseMnemonic = false };
                    _boxes.Add(box);
                    Add(box);
                }
            else
            {
                foreach (var o in poll.Options) _list.Items.Add(o.Title);
                Add(_list, S.VoteLabel);
            }
            var ok = Button(S.VoteButton, (s, e) => Done());
            var cancel = Button(S.CancelButton, null, DialogResult.Cancel);
            Buttons(ok, cancel);
            AcceptButton = ok; CancelButton = cancel;
            Shown += (s, e) => { if (poll.Multiple) _boxes[0].Focus(); else _list.Focus(); };
        }

        void Done()
        {
            Choices = _boxes.Count > 0
                ? Enumerable.Range(0, _boxes.Count).Where(i => _boxes[i].Checked).ToList()
                : _list.SelectedIndex < 0 ? new List<int>() : new List<int> { _list.SelectedIndex };
            if (Choices.Count == 0) { Speech.Say(S.PickFirst); return; }
            DialogResult = DialogResult.OK;
        }
    }
}
