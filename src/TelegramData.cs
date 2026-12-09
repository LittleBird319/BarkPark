// Bark Park - Telegram chats and messages, in plain form, and how they are put into words.

using System;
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
    }

    public class TgMessage
    {
        public string ChatKey, ChatTitle;
        public int Id;
        public string Sender = "";
        public bool Mine, MentionsMe;
        public string Text = "";
        /// <summary>What is attached, in words, such as "Voice message, 12 seconds". Null if nothing.</summary>
        public string Media;
        public DateTime Date;
        /// <summary>When a disappearing message has to go.</summary>
        public DateTime? Expires;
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
            var text = PostText.OneLine(m.Text);
            if (m.Media == null) return text;
            return text.Length == 0 ? m.Media : m.Media + ": " + text;
        }

        static string When(TgMessage m, DateTime nowUtc, TimeStyle style)
        {
            return PostText.When(m.Date.ToUniversalTime().ToString("o"), nowUtc, style);
        }

        public static string Line(TgMessage m, DateTime nowUtc, TimeStyle style)
        {
            return (m.Mine ? S.TgYou : m.Sender) + ": " + Body(m) + ", " + When(m, nowUtc, style);
        }

        public static string Full(TgMessage m, DateTime nowUtc, TimeStyle style)
        {
            var words = m.Media == null ? m.Text : m.Media + (string.IsNullOrEmpty(m.Text) ? "" : "\n" + m.Text);
            return ((m.Mine ? S.TgYou : m.Sender) + "\n" + words + "\n" + When(m, nowUtc, style)).Replace("\r\n", "\n").Replace("\n", "\r\n");
        }

        public static string Line(TgChat c, DateTime nowUtc, TimeStyle style)
        {
            var line = c.Title;
            if (c.IsGroup) line += ", " + S.TgGroup;
            if (c.Unread > 0) line += ", " + S.Count(c.Unread, "unread message", "unread messages");
            if (c.Muted) line += ", " + S.TgMuted;
            if (c.Last != null)
            {
                // In a one-to-one chat the name is already said.
                var who = c.Last.Mine ? S.TgYou + ": " : c.IsGroup ? c.Last.Sender + ": " : "";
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
