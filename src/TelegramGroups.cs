// Bark Park - the connection to Telegram, second part: files, pins, groups and blocking.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TL;

namespace BarkPark
{
    partial class TelegramService
    {
        const int MostMembers = 200;

        // ---- files ----

        /// <summary>Fetches the file of a message into a new file at the path given.</summary>
        public async Task Download(TgMessage m, string path)
        {
            try { await Get(m.File, path); }
            catch (RpcException ex)
            {
                if (!ex.Message.StartsWith("FILE_REFERENCE")) throw;
                // Telegram's pointer to a file runs out after a while: ask for the message again.
                var fresh = await Again(m);
                if (fresh == null || fresh.File == null) throw;
                m.File = fresh.File;
                await Get(m.File, path);
            }
        }

        Task Get(object file, string path)
        {
            return Task.Run(async () =>
            {
                using (var to = System.IO.File.Create(path))
                {
                    var document = file as Document;
                    var photo = file as Photo;
                    if (document != null) await _client.DownloadFileAsync(document, to);
                    else if (photo != null) await _client.DownloadFileAsync(photo, to);
                    else throw new InvalidOperationException(S.TgNothingToPlay);
                }
            });
        }

        async Task<TgMessage> Again(TgMessage m)
        {
            var channel = Peer(m.ChatKey) as Channel;
            var id = new InputMessageID { id = m.Id };
            var page = await Task.Run(() => channel != null ? _client.Channels_GetMessages(channel, id) : _client.Messages_GetMessages(id));
            return page.Messages.Select(Map).FirstOrDefault(x => x != null && x.Id == m.Id);
        }

        /// <summary>Tells the sender you've listened, as Telegram's own apps do.</summary>
        public async Task MarkListened(TgMessage m)
        {
            var channel = Peer(m.ChatKey) as Channel;
            if (channel != null) await Task.Run(() => _client.Channels_ReadMessageContents(channel, new[] { m.Id }));
            else await Task.Run(() => _client.Messages_ReadMessageContents(new[] { m.Id }));
        }

        // ---- pins ----

        public async Task Pin(string key, int id, bool unpin, bool quiet, bool onlyMe)
        {
            var input = Input(key);
            await Task.Run(() => _client.Messages_UpdatePinnedMessage(input, id, quiet, unpin, onlyMe));
        }

        public async Task<List<TgMessage>> Pinned(string key)
        {
            var input = Input(key);
            var page = await Task.Run(() => _client.Messages_Search<InputMessagesFilterPinned>(input, "", 0, 100));
            foreach (var m in page.Messages)
                RememberWho(m, page.UserOrChat);
            var found = page.Messages.Select(Map).Where(m => m != null).ToList();
            foreach (var m in found) m.Pinned = true;
            return found;
        }

        // ---- people ----

        public bool IsMe(string key) { return key == "u" + _myId; }

        TgPerson Person(User u)
        {
            Remember(u, "u" + u.ID);
            return new TgPerson { Key = "u" + u.ID, Name = TelegramMap.NameOf(u), Username = u.username, Me = u.ID == _myId };
        }

        InputUser UserInput(string key)
        {
            var u = Peer(key) as User;
            if (u == null) throw new InvalidOperationException(S.TgUnknownPerson);
            return new InputUser(u.id, u.access_hash);
        }

