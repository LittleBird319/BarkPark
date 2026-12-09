// Bark Park - one row in a buffer: a post, a notification, a person or a hashtag.

using System;

namespace BarkPark
{
    public class Item
    {
        /// <summary>Tells rows apart, so none is shown twice.</summary>
        public string Id;
        /// <summary>For direct messages: the conversation, so a new message replaces the older row.</summary>
        public string Group;
        public Status Status;
        public Account Account;
        public Notification Notification;
        public Tag Tag;
        public TgChat Chat;
        public TgMessage Message;

        /// <summary>The user's choices, for how rows are worded.</summary>
        public static Settings Look = new Settings();

        public static Item Of(Status s) { return new Item { Id = s.Id, Status = s }; }
        public static Item Of(Account a) { return new Item { Id = a.Id, Account = a }; }
        public static Item Of(Tag t) { return new Item { Id = t.Name, Tag = t }; }
        public static Item Of(Notification n) { return new Item { Id = n.Id, Status = n.Status, Notification = n }; }
        public static Item Of(Conversation c)
        {
            return new Item { Id = c.Id + "/" + (c.LastStatus == null ? "" : c.LastStatus.Id), Group = c.Id, Status = c.LastStatus };
        }

        public static Item Of(TgChat c) { return new Item { Id = c.Key, Chat = c }; }
        public static Item Of(TgMessage m) { return new Item { Id = m.Id.ToString(), Message = m }; }

        /// <summary>The post behind this row (a boost's original), or null.</summary>
        public Status Post { get { return Status == null ? null : Status.Reblog ?? Status; } }

        /// <summary>The person this row is about, or null.</summary>
        public Account Person
        {
            get
            {
                if (Account != null) return Account;
                if (Notification != null) return Notification.Account;
                return Post == null ? null : Post.Account;
            }
        }

        public string Line(DateTime nowUtc)
        {
            var style = (TimeStyle)Look.Times;
            if (Chat != null) return TgText.Line(Chat, nowUtc, style);
            if (Message != null) return TgText.Line(Message, nowUtc, style);
            if (Tag != null) return "#" + Tag.Name;
            if (Account != null)
            {
                var bio = PostText.OneLine(Emoji.Clean(PostText.FromHtml(Account.Note), Account.Emojis));
                return PostText.OneLine(Account.Name) + " (@" + Account.Acct + ")" + (bio.Length > 0 ? ": " + bio : "");
            }
            if (Notification != null)
            {
                var who = Notification.Account == null ? "" : PostText.OneLine(Notification.Account.Name);
                var what = S.Happened(Notification.Type);
                var when = PostText.When(Notification.CreatedAt, nowUtc, style);
                if (Status == null) return who + " " + what + ", " + when;
                if (Notification.Type == "mention") return who + " " + what + ". " + PostText.Line(Status, nowUtc, style, !Look.NoApp);
                return who + " " + what + ", " + when + ": " + PostText.Line(Status, nowUtc, style, !Look.NoApp);
            }
            return Status == null ? "" : PostText.Line(Status, nowUtc, style, !Look.NoApp);
        }

        public string Full(DateTime nowUtc)
        {
            var style = (TimeStyle)Look.Times;
            if (Chat != null) return Line(nowUtc);
            if (Message != null) return TgText.Full(Message, nowUtc, style);
            if (Tag != null) return Line(nowUtc);
            if (Account != null)
            {
                var bio = Emoji.Clean(PostText.FromHtml(Account.Note), Account.Emojis);
                return (PostText.OneLine(Account.Name) + "\n@" + Account.Acct + "\n" + (bio.Length > 0 ? bio + "\n" : "") +
                    S.Count(Account.Posts, "post", "posts") + ", " + S.Count(Account.Followers, "follower", "followers") +
                    ", following " + Account.Following).Replace("\n", "\r\n");
            }
            if (Notification != null)
            {
                var first = (Notification.Account == null ? "" : PostText.OneLine(Notification.Account.Name)) + " " + S.Happened(Notification.Type) + ".";
                return Status == null ? first : first + "\r\n" + PostText.Full(Status, nowUtc, style, !Look.NoApp);
            }
            return Status == null ? "" : PostText.Full(Status, nowUtc, style, !Look.NoApp);
        }

        public override string ToString() { return Line(DateTime.UtcNow); }
    }
}
