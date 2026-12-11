// Bark Park - the connection to Telegram, third part: reporting, looking after a group (bans, limits,
// who may do what) and the topics of groups that have them.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TL;

namespace BarkPark
{
    /// <summary>One topic of a group that is divided into topics.</summary>
    public class TgTopic
    {
        public int Id;
        public string Title = "";
        public bool Closed, Pinned;
        public int Unread;
        public override string ToString()
        {
            return Title + (Pinned ? ", pinned" : "") + (Closed ? ", closed" : "") + (Unread > 0 ? ", " + Unread + " unread" : "");
        }
    }

    /// <summary>What Telegram asks next while a message is being reported.</summary>
    public class TgReportStep
    {
        public bool Done, AddComment, CommentOptional;
        public string Title, Option;
        public List<KeyValuePair<string, string>> Options = new List<KeyValuePair<string, string>>();
    }

    /// <summary>What a person may do in a group, as plain words, in the order they are listed.</summary>
    public static class TgRights
    {
        public static readonly ChatBannedRights.Flags[] Permissions =
        {
            ChatBannedRights.Flags.send_messages, ChatBannedRights.Flags.send_media, ChatBannedRights.Flags.send_stickers,
            ChatBannedRights.Flags.send_gifs, ChatBannedRights.Flags.embed_links, ChatBannedRights.Flags.send_polls,
            ChatBannedRights.Flags.invite_users, ChatBannedRights.Flags.pin_messages, ChatBannedRights.Flags.change_info,
            ChatBannedRights.Flags.manage_topics,
        };
        public static readonly string[] PermissionNames =
        {
            "Send messages", "Send photos, videos and files", "Send stickers", "Send GIFs", "Add links with previews",
            "Send polls", "Add people", "Pin messages", "Change the group's name and picture", "Create and manage topics",
        };

        public static readonly ChatAdminRights.Flags[] Powers =
        {
            ChatAdminRights.Flags.change_info, ChatAdminRights.Flags.delete_messages, ChatAdminRights.Flags.ban_users,
            ChatAdminRights.Flags.invite_users, ChatAdminRights.Flags.pin_messages, ChatAdminRights.Flags.manage_topics,
            ChatAdminRights.Flags.manage_call, ChatAdminRights.Flags.add_admins, ChatAdminRights.Flags.anonymous,
        };
        public static readonly string[] PowerNames =
        {
            "Change the group's info", "Delete messages", "Ban and restrict people", "Add people", "Pin messages",
            "Manage topics", "Manage voice chats", "Add new admins", "Stay anonymous",
        };
    }

    partial class TelegramService
    {
        Channel ChannelOf(string key) { return Peer(key) as Channel; }

        public bool IsSupergroup(string key) { var c = ChannelOf(key); return c != null && c.flags.HasFlag(Channel.Flags.megagroup); }
        public bool IsForum(string key) { var c = ChannelOf(key); return c != null && c.flags.HasFlag(Channel.Flags.forum); }

        // ---- reporting ----

        /// <summary>Reports messages. Telegram asks a few questions; start with no option, then answer each step.</summary>
        public async Task<TgReportStep> ReportMessages(string key, int[] ids, string option, string comment)
        {
            var input = Input(key);
            var result = await Task.Run(() => _client.Messages_Report(input, ids, option ?? "", comment ?? ""));
            var step = new TgReportStep();
            var choose = result as ReportResultChooseOption;
            if (choose != null)
            {
                step.Title = choose.title;
                foreach (var o in choose.options) step.Options.Add(new KeyValuePair<string, string>(o.text, o.option));
                return step;
            }
            var add = result as ReportResultAddComment;
            if (add != null)
            {
                step.AddComment = true;
                step.Option = add.option;
                step.CommentOptional = add.flags.HasFlag(ReportResultAddComment.Flags.optional);
                return step;
            }
            step.Done = true;
            return step;
        }

        /// <summary>Reports a person, group or channel.</summary>
        public async Task ReportChat(string key, ReportReason reason, string comment)
        {
            var input = Input(key);
            await Task.Run(() => _client.Account_ReportPeer(input, reason, comment ?? ""));
        }

        /// <summary>Tells Telegram a message in a large group is spam from that person.</summary>
        public async Task ReportSpammer(string key, string person, int[] ids)
        {
            var channel = ChannelOf(key);
            var who = Peer(person);
            if (channel == null || who == null) throw new InvalidOperationException(S.TgNotGroup);
            var input = who.ToInputPeer();
            await Task.Run(() => _client.Channels_ReportSpam(channel, input, ids));
        }

        // ---- looking after a large group ----

        /// <summary>Bans (they cannot come back), or with "ban" false lifts every limit on them. Small groups can only remove.</summary>
        public async Task Ban(string key, string person, bool ban)
        {
            var channel = ChannelOf(key);
            if (channel == null)
            {
                if (ban) { await RemoveMember(key, person); return; }
                throw new InvalidOperationException("A small group cannot ban anyone. Someone removed from it can be added again.");
            }
            var who = Peer(person);
            if (who == null) throw new InvalidOperationException(S.TgUnknownPerson);
            var input = who.ToInputPeer();
            var rights = new ChatBannedRights { flags = ban ? ChatBannedRights.Flags.view_messages : 0 };
            await Task.Run(() => _client.Channels_EditBanned(channel, input, rights));
        }

