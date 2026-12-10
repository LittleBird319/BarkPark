// Bark Park - Telegram: the first unread message, who someone is, and the sponsored messages in channels.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BarkPark
{
    partial class MainForm
    {
        // ---- the first unread message ----

        /// <summary>
        /// Ctrl+U: goes to the first message that was unread when you came to this chat, fetching older messages
        /// if it's further back than those shown.
        /// </summary>
        async void TgFirstUnread()
        {
            var b = _current;
            if (b == null || b.Kind != "tg") { Speech.Say(S.TgNoUnreadHere); return; }
            var tg = Connected();
            if (tg == null) return;
            if (b.UnreadCount == 0) { Speech.Say(S.TgNoUnreadHere); return; }
            int count = b.UnreadCount;
            Func<Item> first = () =>
            {
                var theirs = b.All.Where(i => i.Message != null && !i.Message.Mine && !i.Message.Sponsored).OrderBy(i => i.Message.Id).ToList();
                if (b.UnreadAfter > 0) return theirs.FirstOrDefault(i => i.Message.Id > b.UnreadAfter);
                // Telegram didn't say where reading stopped: the last messages from others, as many as were unread.
                return theirs.Count >= count ? theirs[theirs.Count - count] : null;
            };
            bool needOlder = b.UnreadAfter > 0
                ? b.All.Where(i => i.Message != null && !i.Message.Sponsored).Select(i => i.Message.Id).DefaultIfEmpty(0).Min() > b.UnreadAfter + 1
                : first() == null;
            if (needOlder)
            {
                Speech.Say(S.TgUnreadNotLoaded);
                await TgDo(async () =>
                {
                    if (b.UnreadAfter > 0) await OlderUntil(tg, b, b.UnreadAfter + 1);
                    else for (int page = 0; page < 10 && first() == null; page++)
                        {
                            var older = await tg.History(b.Argument, b.All.Min(i => i.Message.Id));
                            if (tg != _tg || b.AddMessages(older.Select(Item.Of)).Count == 0) break;
                        }
                });
                if (b != _current) return;
            }
            var row = first();
            if (row == null || !View(b).Contains(row)) { Speech.Say(S.TgNoUnreadHere); return; }
            Speech.Say(S.TgFirstUnread(count));
            b.Place = row;
            ShowList(false);
            _list.Focus();
        }

        // ---- about a person ----

        /// <summary>
        /// Ctrl+I in Telegram: what Telegram lets you see about the person who wrote the selected message, or the
        /// person a one-to-one chat is with: username, when they were last online, their bio and birthday.
        /// </summary>
        async void TgAbout()
        {
            var tg = Connected();
            if (tg == null) return;
            var item = Selected;
            var m = item == null ? null : item.Message;
            string key = null;
            if (m != null && !m.Sponsored && m.SenderKey != null && m.SenderKey.StartsWith("u")) key = m.SenderKey;
            else
            {
                var chat = item != null && item.Chat != null ? item.Chat : HereChat();
                if (chat != null && chat.Key.StartsWith("u")) key = chat.Key;
            }
            if (key == null) { Speech.Say(S.TgAboutWhom); return; }
            string about = null;
            await TgDo(async () => about = await tg.About(key));
            if (about == null || tg != _tg) return;
            var name = about.Split(new[] { "\r\n" }, StringSplitOptions.None)[0];
            TextViewDialog.View(this, S.TgAboutTitle(name), about);
        }

        // ---- channels' sponsored messages ----

        /// <summary>
        /// Telegram requires apps that show channels to show its sponsored messages in them. They go after the
        /// newest post, say "Sponsored" first, and are fetched again each time the channel is.
        /// </summary>
        async Task TgAddSponsored(TelegramService tg, Timeline b)
        {
            TgChat chat;
            if (b.Kind != "tg" || !_tgChats.TryGetValue(b.Argument, out chat) || !chat.IsChannel) return;
            List<TgMessage> ads;
            try { ads = await tg.Sponsored(b.Argument); }
            catch (Exception) { return; }   // the channel's own posts are still shown
            if (tg != _tg || !_buffers.Contains(b)) return;
            b.All.RemoveAll(i => i.Message != null && i.Message.Sponsored);
            if (ads.Count > 0) b.AddMessages(ads.Select(Item.Of));
        }

        /// <summary>Sponsored messages you've been shown, told to Telegram once each.</summary>
        readonly HashSet<string> _adsSeen = new HashSet<string>();

        /// <summary>Telegram is told when a sponsored message is shown: here, when you arrow onto it.</summary>
        async void TgSponsoredShown(TgMessage m)
        {
            var tg = _tg;
            if (tg == null || m.SponsorId == null || !_adsSeen.Add(Convert.ToBase64String(m.SponsorId))) return;
            try { await tg.SponsoredSeen(m.SponsorId); } catch (Exception) { }
        }

        /// <summary>Enter on a sponsored message: asks, then opens where it leads in your browser.</summary>
        async void TgOpenSponsored(TgMessage m)
        {
            Uri u;
            if (!Uri.TryCreate(m.SponsorUrl, UriKind.Absolute, out u) || (u.Scheme != "https" && u.Scheme != "http"))
            {
                // Nothing to open: read it in full instead.
                _full.Focus();
                return;
            }
            if (MessageBox.Show(this, S.TgSponsorQuestion(u.AbsoluteUri), S.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            try { Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true }); }
            catch (Exception ex) { Sounds.Play("error"); Speech.Say(ex.Message); return; }
            var tg = _tg;
            if (tg != null && m.SponsorId != null) { try { await tg.SponsoredOpened(m.SponsorId); } catch (Exception) { } }
        }
    }
}
