// Bark Park - turning what Telegram sends into Bark Park's plain chats and messages.

using System;
using System.Collections.Generic;
using System.Linq;
using TL;

namespace BarkPark
{
    public static class TelegramMap
    {
        public static string KeyOf(Peer p)
        {
            if (p is PeerUser) return "u" + ((PeerUser)p).user_id;
            if (p is PeerChat) return "c" + ((PeerChat)p).chat_id;
            if (p is PeerChannel) return "s" + ((PeerChannel)p).channel_id;
            return null;
        }

        public static string NameOf(IPeerInfo who)
        {
            var u = who as User;
            if (u != null)
            {
                var name = ((u.first_name ?? "") + " " + (u.last_name ?? "")).Trim();
                return name.Length > 0 ? PostText.OneLine(name) : u.username ?? S.TgNoName;
            }
            var c = who as ChatBase;
            return c != null && !string.IsNullOrEmpty(c.Title) ? PostText.OneLine(c.Title) : S.TgNoName;
        }

        /// <summary>
        /// Channels are left out: Telegram requires an app that shows them to show its sponsored messages too,
        /// which Bark Park doesn't do yet.
        /// </summary>
        public static bool Shown(IPeerInfo who)
        {
            if (who == null) return false;
            // A group you left, or one that moved to a new large group.
            var group = who as Chat;
            if (group != null && (group.flags.HasFlag(Chat.Flags.left) || group.flags.HasFlag(Chat.Flags.deactivated))) return false;
            var channel = who as Channel;
            return channel == null || (!channel.IsChannel && !channel.flags.HasFlag(Channel.Flags.left));
        }

        /// <summary>
        /// A person or group found by searching, as a chat you can open. Null for what Bark Park can't show:
        /// you, deleted accounts, channels, and groups that are closed or gone.
        /// </summary>
        public static TgChat Found(IPeerInfo who, string key, long myId)
        {
            if (who == null || key == null) return null;
            var u = who as User;
            if (u != null)
            {
                if (u.ID == myId || u.flags.HasFlag(User.Flags.deleted)) return null;
                return new TgChat { Key = key, Title = NameOf(u), Username = u.username };
            }
            var group = who as Chat;
            if (group != null)
                return group.flags.HasFlag(Chat.Flags.deactivated) || group.flags.HasFlag(Chat.Flags.left) ? null
                    : new TgChat { Key = key, Title = NameOf(group), IsGroup = true };
            var big = who as Channel;
            if (big == null || big.IsChannel) return null;
            return new TgChat { Key = key, Title = NameOf(big), IsGroup = true, Username = big.username, CanJoin = big.flags.HasFlag(Channel.Flags.left) };
        }

        /// <param name="chat">The person or group the message is in.</param>
        /// <param name="sender">Who wrote it, if Telegram said.</param>
        /// <param name="origin">For a forwarded message, who first wrote it, if Telegram said.</param>
        /// <returns>Null for things that aren't messages, such as "someone joined".</returns>
        public static TgMessage Message(MessageBase raw, IPeerInfo chat, IPeerInfo sender, long myId, IPeerInfo origin = null)
        {
            var m = raw as TL.Message;
            if (m == null) return null;
            var key = KeyOf(m.peer_id);
            bool mine = m.flags.HasFlag(TL.Message.Flags.out_) || (key == "u" + myId);
            var result = new TgMessage
            {
                ChatKey = key,
                ChatTitle = NameOf(chat),
                Id = m.id,
                Mine = mine,
                MentionsMe = m.flags.HasFlag(TL.Message.Flags.mentioned),
                Sender = NameOf(sender ?? chat),
                SenderKey = mine ? "u" + myId : m.from_id != null ? KeyOf(m.from_id) : key,
                Pinned = m.flags.HasFlag(TL.Message.Flags.pinned),
                Text = m.message ?? "",
                Date = m.date,
                Edited = m.edit_date != default(DateTime) && !m.flags.HasFlag(TL.Message.Flags.edit_hide),
                Reactions = Reactions(m.reactions),
            };
            if (m.fwd_from != null)
                // Someone who hides their account when forwarded has only a name.
                result.ForwardedFrom = !string.IsNullOrEmpty(m.fwd_from.from_name) ? PostText.OneLine(m.fwd_from.from_name)
                    : origin != null ? NameOf(origin) : S.TgSomeone;
            int seconds = m.ttl_period;
            bool secret = false;
            var photo = m.media as MessageMediaPhoto;
            var file = m.media as MessageMediaDocument;
            if (photo != null)
            {
                secret = photo.ttl_seconds != 0;
                result.Media = S.TgPhoto;
                if (photo.photo is Photo) { result.Kind = "picture"; result.File = photo.photo; }
            }
            else if (file != null)
            {
                secret = file.ttl_seconds != 0;
                var document = file.document as Document;
                result.Media = FileWords(document);
                if (document != null)
                {
                    result.Kind = KindOf(document);
                    result.File = document;
                    result.FileName = document.Filename;
                    result.Size = document.size;
                }
            }
            else if (m.media is MessageMediaContact) result.Media = S.TgContact;
            else if (m.media is MessageMediaGeo || m.media is MessageMediaGeoLive || m.media is MessageMediaVenue) result.Media = S.TgPlace;
            else if (m.media is MessageMediaPoll) result.Media = S.TgPoll;
            else if (m.media != null && !(m.media is MessageMediaWebPage)) result.Media = S.TgSomething;
            if (secret)
            {
                // View-once things are left for the official app, which can make them disappear properly.
                result.Media = S.TgViewOnce;
                result.Text = "";
                result.Kind = null;
                result.File = null;
            }
            if (seconds > 0) result.Expires = m.date.AddSeconds(seconds);
            return result;
        }

