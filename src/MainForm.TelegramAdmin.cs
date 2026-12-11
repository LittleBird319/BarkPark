// Bark Park - Telegram in the main window, third part: reporting spam and abuse, and the topics of groups.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using TL;

namespace BarkPark
{
    partial class MainForm
    {
        // ---- reporting ----

        static readonly string[] ReasonNames =
        {
            "Spam", "Violence", "Child abuse", "Pornography", "Illegal drugs", "Personal details shared without permission",
            "A fake account", "Copyright", "Something else",
        };
        static readonly ReportReason[] Reasons =
        {
            ReportReason.Spam, ReportReason.Violence, ReportReason.ChildAbuse, ReportReason.Pornography, ReportReason.IllegalDrugs,
            ReportReason.PersonalDetails, ReportReason.Fake, ReportReason.Copyright, ReportReason.Other,
        };

        /// <summary>Report spam or abuse: the message you are on, the person who wrote it, or the whole chat.</summary>
        async void TgReport()
        {
            var tg = Connected();
            if (tg == null) return;
            var item = Selected;
            var m = item == null ? null : item.Message;
            var chat = HereChat();
            if (chat == null && m == null) { Speech.Say(S.TgPickChat); return; }
            string chatKey = chat != null ? chat.Key : m.ChatKey;
            string chatName = chat != null ? TgText.Name(chat.Title) : TgText.Name(m.ChatTitle);
            bool mineOrNone = m == null || m.Mine || m.Sponsored;
            bool fromPerson = !mineOrNone && m.SenderKey != null && m.SenderKey.StartsWith("u") && !tg.IsMe(m.SenderKey);
            var words = new List<string>();
            var acts = new List<Func<Task>>();
            if (!mineOrNone)
            {
                words.Add("Report this message");
                acts.Add(() => ReportMessageFlow(tg, chatKey, m));
            }
            if (fromPerson && chat != null && chat.IsGroup && tg.IsSupergroup(chatKey))
            {
                var who = TgText.Name(m.Sender);
                words.Add("Report " + who + " as a spammer in this group, then ban them and delete what they wrote");
                acts.Add(() => ReportSpammerFlow(tg, chatKey, m));
            }
            if (fromPerson)
            {
                var who = TgText.Name(m.Sender);
                words.Add("Report " + who + " (the person)");
                acts.Add(() => ReportChatFlow(tg, m.SenderKey, who));
            }
            if (chat != null && !tg.IsMe(chatKey))
            {
                words.Add("Report " + (chat.IsGroup ? "the group or channel " : "the person ") + chatName);
                acts.Add(() => ReportChatFlow(tg, chatKey, chatName));
            }
            if (words.Count == 0) { Speech.Say("There is nothing here to report."); return; }
            int pick = words.Count == 1 ? 0 : TgPickDialog.Choose(DialogOwner, "Report", "What do you want to report?", words);
            if (pick < 0) return;
            await TgDo(async () => await acts[pick]());
        }

        async Task ReportMessageFlow(TelegramService tg, string chatKey, TgMessage m)
        {
            string option = "", comment = "";
            // Telegram asks a few questions, each depending on the last answer.
            for (int guard = 0; guard < 8; guard++)
            {
                var step = await tg.ReportMessages(chatKey, new[] { m.Id }, option, comment);
                if (step.Done) { Sounds.Play("dismiss"); Speech.Say("Reported. Thank you."); return; }
                if (step.AddComment)
                {
                    var said = Ask.Words(DialogOwner, "Report", step.CommentOptional ? "Anything to add? (you can leave this empty)" : "Tell Telegram what is wrong:");
                    if (said == null) return;
                    if (said.Length == 0 && !step.CommentOptional) return;
                    option = step.Option; comment = said;
                    continue;
                }
                int pick = TgPickDialog.Choose(DialogOwner, "Report", step.Title ?? "Why are you reporting it?", step.Options.Select(o => o.Key).ToList());
                if (pick < 0) return;
                option = step.Options[pick].Value;
                comment = "";
            }
        }

        async Task ReportChatFlow(TelegramService tg, string key, string name)
        {
            int pick = TgPickDialog.Choose(DialogOwner, "Report " + name, "Why are you reporting " + name + "?", ReasonNames);
            if (pick < 0) return;
            string comment = "";
            if (Reasons[pick] == ReportReason.Other)
            {
                comment = Ask.Words(DialogOwner, "Report " + name, "Tell Telegram what is wrong:");
                if (string.IsNullOrEmpty(comment)) return;
            }
            await tg.ReportChat(key, Reasons[pick], comment);
            Sounds.Play("dismiss");
            Speech.Say("Reported. Thank you.");
        }

        async Task ReportSpammerFlow(TelegramService tg, string chatKey, TgMessage m)
        {
            var who = TgText.Name(m.Sender);
            if (!Yes("Report " + who + " as a spammer, ban them from this group and delete everything they wrote here?")) return;
            await tg.ReportSpammer(chatKey, m.SenderKey, new[] { m.Id });
            string said = who + " is reported as a spammer.";
            try { await tg.Ban(chatKey, m.SenderKey, true); said += " Banned."; }
            catch (Exception ex) { said += " Not banned: " + TelegramService.Explain(ex); }
            try { await tg.DeleteAllFrom(chatKey, m.SenderKey); said += " Everything they wrote is deleted."; }
            catch (Exception ex) { said += " Their messages stay: " + TelegramService.Explain(ex); }
            Sounds.Play("dismiss");
            Speech.Say(said);
        }

        // ---- topics ----

        /// <summary>The topics of a group that has them: open one as a buffer of its own.</summary>
        async void TgTopics()
        {
            var tg = Connected();
            if (tg == null) return;
            var chat = HereChat();
            if (chat == null || !chat.IsGroup) { Speech.Say(S.TgNotGroup); return; }
            if (!tg.IsForum(chat.Key)) { Speech.Say("This group has no topics. An admin of a large group can turn them on, in Group members and settings."); return; }
            TgTopic open = null;
            await TgDo(async () =>
            {
                var topics = await tg.Topics(chat.Key);
                using (var d = new TgTopicsDialog(tg, chat.Key, TgText.Name(chat.Title), topics))
                {
                    if (d.ShowDialog(DialogOwner) == DialogResult.OK) open = d.Opened;
                }
            });
            if (open != null) OpenTopic(chat, open);
        }

        async void OpenTopic(TgChat chat, TgTopic topic)
        {
            var key = "tg:" + chat.Key + "#" + topic.Id;
            var b = _buffers.FirstOrDefault(x => x.Key == key);
            if (b == null)
            {
                b = new Timeline(key, topic.Title + " - " + chat.Title);
                _buffers.Add(b);
                RememberBuffers();
                Sounds.Play("open");
            }
            Switch(b, true);
            _list.Focus();
            if (!b.Loaded) await FetchTelegram(b, false);
        }
    }
}
