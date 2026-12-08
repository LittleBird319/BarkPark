// Bark Park - hiding what you don't want to see. Nothing is deleted: turn a filter off and the posts come back.

using System;
using System.Text.RegularExpressions;

namespace BarkPark
{
    public enum FilterType { Word, Hashtag, Person, Server }

    public static class Filters
    {
        /// <summary>Tidies what was typed: "#Dogs" becomes "dogs", "@sam@x.org" becomes "sam@x.org".</summary>
        public static string Tidy(FilterType type, string value)
        {
            var v = (value ?? "").Trim();
            if (type == FilterType.Hashtag) v = v.TrimStart('#');
            if (type == FilterType.Person) v = v.TrimStart('@');
            if (type == FilterType.Server)
            {
                var address = Mastodon.ServerAddress(v);
                v = address == null ? "" : address.Substring("https://".Length);
            }
            return v;
        }

        static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        static string ServerOf(Account a, string myServer)
        {
            if (a == null || a.Acct == null) return "";
            int at = a.Acct.IndexOf('@');
            return at < 0 ? myServer : a.Acct.Substring(at + 1);
        }

        static bool Matches(Filter f, Item item, string myServer)
        {
            var post = item.Post;
            var type = (FilterType)f.Type;
            if (type == FilterType.Person || type == FilterType.Server)
            {
                // Whoever wrote it, boosted it, or caused the notification.
                var people = new[] { item.Person, item.Status == null ? null : item.Status.Account };
                foreach (var a in people)
                {
                    if (a == null) continue;
                    if (type == FilterType.Person && Same(a.Acct, f.Value)) return true;
                    if (type == FilterType.Server && Same(ServerOf(a, myServer), f.Value)) return true;
                }
                return false;
            }
            if (post == null) return false;
            if (type == FilterType.Hashtag)
                return post.Tags != null && post.Tags.Exists(t => Same(t.Name, f.Value));
            var text = PostText.FromHtml(post.Content) + "\n" + post.SpoilerText;
            if (post.Attachments != null) foreach (var m in post.Attachments) text += "\n" + m.Description;
            return Regex.IsMatch(text, @"(?<!\w)" + Regex.Escape(f.Value) + @"(?!\w)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        /// <param name="timeline">True for timelines, where hiding boosts, replies and undescribed media applies too.</param>
        public static bool Hidden(Item item, Settings s, string myServer, bool timeline)
        {
            if (s.Filters != null)
                foreach (var f in s.Filters)
                    if (!string.IsNullOrEmpty(f.Value) && Matches(f, item, myServer)) return true;
            if (!timeline || item.Status == null) return false;
            if (s.HideBoosts && item.Status.Reblog != null) return true;
            var post = item.Post;
            if (s.HideReplies && post.InReplyTo != null) return true;
            if (s.HideNoDescription && post.Attachments != null && post.Attachments.Exists(m => string.IsNullOrWhiteSpace(m.Description))) return true;
            return false;
        }
    }
}
