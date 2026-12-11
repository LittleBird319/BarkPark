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
        /// Chats Bark Park shows. Channels are shown too, with the sponsored messages Telegram requires apps to show in them.
        /// </summary>
        public static bool Shown(IPeerInfo who)
        {
            if (who == null) return false;
            // A group you left, or one that moved to a new large group.
            var group = who as Chat;
            if (group != null && (group.flags.HasFlag(Chat.Flags.left) || group.flags.HasFlag(Chat.Flags.deactivated))) return false;
            var channel = who as Channel;
            return channel == null || !channel.flags.HasFlag(Channel.Flags.left);
        }

        /// <summary>For a channel: you can post in it. Always true for groups and people (null).</summary>
        public static bool CanPost(Channel channel)
        {
            if (channel == null || !channel.IsChannel) return true;
            if (channel.flags.HasFlag(Channel.Flags.creator)) return true;
            return channel.admin_rights != null && channel.admin_rights.flags.HasFlag(ChatAdminRights.Flags.post_messages);
        }

        /// <summary>What Telegram lets you see about a person, one thing a line.</summary>
        public static string AboutPerson(User u, UserFull full, DateTime nowUtc)
        {
            var lines = new List<string>();
            lines.Add(u == null ? S.TgNoName : NameOf(u));
            if (u != null)
            {
                if (u.flags.HasFlag(User.Flags.deleted)) lines.Add(S.TgDeletedAccount);
                if (u.flags.HasFlag(User.Flags.bot)) lines.Add(S.TgIsBot);
                if (u.flags.HasFlag(User.Flags.scam)) lines.Add(S.TgScam);
                if (u.flags.HasFlag(User.Flags.fake)) lines.Add(S.TgFake);
                if (u.flags.HasFlag(User.Flags.verified)) lines.Add(S.TgVerified);
                var names = new List<string>();
                if (!string.IsNullOrEmpty(u.username)) names.Add("@" + u.username);
                if (u.usernames != null) names.AddRange(u.usernames.Where(n => n != null && n.flags.HasFlag(Username.Flags.active) && !string.IsNullOrEmpty(n.username)).Select(n => "@" + n.username));
                names = names.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if (names.Count > 0) lines.Add(S.TgUsernameIs(string.Join(", ", names)));
                if (!string.IsNullOrEmpty(u.phone)) lines.Add(S.TgPhoneIs("+" + u.phone.TrimStart('+')));
                var seen = LastSeen(u.status, nowUtc);
                if (seen != null) lines.Add(seen);
                if (u.flags.HasFlag(User.Flags.mutual_contact)) lines.Add(S.TgMutualContact);
                else if (u.flags.HasFlag(User.Flags.contact)) lines.Add(S.TgContactOfYours);
            }
            if (full != null)
            {
                if (full.birthday != null && full.birthday.day > 0 && full.birthday.month >= 1 && full.birthday.month <= 12)
                {
                    var month = System.Globalization.CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(full.birthday.month);
                    lines.Add(S.TgBirthdayIs(month + " " + full.birthday.day + (full.birthday.flags.HasFlag(Birthday.Flags.has_year) ? ", " + full.birthday.year : "")));
                }
                if (full.common_chats_count > 0) lines.Add(S.TgGroupsInCommon(full.common_chats_count));
                if (!string.IsNullOrWhiteSpace(full.about)) { lines.Add(""); lines.Add(S.TgBio); lines.Add(full.about.Trim()); }
            }
            return string.Join("\r\n", lines);
        }

        /// <summary>"Online now", "Last seen 5 minutes ago", "Last seen recently"; null if they hide it completely.</summary>
        public static string LastSeen(UserStatus status, DateTime nowUtc)
        {
            if (status is UserStatusOnline) return S.TgOnlineNow;
            var off = status as UserStatusOffline;
            if (off != null) return S.TgLastSeen(PostText.Age(off.was_online.ToUniversalTime().ToString("o"), nowUtc));
            if (status is UserStatusRecently) return S.TgSeenRecently;
            if (status is UserStatusLastWeek) return S.TgSeenThisWeek;
            if (status is UserStatusLastMonth) return S.TgSeenThisMonth;
            return null;
        }

        /// <summary>
        /// A sponsored message as a row in the channel. Its id is above any real message's, so it sits after the
        /// newest post, where Telegram requires it.
        /// </summary>
        public static TgMessage SponsoredMessage(SponsoredMessage s, string key, string channelTitle, int n)
        {
            return new TgMessage
            {
                ChatKey = key,
                ChatTitle = channelTitle,
                Id = int.MaxValue - n,
                Sponsored = true,
                Sender = string.IsNullOrWhiteSpace(s.title) ? S.TgSponsor : PostText.OneLine(s.title),
                Text = s.message ?? "",
                Date = DateTime.UtcNow,
                SponsorId = s.random_id,
                SponsorUrl = s.url,
                SponsorButton = string.IsNullOrWhiteSpace(s.button_text) ? null : s.button_text,
                SponsorInfo = string.Join("\n", new[] { s.sponsor_info, s.additional_info }.Where(x => !string.IsNullOrWhiteSpace(x))),
                Reactions = new List<TgReaction>(),
            };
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
            if (big == null) return null;
            return new TgChat { Key = key, Title = NameOf(big), IsGroup = true, IsChannel = big.IsChannel, CantPost = !CanPost(big), Username = big.username, CanJoin = big.flags.HasFlag(Channel.Flags.left) };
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
            else if (m.media is MessageMediaPoll)
            {
                var mp = (MessageMediaPoll)m.media;
                result.Media = S.TgPoll;
                if (mp.poll != null)
                {
                    result.PollQuestion = mp.poll.question == null ? "" : mp.poll.question.text ?? "";
                    result.Poll = PollOf(mp.poll, mp.results, mine);
                    result.PollOptions = mp.poll.answers.OfType<PollAnswer>().Select(a => a.option).ToArray();
                }
            }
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
            // A reply to a message in this chat. Who wrote that is filled in later, once it's known.
            var reply = m.reply_to as MessageReplyHeader;
            if (reply != null && reply.flags.HasFlag(MessageReplyHeader.Flags.forum_topic))
            {
                // In a group with topics, a message "replying" to the topic's first message just belongs to that topic.
                bool inside = reply.flags.HasFlag(MessageReplyHeader.Flags.has_reply_to_top_id);
                result.TopicId = inside ? reply.reply_to_top_id : reply.reply_to_msg_id;
                if (!inside) reply = null;
            }
            if (reply != null && reply.reply_to_peer_id == null && reply.flags.HasFlag(MessageReplyHeader.Flags.has_reply_to_msg_id))
            {
                result.ReplyToId = reply.reply_to_msg_id;
                if (!string.IsNullOrEmpty(reply.quote_text)) result.ReplyToText = PostText.OneLine(reply.quote_text);
            }
            return result;
        }

        /// <summary>
        /// A Telegram poll in Mastodon's form. Results are shown once you've voted, it's closed, or it's yours;
        /// until then Telegram may not send them at all.
        /// </summary>
        public static Poll PollOf(TL.Poll p, PollResults r, bool mine)
        {
            var answers = p.answers.OfType<PollAnswer>().ToList();
            var voters = r == null || r.results == null ? new PollAnswerVoters[0] : r.results;
            bool closed = p.flags.HasFlag(TL.Poll.Flags.closed)
                || (p.close_date != default(DateTime) && p.close_date.Year > 1970 && p.close_date <= DateTime.UtcNow);
            var poll = new Poll
            {
                Id = p.id.ToString(),
                Expired = closed,
                ExpiresAt = !closed && p.close_date.Year > 1970 ? p.close_date.ToUniversalTime().ToString("o") : null,
                Multiple = p.flags.HasFlag(TL.Poll.Flags.multiple_choice),
                OwnVotes = new List<int>(),
                Options = new List<PollOption>(),
            };
            long votes = 0;
            for (int i = 0; i < answers.Count; i++)
            {
                var a = answers[i];
                var v = voters.FirstOrDefault(x => x.option == a.option);
                var title = PostText.OneLine(a.text == null ? "" : a.text.text ?? "");
                if (v != null && v.flags.HasFlag(PollAnswerVoters.Flags.correct)) title += " " + S.TgRightAnswer;
                if (v != null && v.flags.HasFlag(PollAnswerVoters.Flags.chosen)) poll.OwnVotes.Add(i);
                poll.Options.Add(new PollOption { Title = title, VotesCount = v == null ? (long?)null : v.voters });
                if (v != null) votes += v.voters;
            }
            bool counts = voters.Length > 0;
            poll.Voted = poll.OwnVotes.Count > 0 || (mine && counts);
            long people = r != null ? r.total_voters : 0;
            // With one choice each, votes and people are the same.
            poll.VotesCount = poll.Multiple ? votes : Math.Max(votes, people);
            poll.VotersCount = poll.Multiple ? people : (long?)null;
            return poll;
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
