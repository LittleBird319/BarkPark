// Bark Park - making lists and choosing who is on them.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BarkPark
{
    partial class MainForm
    {
        async void ManageLists()
        {
            if (!OnMastodon() || !Ready()) return;
            var api = _api;
            try
            {
                while (true)
                {
                    var lists = await api.Get<List<UserList>>("/api/v1/lists");
                    if (api != _api) return;
                    var choices = new List<string> { S.ListNew };
                    choices.AddRange(lists.Select(l => l.Title));
                    int i = Ask.Choose(this, S.ManageListsTitle, choices);
                    if (i < 0) return;
                    if (i == 0)
                    {
                        var title = Ask.Words(this, S.ListNew, S.ListNameLabel);
                        if (string.IsNullOrEmpty(title)) continue;
                        await api.Post("/api/v1/lists", new Dictionary<string, string> { { "title", title } });
                        Speech.Say(S.ListMade(title));
                        continue;
                    }
                    if (!await ManageList(api, lists[i - 1])) return;
                }
            }
            catch (Exception ex) { if (api == _api) Failed(ex); }
        }

        /// <summary>Returns false when the lists window should close (a list was opened).</summary>
        async Task<bool> ManageList(Mastodon api, UserList list)
        {
            var path = "/api/v1/lists/" + Uri.EscapeDataString(list.Id);
            int what = Ask.Choose(this, list.Title, new[] { S.ListOpen, S.ListMembers, S.ListAddPerson, S.ListRename, S.ListDelete });
            if (what < 0) return true;
            if (what == 0) { Open("list:" + list.Id, list.Title); return false; }
            if (what == 1)
            {
                while (true)
                {
                    var people = await api.Get<List<Account>>(path + "/accounts?limit=80");
                    if (api != _api) return false;
                    if (people.Count == 0) { Speech.Say(S.ListEmpty(list.Title)); return true; }
                    int i = Ask.Choose(this, S.ListMembersTitle(list.Title), people.Select(p => PostText.OneLine(p.Name) + " (@" + p.Acct + ")").ToList());
                    if (i < 0) return true;
                    var who = PostText.OneLine(people[i].Name);
                    if (MessageBox.Show(this, S.RemoveFromListQuestion(who, list.Title), S.AppName, MessageBoxButtons.YesNo,
                            MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) continue;
                    await api.Send(HttpMethod.Delete, path + "/accounts?account_ids[]=" + Uri.EscapeDataString(people[i].Id), null);
                    Speech.Say(S.RemovedFromList(who, list.Title));
                    await Task.Delay(1000);
                }
            }
            if (what == 2)
            {
                var found = await FindPerson(api);
                if (found != null) await AddToList(api, list, found);
                return true;
            }
            if (what == 3)
            {
                var title = Ask.Words(this, list.Title, S.ListNameLabel);
                if (string.IsNullOrEmpty(title)) return true;
                await api.Send(HttpMethod.Put, path, new Dictionary<string, string> { { "title", title } });
                var b = _buffers.FirstOrDefault(x => x.Key == "list:" + list.Id);
                if (b != null) { b.Title = title; FillBufferList(); RememberBuffers(); }
                Speech.Say(S.ListRenamed(title));
                return true;
            }
            if (MessageBox.Show(this, S.DeleteListQuestion(list.Title), S.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes) return true;
            await api.Send(HttpMethod.Delete, path, null);
            var open = _buffers.FirstOrDefault(x => x.Key == "list:" + list.Id);
            if (open != null)
            {
                bool showing = open == _current;
                _buffers.Remove(open);
                if (showing) Switch(_buffers[0], false); else FillBufferList();
                RememberBuffers();
            }
            Speech.Say(S.ListDeleted(list.Title));
            return true;
        }

        /// <summary>Asks for a name and lets you pick from the people you follow who match.</summary>
        async Task<Account> FindPerson(Mastodon api)
        {
            var words = Ask.Words(this, S.ListAddPersonTitle, S.ListFindLabel);
            if (string.IsNullOrEmpty(words)) return null;
            var people = await api.Get<List<Account>>("/api/v1/accounts/search?following=true&limit=10&q=" + Uri.EscapeDataString(words));
            if (api != _api) return null;
            if (people.Count == 0) { Speech.Say(S.NoOneFollowedMatches); return null; }
            int i = Ask.Choose(this, S.ListAddPersonTitle, people.Select(p => PostText.OneLine(p.Name) + " (@" + p.Acct + ")").ToList());
            return i < 0 ? null : people[i];
        }

        async Task AddToList(Mastodon api, UserList list, Account who)
        {
            await api.Post("/api/v1/lists/" + Uri.EscapeDataString(list.Id) + "/accounts", new Dictionary<string, string> { { "account_ids[]", who.Id } });
            Speech.Say(S.AddedToList(PostText.OneLine(who.Name), list.Title));
        }

        /// <summary>From someone's posts or profile: pick one of your lists to add them to.</summary>
        async Task PutOnList(Account who)
        {
            var api = _api;
            var lists = await api.Get<List<UserList>>("/api/v1/lists");
            if (api != _api) return;
            if (lists.Count == 0) { Speech.Say(S.NoListsYet); return; }
            int i = Ask.Choose(this, S.AddToWhichList(PostText.OneLine(who.Name)), lists.Select(l => l.Title).ToList());
            if (i >= 0) await AddToList(api, lists[i], who);
        }
    }
}
