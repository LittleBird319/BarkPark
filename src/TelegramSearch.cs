// Bark Park - the connection to Telegram, third part: searching messages, and finding people and groups.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TL;

namespace BarkPark
{
    partial class TelegramService
    {
        const int FoundAtOnce = 50;

        /// <summary>Messages with these words, newest first: in one chat, or in all your chats when key is null.</summary>
        public async Task<List<TgMessage>> SearchMessages(string key, string words)
        {
            var input = key == null ? null : Input(key);
            var page = await Task.Run(() => input == null
                ? _client.Messages_SearchGlobal(words, null, default(DateTime), default(DateTime), 0, null, 0, FoundAtOnce)
                : _client.Messages_Search(input, words, null, default(DateTime), default(DateTime), 0, 0, FoundAtOnce));
            // Results can come from chats not loaded yet: remember who they're with, so they can be shown and opened.
            foreach (var m in page.Messages)
            {
                if (m.Peer != null) Remember(page.UserOrChat(m.Peer), TelegramMap.KeyOf(m.Peer));
                if (m.From != null) Remember(page.UserOrChat(m.From), TelegramMap.KeyOf(m.From));
            }
            return page.Messages.Select(Map).Where(m => m != null).ToList();
        }

        /// <summary>People and groups by name or @username: your own first, then public ones.</summary>
        public async Task<List<TgChat>> SearchPeople(string words)
        {
            var found = await Task.Run(() => _client.Contacts_Search(words.Trim().TrimStart('@'), FoundAtOnce));
            var list = new List<TgChat>();
            foreach (var p in (found.my_results ?? new Peer[0]).Concat(found.results ?? new Peer[0]))
            {
                var key = TelegramMap.KeyOf(p);
                var who = found.UserOrChat(p);
                var chat = TelegramMap.Found(who, key, _myId);
                if (chat == null || list.Any(c => c.Key == chat.Key)) continue;
                Remember(who, key);
                list.Add(chat);
            }
            return list;
        }

        /// <summary>Joins a public group found by searching.</summary>
        public async Task Join(string key)
        {
            var group = Peer(key) as Channel;
            if (group == null) throw new InvalidOperationException(S.TgUnknownChat);
            await Task.Run(() => _client.Channels_JoinChannel(group));
            // The chat list now has it as joined, which replaces the copy that said you'd left.
            await Chats();
        }
    }
}
