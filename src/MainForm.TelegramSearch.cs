// Bark Park - searching Telegram: messages in all chats or one, and finding people and groups.
// Results are buffers on the Telegram side: "tgsearch:<chat key or *>:<words>" and "tgfind:<words>".

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BarkPark
{
    partial class MainForm
    {
        static bool IsTgSearch(Timeline b) { return b != null && (b.Kind == "tgsearch" || b.Kind == "tgfind"); }

        /// <summary>Control+F in Telegram.</summary>
        void TgSearch()
        {
            if (Connected() == null) return;
            var chat = HereChat();
            bool inChat = _current != null && _current.Kind == "tg";
            TgSearchDialog.Where kind;
            string words;
            using (var d = new TgSearchDialog(chat == null ? null : TgText.Name(chat.Title), inChat))
            {
                if (d.ShowDialog(DialogOwner) != DialogResult.OK || d.Words.Length == 0) return;
                kind = d.Kind;
                words = d.Words;
            }
            if (kind == TgSearchDialog.Where.People) OpenTgSearch("tgfind:" + words, S.TgFindBuffer(words));
            else if (kind == TgSearchDialog.Where.ThisChat && chat != null)
                OpenTgSearch("tgsearch:" + chat.Key + ":" + words, S.TgSearchBuffer(words, TgText.Name(chat.Title)));
            else OpenTgSearch("tgsearch:*:" + words, S.TgSearchBuffer(words, null));
        }

        async void OpenTgSearch(string key, string title)
        {
            var b = _buffers.FirstOrDefault(x => x.Key == key);
            if (b == null)
            {
                b = new Timeline(key, title);
                _buffers.Add(b);
                Sounds.Play("open");
            }
            Switch(b, true);
            _list.Focus();
            await FetchTgSearch(b, false);
        }

        /// <summary>Searches again. The results replace what was there.</summary>
        async Task<List<Item>> FetchTgSearch(Timeline b, bool quiet)
        {
            var nothing = new List<Item>();
            var tg = _tg;
            if (tg == null) { if (!quiet) Speech.Say(Storage.LoadTelegram() == null ? S.TgNotSignedIn : S.TgNotConnected); return nothing; }
            if (b.Busy) { if (!quiet) Speech.Say(S.Busy); return nothing; }
            b.Busy = true;
            try
            {
                if (!quiet) Speech.Say(S.TgSearching);
                List<Item> items;
                if (b.Kind == "tgfind") items = (await tg.SearchPeople(b.Argument)).Select(Item.Of).ToList();
                else
                {
                    int colon = b.Argument.IndexOf(':');
                    var where = b.Argument.Substring(0, colon);
                    var found = await tg.SearchMessages(where == "*" ? null : where, b.Argument.Substring(colon + 1));
                    foreach (var m in found) m.ShowChat = where == "*";
                    // The same message number can be in two chats, so each row is told apart by its chat too.
                    items = found.Select(m => new Item { Id = m.ChatKey + "/" + m.Id, Message = m }).ToList();
                }
                if (tg != _tg || !_buffers.Contains(b)) return nothing;
                b.All.Clear();
                b.All.AddRange(items);
                b.Loaded = true;
                if (b == _current) { b.Place = null; ShowList(false); }
                if (!quiet) Speech.Say(items.Count == 0 ? S.TgFoundNothing : S.Loaded(items.Count));
                return items;
            }
            catch (Exception ex)
            {
                if (!quiet) { Sounds.Play("error"); Speech.Say(S.TgFailed + TelegramService.Explain(ex)); }
                return nothing;
            }
            finally { b.Busy = false; }
        }

        /// <summary>Enter on a search result: opens the chat, at the message if it was a message.</summary>
        void OpenTgResult(Item item)
        {
            if (item.Chat != null) { OpenFound(item.Chat); return; }
            var m = item.Message;
            TgChat chat;
            if (!_tgChats.TryGetValue(m.ChatKey, out chat))
                _tgChats[m.ChatKey] = chat = new TgChat { Key = m.ChatKey, Title = m.ChatTitle ?? m.Sender, IsGroup = !m.ChatKey.StartsWith("u") };
            var tg = Connected();
            if (tg != null) GoToMessage(tg, chat, m);
        }

        /// <summary>A person or group from "find people": opens the chat, joining a public group first if you say so.</summary>
        async void OpenFound(TgChat chat)
        {
            if (chat.CanJoin)
            {
                var tg = Connected();
                if (tg == null) return;
                if (MessageBox.Show(this, S.TgJoinQuestion(TgText.Name(chat.Title)), S.AppName, MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question, MessageBoxDefaultButton.Button1) != DialogResult.Yes) return;
                bool joined = false;
                await TgDo(async () => { await tg.Join(chat.Key); joined = true; });
                if (!joined || tg != _tg) return;
                chat.CanJoin = false;
                Speech.Say(S.TgJoined(TgText.Name(chat.Title)));
            }
            TgChat known;
            if (!_tgChats.TryGetValue(chat.Key, out known)) _tgChats[chat.Key] = known = chat;
            OpenChat(known);
        }

        /// <summary>Opens a chat and goes to one message in it, fetching older messages if it's further back.</summary>
        async void GoToMessage(TelegramService tg, TgChat chat, TgMessage wanted)
        {
            OpenChat(chat);
            var buffer = _buffers.FirstOrDefault(b => b.Key == "tg:" + chat.Key);
            if (buffer == null) return;
            // Opening a chat for the first time fetches it: wait for that.
            for (int i = 0; i < 100 && (buffer.Busy || !buffer.Loaded); i++) await Task.Delay(100);
            await TgDo(async () => await OlderUntil(tg, buffer, wanted.Id));
            if (buffer != _current) return;
            var row = buffer.All.FirstOrDefault(i => i.Message.Id == wanted.Id);
            var now = DateTime.UtcNow;
            if (row == null || !View(buffer).Contains(row))
            {
                MessageBox.Show(this, S.TgPinTooOld + "\r\n\r\n" + TgText.Full(wanted, now, (TimeStyle)_settings.Times), S.AppName);
                return;
            }
            buffer.Place = row;
            ShowList(false);
            _list.Focus();
        }
    }
}