        /// <summary>The reactions on a message, most first.</summary>
        public static List<TgReaction> Reactions(MessageReactions r)
        {
            var list = new List<TgReaction>();
            if (r == null || r.results == null) return list;
            foreach (var c in r.results.Where(c => c != null && c.count > 0).OrderByDescending(c => c.count))
            {
                var emoji = c.reaction as ReactionEmoji;
                list.Add(new TgReaction
                {
                    Emoji = emoji == null ? null : emoji.emoticon,
                    Count = c.count,
                    Mine = c.flags.HasFlag(ReactionCount.Flags.has_chosen_order),
                });
            }
            return list;
        }

        static string KindOf(Document d)
        {
            var attributes = d.attributes ?? new DocumentAttribute[0];
            var audio = attributes.OfType<DocumentAttributeAudio>().FirstOrDefault();
            if (audio != null) return audio.flags.HasFlag(DocumentAttributeAudio.Flags.voice) ? "voice" : "audio";
            var mime = d.mime_type ?? "";
            // Moving stickers are a Telegram format with nothing in it to hear or show here.
            if (mime == "application/x-tgsticker") return null;
            if (attributes.OfType<DocumentAttributeSticker>().Any()) return mime.StartsWith("video/") ? "video" : "picture";
            if (attributes.OfType<DocumentAttributeVideo>().Any() || mime.StartsWith("video/")) return "video";
            if (mime.StartsWith("image/")) return "picture";
            return mime.StartsWith("audio/") ? "audio" : "file";
        }

        static string FileWords(Document d)
        {
            if (d == null) return S.TgFile;
            var attributes = d.attributes ?? new DocumentAttribute[0];
            var audio = attributes.OfType<DocumentAttributeAudio>().FirstOrDefault();
            if (audio != null)
            {
                if (audio.flags.HasFlag(DocumentAttributeAudio.Flags.voice)) return S.TgVoice + ", " + TgText.Duration(audio.duration);
                var title = string.Join(" - ", new[] { audio.performer, audio.title }.Where(x => !string.IsNullOrEmpty(x)));
                if (title.Length == 0) title = d.Filename ?? "";
                return S.TgAudio + (title.Length > 0 ? " " + PostText.OneLine(title) : "") + ", " + TgText.Duration(audio.duration);
            }
            var sticker = attributes.OfType<DocumentAttributeSticker>().FirstOrDefault();
            if (sticker != null) return (S.TgSticker + " " + (sticker.alt ?? "")).Trim();
            if (attributes.OfType<DocumentAttributeAnimated>().Any()) return S.TgGif;
            var video = attributes.OfType<DocumentAttributeVideo>().FirstOrDefault();
            if (video != null)
                return (video.flags.HasFlag(DocumentAttributeVideo.Flags.round_message) ? S.TgVideoMessage : S.TgVideo) + ", " + TgText.Duration(video.duration);
            return S.TgFile + (string.IsNullOrEmpty(d.Filename) ? "" : " " + PostText.OneLine(d.Filename));
        }
    }
}
