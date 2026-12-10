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
            if (m.Media == null) return from + text;
            var media = Emoji.Clean(m.Media);
            return from + (text.Length == 0 ? media : media + ": " + text);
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
            var after = m.Edited ? ", " + S.TgEdited : "";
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

        public static string Line(TgMessage m, DateTime nowUtc, TimeStyle style)
        {
            return Where(m) + (m.Mine ? S.TgYou : Name(m.Sender)) + ": " + Body(m) + After(m) + (m.Pinned ? ", " + S.TgPinned : "") + ", " + When(m, nowUtc, style);
        }

        public static string Full(TgMessage m, DateTime nowUtc, TimeStyle style)
        {
            var text = Emoji.Clean(m.Text);
            if (text.Length == 0 && !string.IsNullOrEmpty(m.Text)) text = S.OnlyEmojis;
            var words = m.Media == null ? text : Emoji.Clean(m.Media) + (text.Length == 0 ? "" : "\n" + text);
            if (m.ForwardedFrom != null) words = S.TgForwardedFrom(Name(m.ForwardedFrom)) + ".\n" + words;
            var head = Where(m) + (m.Mine ? S.TgYou : Name(m.Sender)) + (m.Pinned ? ", " + S.TgPinned : "");
            var reactions = Reactions(m);
            var end = When(m, nowUtc, style) + (m.Edited ? ", " + S.TgEdited : "") + (reactions.Length == 0 ? "" : "\n" + S.TgReactionsAre(reactions));
            return (head + "\n" + words + "\n" + end).Replace("\r\n", "\n").Replace("\n", "\r\n");
        }

        public static string Line(TgChat c, DateTime nowUtc, TimeStyle style)
        {
            var line = Name(c.Title);
            if (!string.IsNullOrEmpty(c.Username)) line += ", @" + c.Username;
            if (c.IsGroup) line += ", " + S.TgGroup;
            if (c.CanJoin) line += ", " + S.TgNotJoined;
            if (c.Unread > 0) line += ", " + S.Count(c.Unread, "unread message", "unread messages");
            if (c.Muted) line += ", " + S.TgMuted;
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
