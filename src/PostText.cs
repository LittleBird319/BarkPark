// Bark Park - turning a post into words to read.

using System;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace BarkPark
{
    /// <summary>How the time of a post is told.</summary>
    public enum TimeStyle { Ago, Clock, Both }

    public static class PostText
    {
        /// <summary>Mastodon sends posts as HTML. This keeps the words and the line breaks.</summary>
        public static string FromHtml(string html)
        {
            if (string.IsNullOrEmpty(html)) return "";
            var t = html.Replace("\r", "").Replace("\n", " ");
            t = Regex.Replace(t, @"<br\s*/?>", "\n", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"</(p|li|blockquote|ul|ol|pre|h[1-6])>", "\n", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"<[^>]*>", "");
            t = WebUtility.HtmlDecode(t);
            t = Regex.Replace(t, @"[ \t]+\n", "\n");
            t = Regex.Replace(t, @"\n{2,}", "\n");
            return t.Trim();
        }

        public static string OneLine(string t) { return Regex.Replace(t ?? "", @"\s+", " ").Trim(); }

        public static string Age(string createdAt, DateTime nowUtc)
        {
            DateTime when;
            if (!Parse(createdAt, out when)) return "";
            var ago = nowUtc - when;
            if (ago.TotalSeconds < 60) return "just now";
            if (ago.TotalMinutes < 60) return S.Count((int)ago.TotalMinutes, "minute", "minutes") + " ago";
            if (ago.TotalHours < 24) return S.Count((int)ago.TotalHours, "hour", "hours") + " ago";
            if (ago.TotalDays < 7) return S.Count((int)ago.TotalDays, "day", "days") + " ago";
            return when.ToLocalTime().ToString("MMMM d, yyyy");
        }

        /// <summary>
        /// "11:30 PM" for today, "December 7, 11:30 PM" for earlier days, with the year if it isn't this year.
        /// The clock follows the Windows regional settings (12 or 24 hour).
        /// </summary>
        static string Clock(DateTime when, DateTime now)
        {
            var time = when.ToString("t");
            if (when.Date == now.Date) return time;
            var date = when.ToString(when.Year == now.Year ? "MMMM d" : "MMMM d, yyyy", CultureInfo.InvariantCulture);
            return date + ", " + time;
        }

        public static string When(string createdAt, DateTime nowUtc, TimeStyle style)
        {
            var ago = Age(createdAt, nowUtc);
            DateTime utc;
            if (style == TimeStyle.Ago || !Parse(createdAt, out utc)) return ago;
            var clock = Clock(utc.ToLocalTime(), nowUtc.ToLocalTime());
            if (style == TimeStyle.Clock) return clock;
            // Past a week "how long ago" is already a date, so it isn't said twice.
            return nowUtc - utc < TimeSpan.FromDays(7) ? clock + ", " + ago : clock;
        }

        static bool Parse(string createdAt, out DateTime utc)
        {
            return DateTime.TryParse(createdAt, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out utc);
        }

        static string Kind(string type)
        {
            switch (type)
            {
                case "image": return "Image";
                case "video": return "Video";
                case "gifv": return "Animation";
                case "audio": return "Audio";
                default: return "Attachment";
            }
        }

        static string Attachments(Status s)
        {
            if (s.Attachments == null) return "";
            var b = new StringBuilder();
            foreach (var m in s.Attachments)
            {
                var d = OneLine(m.Description);
                if (d.Length == 0) d = S.NoDescription;
                else d = d.TrimEnd('.');
                b.Append(Kind(m.Type)).Append(": ").Append(d).Append(". ");
            }
            return b.ToString().TrimEnd();
        }

        static string Who(Status s)
        {
            var post = s.Reblog ?? s;
            var name = post.Account == null ? "" : OneLine(post.Account.Name);
            if (s.Reblog != null && s.Account != null) name = S.Boosted(OneLine(s.Account.Name)) + name;
            return name;
        }

        static string From(Status post, bool show)
        {
            return !show || post.Application == null ? "" : OneLine(post.Application.Name);
        }

        /// <summary>The line in the timeline list. A content warning hides the post until it is opened.</summary>
        public static string Line(Status s, DateTime nowUtc, TimeStyle style = TimeStyle.Ago, bool showApp = true)
        {
            var post = s.Reblog ?? s;
            var b = new StringBuilder(Who(s)).Append(": ");
            if (!string.IsNullOrWhiteSpace(post.SpoilerText))
                b.Append(S.ContentWarning(OneLine(post.SpoilerText).TrimEnd('.'))).Append(". ").Append(S.EnterToRead);
            else
            {
                var text = OneLine(FromHtml(post.Content));
                var media = Attachments(post);
                b.Append(text);
                if (media.Length > 0) b.Append(text.Length > 0 ? " " : "").Append(media);
            }
            var age = When(post.CreatedAt, nowUtc, style);
            if (age.Length > 0)
            {
                // No comma straight after a full stop, question mark or exclamation mark.
                var line = b.ToString().TrimEnd();
                bool ended = line.EndsWith(".") || line.EndsWith("!") || line.EndsWith("?");
                b.Append(ended ? " " : ", ").Append(age);
            }
            var app = From(post, showApp);
            if (app.Length > 0) b.Append(", from ").Append(app);
            return b.ToString();
        }

        /// <summary>The whole post, one thing per line.</summary>
        public static string Full(Status s, DateTime nowUtc, TimeStyle style = TimeStyle.Ago, bool showApp = true)
        {
            var post = s.Reblog ?? s;
            var b = new StringBuilder(Who(s));
            if (post.Account != null) b.Append(" (@").Append(post.Account.Acct).Append(")");
            b.Append("\n");
            if (!string.IsNullOrWhiteSpace(post.SpoilerText)) b.Append(S.ContentWarning(OneLine(post.SpoilerText))).Append("\n");
            var text = FromHtml(post.Content);
            if (text.Length > 0) b.Append(text).Append("\n");
            var media = Attachments(post);
            if (media.Length > 0) b.Append(media).Append("\n");
            b.Append(When(post.CreatedAt, nowUtc, style));
            var app = From(post, showApp);
            if (app.Length > 0) b.Append("\nPosted from ").Append(app);
            return b.ToString().TrimEnd().Replace("\n", "\r\n");
        }
    }
}
