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

        /// <summary>"video", "audio" or "picture" for what a post carries (video wins over audio, audio over pictures), or null.</summary>
        public static string MediaKind(Status post)
        {
            if (post == null || post.Attachments == null) return null;
            string found = null;
            foreach (var m in post.Attachments)
            {
                var t = m.Type ?? "";
                if (t == "video" || t == "gifv") return "video";
                if (t == "audio") found = "audio";
                else if (t == "image" && found == null) found = "picture";
            }
            return found;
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

        static string Closing(Poll p, DateTime nowUtc)
        {
            DateTime end;
            if (p.Expired) return "closed";
            if (p.ExpiresAt == null || !Parse(p.ExpiresAt, out end)) return "open";
            var left = end - nowUtc;
            if (left.TotalSeconds <= 0) return "closed";
            // Rounded up, so a one day poll just posted says "1 day", not "23 hours".
            if (left.TotalMinutes <= 59) return "closes in " + S.Count(Math.Max(1, (int)Math.Ceiling(left.TotalMinutes)), "minute", "minutes");
            if (left.TotalHours <= 23) return "closes in " + S.Count((int)Math.Ceiling(left.TotalHours), "hour", "hours");
            return "closes in " + S.Count((int)Math.Ceiling(left.TotalDays), "day", "days");
        }

        /// <summary>One answer, with its share of the vote once you're allowed to see it.</summary>
        static string Answer(Poll p, int i)
        {
            var option = p.Options[i];
            var words = OneLine(option.Title).TrimEnd('.');
            bool show = p.Expired || p.Voted == true;
            if (show && option.VotesCount != null)
            {
                // With more than one choice each, shares are out of the people who voted.
                long all = p.Multiple && p.VotersCount > 0 ? p.VotersCount.Value : p.VotesCount;
                words += " " + (all > 0 ? (int)Math.Round(100.0 * option.VotesCount.Value / all, MidpointRounding.AwayFromZero) : 0) + " percent";
            }
            if (p.OwnVotes != null && p.OwnVotes.Contains(i)) words += " (your vote)";
            return words;
        }

        static string Totals(Poll p, DateTime nowUtc)
        {
            var votes = p.Multiple && p.VotersCount != null
                ? S.Count(p.VotersCount.Value, "voter", "voters") : S.Count(p.VotesCount, "vote", "votes");
            return votes + ", " + Closing(p, nowUtc);
        }

        public static string PollLine(Poll p, DateTime nowUtc)
        {
            if (p == null || p.Options == null) return "";
            var answers = new string[p.Options.Count];
            for (int i = 0; i < answers.Length; i++) answers[i] = Answer(p, i);
            return "Poll: " + string.Join(", ", answers) + ". " + Totals(p, nowUtc) + ".";
        }

        public static string PollLines(Poll p, DateTime nowUtc)
        {
            if (p == null || p.Options == null) return "";
            var b = new StringBuilder(p.Multiple ? "Poll, pick any number:\n" : "Poll, pick one:\n");
            for (int i = 0; i < p.Options.Count; i++) b.Append(Answer(p, i)).Append("\n");
            return b.Append(Totals(p, nowUtc)).ToString();
        }

        static readonly Regex PostAddress = new Regex(
            @"^https?://[^/?#]+/(@[^/?#]+/\d+|users/[^/?#]+/statuses/\d+|notice/[A-Za-z0-9]+|objects/[0-9a-fA-F-]+|notes/[a-z0-9]+|[^/?#]+/status/\d+)/?$",
            RegexOptions.IgnoreCase);
        static readonly Regex Anchor = new Regex(@"<a\s[^>]*>.*?</a>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        static readonly Regex Href = new Regex(@"href\s*=\s*[""']([^""']+)[""']", RegexOptions.IgnoreCase);

        /// <summary>The address of another post that this post links to (the old way of quoting), or null.</summary>
        public static string LinkedAddress(Status post)
        {
            if (post == null || string.IsNullOrEmpty(post.Content)) return null;
            if (post.Quote != null && post.Quote.QuotedStatus != null) return null;
            foreach (Match a in Anchor.Matches(post.Content))
            {
                if (Regex.IsMatch(a.Value, @"class\s*=\s*[""'][^""']*(mention|hashtag)", RegexOptions.IgnoreCase)) continue;
                var h = Href.Match(a.Value);
                if (!h.Success) continue;
                var url = WebUtility.HtmlDecode(h.Groups[1].Value);
                if (PostAddress.IsMatch(url) && url != post.Url) return url;
            }
            return null;
        }

        /// <summary>The words of a post. Once the post it links to is known, the web address and a lone "RE:" are left out.</summary>
        static string Words(Status post)
        {
            var html = post.Content;
            if (post.Linked != null)
            {
                var address = LinkedAddress(post);
                if (address != null)
                    html = Anchor.Replace(html, m => { var h = Href.Match(m.Value); return h.Success && WebUtility.HtmlDecode(h.Groups[1].Value) == address ? "" : m.Value; });
            }
            var text = FromHtml(html);
            if (post.Linked != null) text = Regex.Replace(text, @"(^|\s)RE:?[ \t]*(?=\n|$)", "$1").Trim();
            return text;
        }

        static Status QuoteOf(Status post)
        {
            return post.Quote != null && post.Quote.QuotedStatus != null ? post.Quote.QuotedStatus : post.Linked;
        }

        static string QuotedWho(Status post)
        {
            var q = QuoteOf(post);
            return q == null || q.Account == null ? "" : OneLine(q.Account.Name);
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
                var text = OneLine(Words(post));
                var media = Attachments(post);
                b.Append(text);
                if (media.Length > 0) b.Append(text.Length > 0 ? " " : "").Append(media);
                var poll = PollLine(post.Poll, nowUtc);
                if (poll.Length > 0) b.Append(" ").Append(poll);
                var quoted = QuotedWho(post);
                if (quoted.Length > 0) b.Append(" ").Append(S.Quoting(quoted)).Append(".");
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
            var text = Words(post);
            if (text.Length > 0) b.Append(text).Append("\n");
            var media = Attachments(post);
            if (media.Length > 0) b.Append(media).Append("\n");
            var quote = QuoteOf(post);
            if (quote != null && QuotedWho(post).Length > 0)
            {
                var said = OneLine(FromHtml(quote.Content));
                b.Append(S.Quoting(QuotedWho(post))).Append(": ").Append(said).Append("\n");
            }
            var poll = PollLines(post.Poll, nowUtc);
            if (poll.Length > 0) b.Append(poll).Append("\n");
            b.Append(When(post.CreatedAt, nowUtc, style));
            var app = From(post, showApp);
            if (app.Length > 0) b.Append("\nPosted from ").Append(app);
            return b.ToString().TrimEnd().Replace("\n", "\r\n");
        }
    }
}
