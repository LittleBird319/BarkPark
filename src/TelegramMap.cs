// Bark Park - turning what Telegram sends into Bark Park's plain chats and messages.

using System;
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
            var channel = who as Channel;
            return channel == null || !channel.IsChannel;
        }

        /// <param name="chat">The person or group the message is in.</param>
        /// <param name="sender">Who wrote it, if Telegram said.</param>
        /// <returns>Null for things that aren't messages, such as "someone joined".</returns>
        public static TgMessage Message(MessageBase raw, IPeerInfo chat, IPeerInfo sender, long myId)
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
                Text = m.message ?? "",
                Date = m.date,
            };
            int seconds = m.ttl_period;
            bool secret = false;
            var photo = m.media as MessageMediaPhoto;
            var file = m.media as MessageMediaDocument;
            if (photo != null)
            {
                secret = photo.ttl_seconds != 0;
                result.Media = S.TgPhoto;
            }
            else if (file != null)
            {
                secret = file.ttl_seconds != 0;
                result.Media = FileWords(file.document as Document);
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
            }
            if (seconds > 0) result.Expires = m.date.AddSeconds(seconds);
            return result;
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
