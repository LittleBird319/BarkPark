// Bark Park - Telegram replies, muting, polls and voice messages in the main window.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BarkPark
{
    partial class MainForm
    {
        // ---- replies ----

        /// <summary>Ctrl+T: goes to the message the selected reply answers.</summary>
        async void TgGoToReply()
        {
            var tg = Connected();
            if (tg == null) return;
            var m = ChosenMessage();
            if (m == null) return;
            if (m.ReplyToId == 0) { Speech.Say(S.TgNotAReply); return; }
            TgChat chat;
            if (!_tgChats.TryGetValue(m.ChatKey, out chat)) chat = new TgChat { Key = m.ChatKey, Title = m.ChatTitle, IsGroup = !m.ChatKey.StartsWith("u") };
            TgMessage original = null;
            bool asked = false;
            await TgDo(async () => { original = await tg.Original(m.ChatKey, m.ReplyToId); asked = true; });
            if (!asked || tg != _tg) return;
            if (original == null) { Speech.Say(S.TgReplyGone); return; }
            GoToMessage(tg, chat, original);
        }

        // ---- muting ----

        /// <summary>
        /// Ctrl+Shift+M: mutes the chat for a while or for good, or unmutes it. The first choice changes nothing.
        /// A muted chat makes no sound, except when someone mentions or replies to you.
        /// </summary>
        async void TgMute()
        {
            var tg = Connected();
            if (tg == null) return;
            var chat = HereChat();
            if (chat == null) { Speech.Say(S.TgPickChat); return; }
            if (chat.CanJoin) { Speech.Say(S.TgNotInChat); return; }
            var name = TgText.Name(chat.Title);
            var now = DateTime.UtcNow;
            DateTime? until;
            if (chat.Muted)
            {
                int at = Ask.Choose(this, S.TgMutedQuestion(name, MuteWords(chat.MutedUntil, now)), new[] { S.TgKeepMuted, S.TgUnmute });
                if (at != 1) return;
                until = null;
            }
            else
            {
                var times = new DateTime?[] { null, now.AddHours(1), now.AddHours(8), now.AddDays(2), TelegramService.Forever };
                int at = Ask.Choose(this, S.TgMuteQuestion(name), new[] { S.TgDontMute, S.TgMuteHour, S.TgMuteEight, S.TgMuteTwoDays, S.TgMuteForGood });
                if (at <= 0) return;
                until = times[at];
            }
            bool done = false;
            await TgDo(async () => { await tg.Mute(chat.Key, until); done = true; });
            if (!done || tg != _tg) return;
            TgMuteChanged(chat.Key, until);
            Speech.Say(until == null ? S.TgUnmuted(name) : S.TgMutedNow(name, MuteWords(until, now)));
        }

        /// <summary>"for 8 hours", "until you unmute it", or "" when not known.</summary>
        static string MuteWords(DateTime? until, DateTime nowUtc)
        {
            if (until == null) return "";
            if (until.Value.Year >= 2030) return S.TgUntilUnmuted;
            var left = until.Value.ToUniversalTime() - nowUtc;
            if (left.TotalMinutes < 60) return S.TgMutedFor(S.Count(Math.Max(1, (int)Math.Ceiling(left.TotalMinutes)), "minute", "minutes"));
            if (left.TotalHours < 48) return S.TgMutedFor(S.Count((int)Math.Round(left.TotalHours), "hour", "hours"));
            return S.TgMutedFor(S.Count((int)Math.Round(left.TotalDays), "day", "days"));
        }

        void TgMuteChanged(string key, DateTime? until)
        {
            TgChat chat;
            if (key == null || !_tgChats.TryGetValue(key, out chat)) return;
            chat.Muted = until != null;
            chat.MutedUntil = until;
            if (_current != null && _current.Key == "telegram") RedrawInPlace();
        }

        /// <summary>A mute for a while ends by itself.</summary>
        void EndMutes()
        {
            var now = DateTime.UtcNow;
            foreach (var chat in _tgChats.Values.Where(c => c.Muted && c.MutedUntil != null && c.MutedUntil.Value.ToUniversalTime() <= now).ToList())
                TgMuteChanged(chat.Key, null);
        }

        // ---- polls ----

        /// <summary>
        /// Ctrl+V: votes in the selected poll, or shows its results in a text box once you've voted or it's closed.
        /// The poll is fetched again first, so the numbers are current.
        /// </summary>
        async void TgVote()
        {
            var tg = Connected();
            if (tg == null) return;
            var m = ChosenMessage();
            if (m == null) return;
            if (m.Poll == null) { Speech.Say(S.NoPollHere); return; }
            TgMessage now = null;
            await TgDo(async () => { now = (await tg.Messages(m.ChatKey, new[] { m.Id })).FirstOrDefault(); });
            if (tg != _tg) return;
            if (now != null && now.Poll != null) { TgEdited(now); m = now; }
            if (m.Poll.Expired || m.Poll.Voted == true)
            {
                TextViewDialog.View(this, S.ResultsTitle, TgText.PollResults(m, DateTime.UtcNow));
                return;
            }
            List<int> choices;
            using (var d = new VoteDialog(m.Poll, Emoji.Clean(m.PollQuestion ?? "")))
            {
                if (d.ShowDialog(DialogOwner) != DialogResult.OK) return;
                choices = d.Choices;
            }
            var options = choices.Where(i => m.PollOptions != null && i < m.PollOptions.Length).Select(i => m.PollOptions[i]).ToArray();
            TgMessage voted = null;
            bool done = false;
            await TgDo(async () => { voted = await tg.Vote(m.ChatKey, m.Id, options); done = true; });
            if (!done || tg != _tg) return;
            if (voted != null) TgEdited(voted);
            Sounds.Play("tgsent");
            Speech.Say(S.Voted + (voted != null && voted.Poll != null ? " " + PostText.PollLine(voted.Poll, DateTime.UtcNow) : ""));
        }

        // ---- voice messages ----

        /// <summary>
        /// Ctrl+Shift+R: records a voice message for the chat you're in, or the one selected in the chat list.
        /// Inside a chat, with a message selected, you can choose to send it as a reply.
        /// </summary>
        void TgRecordVoice()
        {
            var tg = Connected();
            if (tg == null) return;
            var chat = HereChat();
            if (chat == null) { Speech.Say(S.TgPickChat); return; }
            if (chat.CanJoin) { Speech.Say(S.TgNotInChat); return; }
            var item = Selected;
            var to = item != null && item.Message != null && !item.Message.Sponsored ? item.Message : null;
            var key = chat.Key;
            if (chat.CantPost) { Speech.Say(S.TgCantPost); return; }
            using (var d = new VoiceDialog(S.TgVoiceTitle(TgText.Name(chat.Title)), to == null ? null : (to.Mine ? S.TgYou : TgText.Name(to.Sender)),
                async (ogg, seconds, reply) =>
                {
                    var sent = await tg.SendVoice(key, ogg, seconds, reply && to != null ? to.Id : 0);
                    if (tg == _tg) Arrived(sent);
                }))
                if (d.ShowDialog(DialogOwner) != DialogResult.OK) return;
            Sounds.Play("tgsent");
            Speech.Say(S.TgSent);
        }
    }
}
