// Bark Park - Telegram windows for choosing people, making a group and looking after one.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BarkPark
{
    /// <summary>A list of people. With "many", Space chooses and unchooses, and each row says which it is.</summary>
    class PeopleList : ListBox
    {
        class Row
        {
            public TgPerson Person;
            public bool Chosen, Many;
            public override string ToString() { return Person + (Many ? (Chosen ? S.TgChosen : S.TgNotChosen) : ""); }
        }

        readonly bool _many;

        public PeopleList(IEnumerable<TgPerson> people, bool many)
        {
            _many = many;
            Height = 220;
            foreach (var p in people) Items.Add(new Row { Person = p, Many = many });
            if (Items.Count > 0) SelectedIndex = 0;
            KeyDown += (s, e) =>
            {
                if (!_many || e.KeyCode != Keys.Space || SelectedIndex < 0) return;
                e.SuppressKeyPress = true;
                int at = SelectedIndex;
                var row = (Row)Items[at];
                row.Chosen = !row.Chosen;
                Items[at] = row;
                SelectedIndex = at;
                Speech.Say(row.Person.Name + (row.Chosen ? S.TgChosen : S.TgNotChosen));
            };
            // Space has been used above; without this, typing it would also jump about the list.
            KeyPress += (s, e) => { if (_many && e.KeyChar == ' ') e.Handled = true; };
        }

        public List<TgPerson> Picked
        {
            get
            {
                if (!_many) return SelectedIndex < 0 ? new List<TgPerson>() : new List<TgPerson> { ((Row)SelectedItem).Person };
                return Items.Cast<Row>().Where(r => r.Chosen).Select(r => r.Person).ToList();
            }
        }
    }

    class TgNewGroupDialog : Dialog
    {
        readonly TextBox _name = new TextBox { MaxLength = 128 };
        readonly PeopleList _people;

        public string GroupName { get { return _name.Text.Trim(); } }
        public List<string> People { get { return _people.Picked.Select(p => p.Key).ToList(); } }

        public TgNewGroupDialog(List<TgPerson> people) : base(S.TgNewGroupTitle, 480, 400)
        {
            Add(_name, S.TgGroupNameLabel);
            _people = new PeopleList(people, true);
            Add(_people, S.TgPickPeople);
            var ok = Button("OK", (s, e) =>
            {
                var problem = GroupName.Length == 0 ? S.TgNeedName : People.Count == 0 ? S.TgNeedPeople : null;
                if (problem == null) DialogResult = DialogResult.OK;
                else MessageBox.Show(this, problem, Text);
            });
            var cancel = Button(S.CancelButton, null, DialogResult.Cancel);
            Buttons(ok, cancel);
            AcceptButton = ok; CancelButton = cancel;
        }
    }

    class TgPersonDialog : Dialog
    {
        readonly PeopleList _people;
        public TgPerson Person { get { return _people.Picked.FirstOrDefault(); } }

        public TgPersonDialog(string title, List<TgPerson> people) : base(title, 480, 330)
        {
            _people = new PeopleList(people, false);
            Add(_people, S.TgPickPerson + ":");
            var ok = Button("OK", null, DialogResult.OK);
            var cancel = Button(S.CancelButton, null, DialogResult.Cancel);
            Buttons(ok, cancel);
            AcceptButton = ok; CancelButton = cancel;
            _people.DoubleClick += (s, e) => DialogResult = DialogResult.OK;
        }
    }

    class TgGroupDialog : Dialog
    {
        readonly TelegramService _tg;
        readonly string _key;
        readonly ListBox _list = new ListBox { Height = 220 };
        readonly Label _count = new Label { AutoSize = true };
        readonly Func<TgPerson, Task> _block;
        bool _busy;

        public string GroupName;
        /// <summary>True if you left the group from here.</summary>
        public bool LeftGroup;

        public TgGroupDialog(TelegramService tg, string key, string name, TgGroupInfo info, Func<TgPerson, Task> block)
            : base(S.TgGroupTitle(TgText.Name(name)), 520, 460)
        {
            _tg = tg;
            _key = key;
            GroupName = name;
            _block = block;
            Add(_list, S.TgMembersLabel);
            Add(_count);
            Show_(info);
            Buttons(Button(S.TgAddButton, (s, e) => AddSomeone()), Button(S.TgRemoveButton, (s, e) => Remove()),
                    Button(S.TgAdminButton, (s, e) => Admin()));
            Buttons(Button(S.TgBlockButton, (s, e) => Block()), Button(S.TgRenameButton, (s, e) => Rename()),
                    Button(S.TgLeaveButton, (s, e) => LeaveGroup()));
            var close = Button(S.CloseButton, null, DialogResult.Cancel);
            Buttons(close);
            CancelButton = close;
            _list.KeyDown += (s, e) => { if (e.KeyCode == Keys.Delete) Remove(); };
        }

        void Show_(TgGroupInfo info)
        {
            int at = _list.SelectedIndex;
            _list.Items.Clear();
            foreach (var p in info.Members) _list.Items.Add(p);
            if (_list.Items.Count > 0) _list.SelectedIndex = Math.Max(0, Math.Min(at, _list.Items.Count - 1));
            _count.Text = S.TgMemberCount(info.Members.Count, info.Total);
        }

        /// <summary>The chosen member, if it is someone other than you.</summary>
        TgPerson Other()
        {
            var p = _list.SelectedItem as TgPerson;
            if (p == null) Speech.Say(S.TgChooseMember);
            else if (p.Me) { Speech.Say(S.TgNotYourself); return null; }
            return p;
        }

        async Task Do(Func<Task<string>> act, bool reload = true)
        {
            if (_busy) { Speech.Say(S.Busy); return; }
            _busy = true;
            try
            {
                var said = await act();
                if (reload && !IsDisposed) Show_(await _tg.Members(_key));
                if (said != null) Speech.Say(said);
            }
            catch (Exception ex)
            {
                Sounds.Play("error");
                if (!IsDisposed) MessageBox.Show(this, TelegramService.Explain(ex), Text);
            }
            finally { _busy = false; }
        }

        bool Sure(string question)
        {
            return MessageBox.Show(this, question, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        async void AddSomeone()
        {
            await Do(async () =>
            {
                var here = new HashSet<string>(_list.Items.Cast<TgPerson>().Select(p => p.Key));
                var people = (await _tg.People()).Where(p => !here.Contains(p.Key)).ToList();
                if (people.Count == 0) return S.TgNoContacts;
                TgPerson who;
                using (var d = new TgPersonDialog(S.TgAddButton.Replace("&", "").TrimEnd('.'), people))
                {
                    if (d.ShowDialog(this) != DialogResult.OK || d.Person == null) return null;
                    who = d.Person;
                }
                return await _tg.AddMember(_key, who.Key) ? S.TgAdded(TgText.Name(who.Name)) : S.TgNotAdded(TgText.Name(who.Name));
            });
        }

        async void Remove()
        {
            var who = Other();
            if (who == null || !Sure(S.TgRemoveQuestion(TgText.Name(who.Name)))) return;
            await Do(async () => { await _tg.RemoveMember(_key, who.Key); return S.TgRemoved(TgText.Name(who.Name)); });
        }

        async void Admin()
        {
            var who = Other();
            if (who == null) return;
            bool make = !who.Admin;
            await Do(async () =>
            {
                await _tg.SetAdmin(_key, who.Key, make);
                return make ? S.TgMadeAdmin(TgText.Name(who.Name)) : S.TgUnmadeAdmin(TgText.Name(who.Name));
            });
        }

        async void Block()
        {
            var who = Other();
            if (who != null) await _block(who);
        }

        async void Rename()
        {
            var name = Ask.Words(this, S.TgRenameButton.Replace("&", "").TrimEnd('.'), S.TgGroupNameLabel);
            if (string.IsNullOrEmpty(name)) return;
            await Do(async () =>
            {
                await _tg.Rename(_key, name);
                GroupName = name;
                Text = S.TgGroupTitle(TgText.Name(name));
                return S.TgRenamed(TgText.Name(name));
            }, false);
        }

        async void LeaveGroup()
        {
            if (!Sure(S.TgLeaveQuestion(TgText.Name(GroupName)))) return;
            await Do(async () =>
            {
                await _tg.Leave(_key);
                LeftGroup = true;
                DialogResult = DialogResult.Cancel;
                return null;
            }, false);
        }
    }
}
