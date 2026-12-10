// Bark Park - Telegram: who someone is, drafts, and the sponsored messages channels come with.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TL;

namespace BarkPark
{
    public partial class TelegramService
    {
        /// <summary>What Telegram lets you see about a person, in words, one thing a line.</summary>
        public async Task<string> About(string person)
        {
            var user = UserInput(person);
            var full = await Task.Run(() => _client.Users_GetFullUser(user));
            User u;
            full.users.TryGetValue(full.full_user.id, out u);
            if (u != null) Remember(u, "u" + u.ID);
            return TelegramMap.AboutPerson(u, full.full_user, DateTime.UtcNow);
        }

        /// <summary>Keeps unsent words as the chat's draft, on all your devices. Empty words remove it.</summary>
        public async Task SaveDraft(string key, string text)
        {
            var input = Input(key);
            await Task.Run(() => _client.Messages_SaveDraft(input, text ?? "", null, null, null, null, null, null, false, false));
        }

        // ---- sponsored messages ----

        /// <summary>
        /// The sponsored messages (ads) for a channel. Telegram requires apps that show channels to show these,
        /// after the newest post, marked as sponsored. Empty for groups and for channels without any.
        /// </summary>
        public async Task<List<TgMessage>> Sponsored(string key)
        {
            var found = new List<TgMessage>();
            var channel = Peer(key) as Channel;
            if (channel == null || !channel.IsChannel) return found;
            var page = await Task.Run(() => _client.Messages_GetSponsoredMessages(channel.ToInputPeer(), null));
            if (page == null || page.messages == null) return found;
            int n = 0;
            foreach (var s in page.messages)
            {
                if (s == null || s.random_id == null) continue;
                found.Add(TelegramMap.SponsoredMessage(s, key, TelegramMap.NameOf(channel), n++));
            }
            return found;
        }

        /// <summary>Tells Telegram a sponsored message was shown (once each time it's shown).</summary>
        public Task SponsoredSeen(byte[] id) { return Task.Run(() => _client.Messages_ViewSponsoredMessage(id)); }

        /// <summary>Tells Telegram a sponsored message was opened.</summary>
        public Task SponsoredOpened(byte[] id) { return Task.Run(() => _client.Messages_ClickSponsoredMessage(id, false, false)); }
    }
}
