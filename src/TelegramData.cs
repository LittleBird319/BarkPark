// Bark Park - Telegram chats and messages, in plain form, and how they are put into words.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace BarkPark
{
    public class TgChat
    {
        /// <summary>"u123" a person, "c123" a small group, "s123" a large group.</summary>
        public string Key;
        public string Title;
        public bool IsGroup, Muted;
        /// <summary>When a mute ends; Telegram's "for good" is a date in 2038.</summary>
        public DateTime? MutedUntil;
        /// <summary>The newest message of theirs you've read; anything after it is unread.</summary>
        public int ReadInboxMax;
        /// <summary>Words you started writing here and didn't send, kept by Telegram on all your devices.</summary>
        public string Draft;
        /// <summary>A channel: posts by its admins, which everyone else reads.</summary>
        public bool IsChannel;
        /// <summary>A channel you can only read: you aren't its owner or an admin who may post.</summary>
        public bool CantPost;
        public int Unread;
        public TgMessage Last;
        /// <summary>For search results: their @username, and whether it's a public group you haven't joined.</summary>
        public string Username;
        public bool CanJoin;
    }

    public class TgMessage
    {
        public string ChatKey, ChatTitle;
        public int Id;
        public string Sender = "";
        /// <summary>Who wrote it, as a chat key ("u123").</summary>
        public string SenderKey;
        public bool Mine, MentionsMe, Pinned;
        public string Text = "";
        /// <summary>What is attached, in words, such as "Voice message, 12 seconds". Null if nothing.</summary>
        public string Media;
        /// <summary>"voice", "audio", "video", "picture" or "file"; null for nothing that can be fetched.</summary>
        public string Kind;
        public string FileName;
        public long Size;
        /// <summary>Telegram's own description of the file, used to fetch it.</summary>
        public object File;
        public DateTime Date;
        /// <summary>When a disappearing message has to go.</summary>
        public DateTime? Expires;
        /// <summary>Says which chat it's in, for search results from all chats.</summary>
        public bool ShowChat;
        /// <summary>Who first wrote a forwarded message; null if it isn't forwarded.</summary>
        public string ForwardedFrom;
        public bool Edited;
        public List<TgReaction> Reactions = new List<TgReaction>();
        /// <summary>The message this one answers, in the same chat; 0 if it isn't a reply.</summary>
        /// <summary>The topic of a group with topics that this message belongs to; 0 outside topics.</summary>
        public int TopicId;
        public int ReplyToId;
        /// <summary>Who wrote the message it answers, once known; null if not known (or deleted).</summary>
        public string ReplyToWho;
        public bool ReplyToMine;
        /// <summary>What the answered message said, briefly.</summary>
        public string ReplyToText;
        /// <summary>A poll, in the same form as Mastodon's, so it reads and votes the same way. Null if none.</summary>
        public Poll Poll;
        public string PollQuestion;
        /// <summary>Telegram's own name for each answer, used to vote.</summary>
        public string[] PollOptions;
        /// <summary>Yours, and nobody in the chat has read it yet.</summary>
        public bool Unseen;
        /// <summary>A sponsored message (an ad) shown in a channel, as Telegram requires; not a real message.</summary>
        public bool Sponsored;
        /// <summary>For a sponsored message: Telegram's id for reporting it seen or opened, and where it leads.</summary>
        public byte[] SponsorId;
        public string SponsorUrl, SponsorButton, SponsorInfo;

        public TgMessage Copy() { return (TgMessage)MemberwiseClone(); }
    }

    public class TgReaction
    {
        /// <summary>The emoji, or null for a custom or paid reaction.</summary>
        public string Emoji;
        public int Count;
        /// <summary>One of them is yours.</summary>
        public bool Mine;
    }

    /// <summary>A person: a contact, a group member or someone you blocked.</summary>
    public class TgPerson
    {
        public string Key, Name, Username;
        public bool Me, Owner, Admin;

        public override string ToString()
        {
            var line = TgText.Name(Name);
            if (!string.IsNullOrEmpty(Username)) line += ", @" + Username;
            if (Me) line += ", " + S.TgThatsYou;
            if (Owner) line += ", " + S.TgOwner;
            else if (Admin) line += ", " + S.TgAdmin;
            return line;
        }
    }

    public class TgGroupInfo
    {
        public List<TgPerson> Members = new List<TgPerson>();
        public int Total;
    }

    /// <summary>What Bark Park remembers for Telegram. Saved locked to this Windows account.</summary>
    [DataContract]
    public class TelegramAccount
    {
        [DataMember] public int ApiId;
        [DataMember] public string ApiHash;
        [DataMember] public string Phone;
        [DataMember] public byte[] Session;
    }

    public static class TgText
    {
        public static string Body(TgMessage m)
        {
            var said = PostText.OneLine(m.Text);
            var text = Emoji.Clean(said);
            if (text.Length == 0 && said.Length > 0) text = S.OnlyEmojis;
            var from = m.ForwardedFrom == null ? "" : S.TgForwardedFrom(Name(m.ForwardedFrom)) + ". ";
            if (m.Poll != null) return from + PollWords(m, DateTime.UtcNow);
            if (m.Media == null) return from + text;
            var media = Emoji.Clean(m.Media);
            return from + (text.Length == 0 ? media : media + ": " + text);
        }

        /// <summary>"Poll: Cats or dogs? Cats: 3 votes, 60 percent (your vote); Dogs: ... 5 votes, open."</summary>
        public static string PollWords(TgMessage m, DateTime nowUtc)
        {
            var line = PostText.PollLine(m.Poll, nowUtc);
            if (line.StartsWith("Poll: ")) line = line.Substring(6);
            // The message line goes on after it, so no full stop of its own.
            return S.TgPollIs(Question(m)) + line.TrimEnd('.');
        }

        static string Question(TgMessage m)
        {
            var q = Emoji.Clean(PostText.OneLine(m.PollQuestion ?? "")).Trim();
            if (q.Length == 0) return "";
            return q + (q.EndsWith("?") || q.EndsWith(".") || q.EndsWith("!") ? " " : ". ");
        }

        /// <summary>For the results window: the question, one answer per line, then the totals.</summary>
        public static string PollResults(TgMessage m, DateTime nowUtc)
        {
            var q = Emoji.Clean(m.PollQuestion ?? "").Trim();
            var results = PostText.PollResults(null, m.Poll, nowUtc);
            return q.Length == 0 ? results : q + "\n\n" + results;
        }

        /// <summary>The reactions people know by sight, in Telegram's form (no variation selector), with their names.</summary>
        public static readonly string[][] ReactionChoices =
        {
            new[] { "\U0001F44D", "thumbs up" },
            new[] { "❤", "heart" },
            new[] { "\U0001F923", "laughing" },
            new[] { "\U0001F525", "fire" },
            new[] { "\U0001F44F", "clapping" },
            new[] { "\U0001F970", "smiling with hearts" },
            new[] { "\U0001F60D", "heart eyes" },
            new[] { "\U0001F601", "big grin" },
            new[] { "\U0001F389", "party" },
            new[] { "\U0001F64F", "thank you" },
            new[] { "\U0001F917", "hug" },
            new[] { "\U0001F44C", "OK" },
            new[] { "\U0001F4AF", "hundred" },
            new[] { "\U0001F91D", "handshake" },
            new[] { "\U0001F914", "thinking" },
            new[] { "\U0001F440", "eyes" },
            new[] { "\U0001F631", "shocked" },
            new[] { "\U0001F622", "sad" },
            new[] { "\U0001F62D", "crying" },
            new[] { "\U0001F494", "broken heart" },
            new[] { "\U0001F44E", "thumbs down" },
            new[] { "\U0001F60E", "cool" },
            new[] { "\U0001F3C6", "trophy" },
        };

        /// <summary>A reaction's name, such as "thumbs up"; emoji Bark Park has no name for are said as they are.</summary>
        public static string ReactionName(string emoji)
        {
            if (string.IsNullOrEmpty(emoji)) return S.TgOtherReaction;
            var plain = emoji.Replace("️", "");
            foreach (var r in ReactionChoices) if (r[0] == plain) return r[1];
            var shown = Emoji.Clean(emoji);
            return string.IsNullOrWhiteSpace(shown) ? S.TgOtherReaction : shown;
        }

        /// <summary>"thumbs up 3, including yours; heart 1", or "" for none.</summary>
        public static string Reactions(TgMessage m)
        {
            if (m.Reactions == null || m.Reactions.Count == 0) return "";
            return string.Join("; ", m.Reactions.Select(r => ReactionName(r.Emoji) + " " + r.Count + (r.Mine ? ", " + S.TgIncludingYours : "")));
        }

        /// <summary>Edited, then reactions, each after a comma: said after the message's words.</summary>
        static string After(TgMessage m)
        {
            var after = (m.Unseen ? ", " + S.TgNotSeen : "") + (m.Edited ? ", " + S.TgEdited : "");
            var reactions = Reactions(m);
            return after + (reactions.Length == 0 ? "" : ", " + S.TgReactionsAre(reactions));
        }

        public static string Name(string name)
        {
            var shown = Emoji.Clean(name);
            return string.IsNullOrWhiteSpace(shown) ? S.TgNoName : shown;
        }

        static string When(TgMessage m, DateTime nowUtc, TimeStyle style)
        {
            return PostText.When(m.Date.ToUniversalTime().ToString("o"), nowUtc, style);
        }

        /// <summary>
        /// For search results from all chats: the chat's name first, unless the sender's name already says it
        /// (someone else writing to you in a one-to-one chat).
        /// </summary>
        static string Where(TgMessage m)
        {
            if (!m.ShowChat || m.ChatKey == null || (!m.Mine && m.ChatKey.StartsWith("u"))) return "";
            return Name(m.ChatTitle) + ". ";
        }

        /// <summary>", replying to Ann", ", replying to you", or "" for a message that isn't a reply.</summary>
        static string Replying(TgMessage m)
        {
            if (m.ReplyToId == 0) return "";
            if (m.ReplyToMine) return ", " + S.TgReplyingTo(S.TgYouLower);
            return ", " + (m.ReplyToWho == null ? S.TgReplyingToMessage : S.TgReplyingTo(Name(m.ReplyToWho)));
        }

        public static string Line(TgMessage m, DateTime nowUtc, TimeStyle style)
        {
            // An ad Telegram requires in channels: said to be one first, and never with a time.
            if (m.Sponsored) return S.TgSponsored + ", " + Name(m.Sender) + ": " + Body(m) + (m.SponsorButton == null ? "" : ", " + Emoji.Clean(m.SponsorButton));
            return Where(m) + (m.Mine ? S.TgYou : Name(m.Sender)) + Replying(m) + ": " + Body(m) + After(m) + (m.Pinned ? ", " + S.TgPinned : "") + ", " + When(m, nowUtc, style);
        }

        public static string Full(TgMessage m, DateTime nowUtc, TimeStyle style)
        {
            if (m.Sponsored)
            {
                var ad = S.TgSponsored + ": " + Name(m.Sender) + "\n" + Emoji.Clean(m.Text);
                if (!string.IsNullOrWhiteSpace(m.SponsorInfo)) ad += "\n\n" + Emoji.Clean(m.SponsorInfo);
                if (!string.IsNullOrEmpty(m.SponsorUrl)) ad += "\n\n" + S.TgSponsorOpens(m.SponsorButton == null ? m.SponsorUrl : Emoji.Clean(m.SponsorButton) + ", " + m.SponsorUrl);
                return ad.Replace("\r\n", "\n").Replace("\n", "\r\n");
            }
            var text = Emoji.Clean(m.Text);
            if (text.Length == 0 && !string.IsNullOrEmpty(m.Text)) text = S.OnlyEmojis;
            var words = m.Poll != null ? Emoji.Clean(m.PollQuestion ?? "") + "\n" + PostText.PollLines(m.Poll, nowUtc)
                : m.Media == null ? text : Emoji.Clean(m.Media) + (text.Length == 0 ? "" : "\n" + text);
            if (m.ForwardedFrom != null) words = S.TgForwardedFrom(Name(m.ForwardedFrom)) + ".\n" + words;
            var head = Where(m) + (m.Mine ? S.TgYou : Name(m.Sender)) + (m.Pinned ? ", " + S.TgPinned : "");
            // What it answers, so the reply makes sense on its own.
            var quoted = Emoji.Clean(m.ReplyToText ?? "");
            if (m.ReplyToId != 0)
                head += "\n" + char.ToUpperInvariant(Replying(m)[2]) + Replying(m).Substring(3) + (quoted.Length == 0 ? "" : ": " + quoted);
            var reactions = Reactions(m);
            var end = When(m, nowUtc, style) + (m.Unseen ? ", " + S.TgNotSeen : "") + (m.Edited ? ", " + S.TgEdited : "") + (reactions.Length == 0 ? "" : "\n" + S.TgReactionsAre(reactions));
            return (head + "\n" + words + "\n" + end).Replace("\r\n", "\n").Replace("\n", "\r\n");
        }

        public static string Line(TgChat c, DateTime nowUtc, TimeStyle style)
        {
            var line = Name(c.Title);
            if (!string.IsNullOrEmpty(c.Username)) line += ", @" + c.Username;
            if (c.IsChannel) line += ", " + S.TgChannel;
            else if (c.IsGroup) line += ", " + S.TgGroup;
            if (c.CanJoin) line += ", " + S.TgNotJoined;
            if (c.Unread > 0) line += ", " + S.Count(c.Unread, "unread message", "unread messages");
            if (c.Muted) line += ", " + S.TgMuted;
            // As Telegram's apps do, a draft is said before the last message.
            if (!string.IsNullOrWhiteSpace(c.Draft)) line += ". " + S.TgDraftIs(PostText.OneLine(Emoji.Clean(c.Draft)));
            if (c.Last != null)
            {
                // In a one-to-one chat the name is already said.
                var who = c.Last.Mine ? S.TgYou + ": " : c.IsGroup ? Name(c.Last.Sender) + ": " : "";
                line += ". " + who + Body(c.Last) + ", " + When(c.Last, nowUtc, style);
            }
            return line;
        }

        public static string Duration(double seconds)
        {
            int all = Math.Max(0, (int)Math.Round(seconds)), m = all / 60, s = all % 60;
            if (m == 0) return S.Count(s, "second", "seconds");
            return S.Count(m, "minute", "minutes") + (s == 0 ? "" : " " + S.Count(s, "second", "seconds"));
        }
    }
}