        /// <summary>Limits what one person may send, for a while (null: for good). No flags lifts the limits.</summary>
        public async Task Restrict(string key, string person, IEnumerable<ChatBannedRights.Flags> limits, TimeSpan? howLong)
        {
            var channel = ChannelOf(key);
            if (channel == null) throw new InvalidOperationException("Limits for one person only work in a large group. In a small group you can remove the person, or change what everyone may do.");
            var who = Peer(person);
            if (who == null) throw new InvalidOperationException(S.TgUnknownPerson);
            var input = who.ToInputPeer();
            ChatBannedRights.Flags all = 0;
            foreach (var f in limits) all |= f;
            var rights = new ChatBannedRights { flags = all };
            if (all != 0 && howLong.HasValue) rights.until_date = DateTime.UtcNow.Add(howLong.Value);
            await Task.Run(() => _client.Channels_EditBanned(channel, input, rights));
        }

        /// <summary>Makes someone an admin with these powers; with none, takes admin away.</summary>
        public async Task Promote(string key, string person, IEnumerable<ChatAdminRights.Flags> powers, string title)
        {
            var channel = ChannelOf(key);
            if (channel == null) { await SetAdmin(key, person, powers.Any()); return; }
            var user = UserInput(person);
            ChatAdminRights.Flags all = 0;
            foreach (var f in powers) all |= f;
            var rights = new ChatAdminRights { flags = all };
            await Task.Run(() => _client.Channels_EditAdmin(channel, user, rights, title ?? ""));
        }

        /// <summary>Removes everything the person has written in the group.</summary>
        public async Task DeleteAllFrom(string key, string person)
        {
            var channel = ChannelOf(key);
            var who = Peer(person);
            if (channel == null || who == null) throw new InvalidOperationException(S.TgNotGroup);
            var input = who.ToInputPeer();
            await Task.Run(() => _client.Channels_DeleteParticipantHistory(channel, input));
        }

        /// <summary>The group's rules for everyone: the permissions that are allowed.</summary>
        public List<ChatBannedRights.Flags> Allowed(string key)
        {
            ChatBannedRights rights = null;
            var channel = ChannelOf(key);
            if (channel != null) rights = channel.default_banned_rights;
            else { var chat = Peer(key) as Chat; if (chat != null) rights = chat.default_banned_rights; }
            var banned = rights == null ? (ChatBannedRights.Flags)0 : rights.flags;
            return TgRights.Permissions.Where(p => !banned.HasFlag(p)).ToList();
        }

        public async Task SetAllowed(string key, IEnumerable<ChatBannedRights.Flags> allowed)
        {
            ChatBannedRights.Flags banned = 0;
            foreach (var p in TgRights.Permissions) if (!allowed.Contains(p)) banned |= p;
            // Sending photos and files is one switch in the app; the finer ones come with it.
            if (banned.HasFlag(ChatBannedRights.Flags.send_media))
                banned |= ChatBannedRights.Flags.send_photos | ChatBannedRights.Flags.send_videos | ChatBannedRights.Flags.send_audios
                       | ChatBannedRights.Flags.send_docs | ChatBannedRights.Flags.send_voices | ChatBannedRights.Flags.send_roundvideos;
            var input = Input(key);
            var rights = new ChatBannedRights { flags = banned };
            await Task.Run(() => _client.Messages_EditChatDefaultBannedRights(input, rights));
        }

        /// <summary>Seconds people must wait between messages; 0 is off. Large groups only.</summary>
        public async Task SlowMode(string key, int seconds)
        {
            var channel = ChannelOf(key);
            if (channel == null) throw new InvalidOperationException("Slow mode only works in a large group.");
            await Task.Run(() => _client.Channels_ToggleSlowMode(channel, seconds));
        }

        public async Task SetForum(string key, bool on)
        {
            var channel = ChannelOf(key);
            if (channel == null || !channel.flags.HasFlag(Channel.Flags.megagroup)) throw new InvalidOperationException("Topics only work in a large group.");
            await Task.Run(() => _client.Channels_ToggleForum(channel, on, false, false));
        }

        // ---- topics ----

        public async Task<List<TgTopic>> Topics(string key)
        {
            var input = Input(key);
            var page = await Task.Run(() => _client.Messages_GetForumTopics(input, default(DateTime), 0, 0, 100, null));
            return page.topics.OfType<ForumTopic>().Select(t => new TgTopic
            {
                Id = t.id, Title = t.title ?? "", Unread = t.unread_count,
                Closed = t.flags.HasFlag(ForumTopic.Flags.closed), Pinned = t.flags.HasFlag(ForumTopic.Flags.pinned),
            }).OrderByDescending(t => t.Pinned).ThenBy(t => t.Closed).ToList();
        }

        /// <summary>Newest first, like a chat's history.</summary>
        public async Task<List<TgMessage>> TopicHistory(string key, int topic, int before)
        {
            var input = Input(key);
            var page = await Task.Run(() => _client.Messages_GetReplies(input, topic, before, default(DateTime), 0, MessagesAtOnce, 0, 0, 0));
            foreach (var m in page.Messages) RememberWho(m, page.UserOrChat);
            return await WithReplies(page.Messages.Select(Map).Where(m => m != null).ToList());
        }

        public async Task NewTopic(string key, string title)
        {
            var input = Input(key);
            await Task.Run(() => _client.Messages_CreateForumTopic(input, title, WTelegram.Helpers.RandomLong()));
        }

        public async Task EditTopic(string key, int topic, string title, bool? closed)
        {
            var input = Input(key);
            await Task.Run(() => _client.Messages_EditForumTopic(input, topic, title, null, closed, null));
        }

        public async Task PinTopic(string key, int topic, bool pin)
        {
            var input = Input(key);
            await Task.Run(() => _client.Messages_UpdatePinnedForumTopic(input, topic, pin));
        }
    }
}