        /// <summary>Your contacts and the people you have chats with, by name.</summary>
        public async Task<List<TgPerson>> People()
        {
            var contacts = await Task.Run(() => _client.Contacts_GetContacts(0));
            var found = new Dictionary<string, TgPerson>();
            foreach (var u in contacts.users.Values) found["u" + u.ID] = Person(u);
            List<User> chatting;
            lock (_peers) chatting = _peers.Values.OfType<User>().ToList();
            foreach (var u in chatting)
                if (!u.IsBot && u.IsActive && !u.flags.HasFlag(User.Flags.min)) found["u" + u.ID] = Person(u);
            return found.Values.Where(p => !p.Me).OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        // ---- groups ----

        /// <summary>Makes a group. Returns its key, and the names of anyone whose settings kept them out.</summary>
        public async Task<Tuple<string, List<string>>> CreateGroup(string title, IList<string> people)
        {
            var users = people.Select(k => (InputUserBase)UserInput(k)).ToArray();
            var made = await Task.Run(() => _client.Messages_CreateChat(users, title, null));
            var group = made.updates.Chats.Values.FirstOrDefault();
            if (group == null) throw new InvalidOperationException(S.TgNoGroupMade);
            Remember(group, "c" + group.ID, true);
            return Tuple.Create("c" + group.ID, Missing(made));
        }

        List<string> Missing(Messages_InvitedUsers result)
        {
            if (result == null || result.missing_invitees == null) return new List<string>();
            return result.missing_invitees.Select(x => Peer("u" + x.user_id)).Where(x => x != null).Select(TelegramMap.NameOf).ToList();
        }

        public async Task<TgGroupInfo> Members(string key)
        {
            var info = new TgGroupInfo();
            var channel = Peer(key) as Channel;
            if (channel != null)
            {
                var page = await Task.Run(() => _client.Channels_GetParticipants(channel, new ChannelParticipantsRecent(), 0, MostMembers, 0));
                foreach (var p in page.participants)
                {
                    User u;
                    if (!page.users.TryGetValue(p.UserId, out u)) continue;
                    var person = Person(u);
                    person.Owner = p is ChannelParticipantCreator;
                    person.Admin = p.IsAdmin;
                    info.Members.Add(person);
                }
                info.Total = Math.Max(page.count, info.Members.Count);
                return info;
            }
            var group = Peer(key) as Chat;
            if (group == null) throw new InvalidOperationException(S.TgNotGroup);
            var full = await Task.Run(() => _client.Messages_GetFullChat(group.ID));
            var chat = full.full_chat as ChatFull;
            var list = chat == null ? null : chat.participants as ChatParticipants;
            if (list == null) throw new InvalidOperationException(S.TgNoMembers);
            foreach (var p in list.participants)
            {
                User u;
                if (!full.users.TryGetValue(p.UserId, out u)) continue;
                var person = Person(u);
                person.Owner = p is ChatParticipantCreator;
                person.Admin = p.IsAdmin;
                info.Members.Add(person);
            }
            info.Total = info.Members.Count;
            return info;
        }

        /// <summary>False if their privacy settings don't let you add them.</summary>
        public async Task<bool> AddMember(string key, string person)
        {
            var input = Input(key);
            var user = UserInput(person);
            var result = await Task.Run(() => _client.AddChatUser(input, user));
            return Missing(result).Count == 0;
        }

        public async Task RemoveMember(string key, string person)
        {
            var input = Input(key);
            var user = UserInput(person);
            await Task.Run(() => _client.DeleteChatUser(input, user));
        }

        public async Task SetAdmin(string key, string person, bool admin)
        {
            var input = Input(key);
            var user = UserInput(person);
            await Task.Run(() => _client.EditChatAdmin(input, user, admin));
        }

        public async Task Rename(string key, string title)
        {
            var input = Input(key);
            await Task.Run(() => _client.EditChatTitle(input, title));
        }

        public async Task Leave(string key)
        {
            var input = Input(key);
            await Task.Run(() => _client.LeaveChat(input));
        }

        // ---- blocking ----

        public async Task<bool> IsBlocked(string person)
        {
            var user = UserInput(person);
            var full = await Task.Run(() => _client.Users_GetFullUser(user));
            return full.full_user.flags.HasFlag(UserFull.Flags.blocked);
        }

        public async Task Block(string person)
        {
            var input = Input(person);
            await Task.Run(() => _client.Contacts_Block(input));
        }

        public async Task Unblock(string person)
        {
            var input = Input(person);
            await Task.Run(() => _client.Contacts_Unblock(input));
        }

        /// <summary>Deletes your copy of the chat with a person. Theirs stays.</summary>
        public async Task DeleteChat(string person)
        {
            if (IsMe(person)) return;
            var input = Input(person);
            await Task.Run(async () =>
            {
                // Telegram deletes long chats a part at a time.
                for (int i = 0; i < 100; i++)
                {
                    var done = await _client.Messages_DeleteHistory(input, 0, just_clear: false, revoke: false);
                    if (done.offset <= 0) break;
                }
            });
        }

        /// <summary>
        /// Deletes one message. In a large group it always goes for everyone (Telegram has no "just for me" there).
        /// Elsewhere, forEveryone also takes it away from the other person or the group.
        /// </summary>
        public async Task DeleteMessage(string key, int id, bool forEveryone)
        {
            var channel = Peer(key) as Channel;
            if (channel != null) await Task.Run(() => _client.Channels_DeleteMessages(channel, new[] { id }));
            else await Task.Run(() => _client.Messages_DeleteMessages(new[] { id }, forEveryone));
        }

        public async Task<List<TgPerson>> Blocked()
        {
            var page = await Task.Run(() => _client.Contacts_GetBlocked(0, 100));
            var found = new List<TgPerson>();
            foreach (var b in page.blocked)
            {
                var user = b.peer_id as PeerUser;
                User u;
                if (user != null && page.users.TryGetValue(user.user_id, out u)) found.Add(Person(u));
            }
            return found;
        }
    }
}
