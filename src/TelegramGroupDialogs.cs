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
            Buttons(Button("&Manage this person...", (s, e) => Manage()), Button("Group &permissions...", (s, e) => Permissions()),
                    Button("S&low mode...", (s, e) => Slow()), Button("&Topics on or off...", (s, e) => TopicsSwitch()));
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

        // ---- looking after the group ----

        static readonly string[] ManageActions =
        {
            "Ban from the group",
            "Let back in, and lift every limit",
            "Stop them sending messages, for a while",
            "Let them send text only: no pictures, files, stickers, GIFs, polls or links",
            "Choose exactly what they may do",
            "Make an admin, choosing their powers",
            "Take admin powers away",
            "Delete everything they wrote in the group",
            "Report them as spam, with the choice to ban them and delete all they wrote",
        };

        async void Manage()
        {
            var who = Other();
            if (who == null) return;
            var name = TgText.Name(who.Name);
            int pick = TgPickDialog.Choose(this, "Manage " + name, "What do you want to do with " + name + "?", ManageActions);
            if (pick < 0) return;
            switch (pick)
            {
                case 0:
                    if (!Sure("Ban " + name + (_tg.IsSupergroup(_key) ? "? They can't come back until you let them in." : "? In a small group this removes them; they can be added again."))) return;
                    await Do(async () => { await _tg.Ban(_key, who.Key, true); return name + " is banned."; });
                    break;
                case 1:
                    await Do(async () => { await _tg.Ban(_key, who.Key, false); await _tg.Restrict(_key, who.Key, new ChatBannedRightsNone(), null); return name + " can take part again."; });
                    break;
                case 2:
                {
                    int how = TgPickDialog.Choose(this, "For how long", "Stop " + name + " sending messages for:", new[] { "One hour", "One day", "One week", "For good" });
                    if (how < 0) return;
                    var span = how == 0 ? TimeSpan.FromHours(1) : how == 1 ? TimeSpan.FromDays(1) : how == 2 ? TimeSpan.FromDays(7) : (TimeSpan?)null;
                    await Do(async () => { await _tg.Restrict(_key, who.Key, new[] { TL.ChatBannedRights.Flags.send_messages }, span); return name + " can't send messages" + (how == 3 ? "." : " for " + new[] { "an hour", "a day", "a week" }[how] + "."); });
                    break;
                }
                case 3:
                    await Do(async () =>
                    {
                        await _tg.Restrict(_key, who.Key, new[] { TL.ChatBannedRights.Flags.send_media, TL.ChatBannedRights.Flags.send_stickers, TL.ChatBannedRights.Flags.send_gifs,
                            TL.ChatBannedRights.Flags.embed_links, TL.ChatBannedRights.Flags.send_polls }, null);
                        return name + " can send text only.";
                    });
                    break;
                case 4:
                {
                    var ticked = TgChecksDialog.Choose(this, "What " + name + " may do", "Tick what " + name + " is allowed to do:", TgRights.PermissionNames, TgRights.PermissionNames.Select(x => true).ToList());
                    if (ticked == null) return;
                    var limits = TgRights.Permissions.Where((p, i) => !ticked[i]).ToList();
                    await Do(async () => { await _tg.Restrict(_key, who.Key, limits, null); return "Saved for " + name + "."; });
                    break;
                }
                case 5:
                {
                    var ticked = TgChecksDialog.Choose(this, "Powers for " + name, "Tick what " + name + " may do as an admin:", TgRights.PowerNames, TgRights.PowerNames.Select((x, i) => i != 7 && i != 8).ToList());
                    if (ticked == null) return;
                    var powers = TgRights.Powers.Where((p, i) => ticked[i]).ToList();
                    if (powers.Count == 0) { Speech.Say("Nothing was ticked, so nobody was made an admin."); return; }
                    await Do(async () => { await _tg.Promote(_key, who.Key, powers, null); return name + " is an admin."; });
                    break;
                }
                case 6:
                    await Do(async () => { await _tg.Promote(_key, who.Key, new TL.ChatAdminRights.Flags[0], null); return name + " is no longer an admin."; });
                    break;
                case 7:
                    if (!Sure("Delete everything " + name + " wrote in this group? This can't be undone.")) return;
                    await Do(async () => { await _tg.DeleteAllFrom(_key, who.Key); return "Everything " + name + " wrote is deleted."; }, false);
                    break;
                case 8:
                    await Do(async () =>
                    {
                        await _tg.ReportChat(who.Key, TL.ReportReason.Spam, "");
                        string said = name + " is reported as spam.";
                        if (Sure("Also ban " + name + " and delete everything they wrote here?"))
                        {
                            await _tg.Ban(_key, who.Key, true);
                            try { await _tg.DeleteAllFrom(_key, who.Key); } catch (Exception) { }
                            said += " Banned, and what they wrote is deleted.";
                        }
                        return said;
                    });
                    break;
            }
        }

        /// <summary>No limits at all.</summary>
        class ChatBannedRightsNone : List<TL.ChatBannedRights.Flags> { }

        async void Permissions()
        {
            var allowed = _tg.Allowed(_key);
            var ticked = TgChecksDialog.Choose(this, "What everyone may do", "Tick what every member of the group may do:", TgRights.PermissionNames,
                TgRights.Permissions.Select(p => allowed.Contains(p)).ToList());
            if (ticked == null) return;
            var now = TgRights.Permissions.Where((p, i) => ticked[i]).ToList();
            await Do(async () => { await _tg.SetAllowed(_key, now); return "Saved. These are the group's rules for everyone."; }, false);
        }

        async void Slow()
        {
            var words = new[] { "Off", "10 seconds", "30 seconds", "1 minute", "5 minutes", "15 minutes", "1 hour" };
            var seconds = new[] { 0, 10, 30, 60, 300, 900, 3600 };
            int pick = TgPickDialog.Choose(this, "Slow mode", "How long must people wait between messages?", words);
            if (pick < 0) return;
            await Do(async () => { await _tg.SlowMode(_key, seconds[pick]); return pick == 0 ? "Slow mode is off." : "Slow mode: one message every " + words[pick] + "."; }, false);
        }

        async void TopicsSwitch()
        {
            int pick = TgPickDialog.Choose(this, "Topics", "Divide this group into topics?", new[] { "Turn topics on", "Turn topics off" });
            if (pick < 0) return;
            await Do(async () => { await _tg.SetForum(_key, pick == 0); return pick == 0 ? "Topics are on." : "Topics are off."; }, false);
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
