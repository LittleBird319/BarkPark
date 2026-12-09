// Bark Park - changing your own name, bio, details and pictures.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BarkPark
{
    class ProfileDialog : Dialog
    {
        readonly TextBox _name = new TextBox();
        readonly TextBox _bio = new TextBox { Multiline = true, Height = 110, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true };
        readonly CheckBox _locked = new CheckBox { Text = S.ProfileLocked, AutoSize = true };
        readonly TextBox[] _labels = new TextBox[4], _values = new TextBox[4];
        readonly Button _avatarButton, _headerButton;
        readonly string _original;

        public string DisplayName { get { return _name.Text.Trim(); } }
        public string Bio { get { return _bio.Text.Replace("\r\n", "\n").Trim(); } }
        public bool Locked { get { return _locked.Checked; } }
        public string Avatar { get; private set; }
        public string Header { get; private set; }
        public List<ProfileField> Fields
        {
            get
            {
                return Enumerable.Range(0, 4).Select(i => new ProfileField { Name = _labels[i].Text.Trim(), Value = _values[i].Text.Trim() })
                    .Where(f => f.Name.Length > 0 || f.Value.Length > 0).ToList();
            }
        }

        public ProfileDialog(Account me) : base(S.ProfileTitle, 520, 560)
        {
            _name.Text = me.DisplayName ?? "";
            Add(_name, S.ProfileName);
            _bio.Text = ((me.Source == null ? null : me.Source.Note) ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n");
            Add(_bio, S.ProfileBio);
            _locked.Checked = me.Locked;
            Add(_locked);
            var fields = me.Source == null || me.Source.Fields == null ? new List<ProfileField>() : me.Source.Fields;
            for (int i = 0; i < 4; i++)
            {
                _labels[i] = new TextBox { Text = i < fields.Count ? fields[i].Name : "" };
                _values[i] = new TextBox { Text = i < fields.Count ? fields[i].Value : "" };
                Add(_labels[i], S.ProfileFieldLabel(i + 1));
                Add(_values[i], S.ProfileFieldValue(i + 1));
            }
            _avatarButton = Button(S.ProfileAvatar, (s, e) => Pick(true));
            _headerButton = Button(S.ProfileHeader, (s, e) => Pick(false));
            Buttons(_avatarButton, _headerButton);
            var ok = Button(S.SaveButton, null, DialogResult.OK);
            var cancel = Button(S.CancelButton, null, DialogResult.Cancel);
            Buttons(ok, cancel);
            AcceptButton = null; CancelButton = cancel;
            _original = Snapshot();
            FormClosing += (s, e) =>
            {
                if (DialogResult == DialogResult.OK || Snapshot() == _original) return;
                if (MessageBox.Show(this, S.DiscardQuestion, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                    e.Cancel = true;
            };
        }

        string Snapshot()
        {
            return string.Join("\u0001", new[] { DisplayName, Bio, Locked.ToString(), Avatar, Header }
                .Concat(Enumerable.Range(0, 4).SelectMany(i => new[] { _labels[i].Text, _values[i].Text })));
        }

        void Pick(bool avatar)
        {
            using (var open = new OpenFileDialog { Filter = "Pictures|*.jpg;*.jpeg;*.png;*.gif;*.webp|All files|*.*" })
            {
                if (open.ShowDialog(this) != DialogResult.OK) return;
                if (avatar) { Avatar = open.FileName; _avatarButton.Text = S.ProfileAvatarChosen(Path.GetFileName(open.FileName)); }
                else { Header = open.FileName; _headerButton.Text = S.ProfileHeaderChosen(Path.GetFileName(open.FileName)); }
                Speech.Say(S.PictureChosen(Path.GetFileName(open.FileName)));
            }
        }
    }
}
