// Bark Park - Telegram in the main window, second part: media, pins, groups and blocking.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BarkPark
{
    partial class MainForm
    {
        bool _tgActing;

        /// <summary>The sound for landing on a Telegram message: one for voice messages, one for any other media. Null for plain text.</summary>
        static string MessageSound(TgMessage m)
        {
            return m.Kind == null ? null : m.Kind == "voice" ? "voice" : "tgmedia";
        }

        /// <summary>The sound for a Telegram message arriving: private chat, group, or you're mentioned in a group.</summary>
        static string ArrivalSound(TgMessage m, TgChat chat)
        {
            if (!chat.IsGroup) return "tgmessage";
            return m.MentionsMe ? "tgmention" : "tggroup";
        }

        TelegramService Connected()
        {
            if (_tg == null) Speech.Say(Storage.LoadTelegram() == null ? S.TgNotSignedIn : S.TgNotConnected);
            return _tg;
        }

        /// <summary>The chat you're in, or the one selected in the chat list.</summary>
        TgChat HereChat()
        {
            var item = Selected;
            var key = TgChatKeyHere(item);
            TgChat chat;
            if (key != null && _tgChats.TryGetValue(key, out chat)) return chat;
            // A person or group found by searching, not in your chats yet.
            return item != null && item.Chat != null && item.Chat.Key == key ? item.Chat : null;
        }

        /// <summary>The chat you're in; or the chat of the selected row in the chat list or search results.</summary>
        string TgChatKeyHere(Item item)
        {
            if (_current != null && _current.Kind == "tg") return _current.Argument;
            if (item == null) return null;
            if (item.Chat != null) return item.Chat.Key;
            return IsTgSearch(_current) && item.Message != null ? item.Message.ChatKey : null;
        }

        async Task TgDo(Func<Task> act)
        {
            if (_tgActing) { Speech.Say(S.Busy); return; }
            _tgActing = true;
            try { await act(); }
            catch (Exception ex) { Sounds.Play("error"); Speech.Say(S.TgFailed + TelegramService.Explain(ex)); }
            finally { _tgActing = false; }
        }

        bool Yes(string question)
        {
            return MessageBox.Show(Form.ActiveForm ?? this, question, S.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        // ---- media ----

        async void TgPlay()
        {
            var tg = Connected();
            if (tg == null) return;
            var item = Selected;
            var m = item == null ? null : item.Message ?? (item.Chat == null ? null : item.Chat.Last);
            if (m == null || m.File == null || m.Kind == null) { Speech.Say(S.TgNothingToPlay); return; }
            if (m.Kind == "file") { await TgSaveFile(tg, m); return; }
            var type = m.Kind == "picture" ? "image" : m.Kind == "voice" ? "audio" : m.Kind;
            var media = new Media { Id = m.ChatKey + "-" + m.Id, Type = type, Description = TgText.Body(m) };
            bool told = false;
            var key = m.ChatKey + "/" + m.Id;
            bool voice = m.Kind == "voice";
            try
            {
                using (var d = new MediaDialog(new List<Media> { media }, async (x, folder) =>
                {
                    string path;
                    if (_playable.TryGetValue(key, out path) && File.Exists(path)) return path;
                    Directory.CreateDirectory(_playFolder);
                    path = Path.Combine(_playFolder, TgFileName(m));
                    var part = path + ".part";
                    await tg.Download(m, part);
                    if (File.Exists(path)) File.Delete(path);
                    File.Move(part, path);
                    _playable[key] = path;
                    return path;
                }, true, async () =>
                {
                    // Playing a voice or video message marks it as heard, as in Telegram's own apps.
                    if (told || m.Mine || (m.Kind != "voice" && m.Kind != "video")) return;
                    told = true;
                    try { await tg.MarkListened(m); } catch (Exception) { }
                }, voice ? VoiceSpeed : 100, voice ? RememberVoiceSpeed : (Action<int>)null))
                {
                    _player = d;
                    d.ShowDialog(DialogOwner);
                }
            }
            catch (Exception ex) { Failed(ex); }
            finally { _player = null; }
        }

        /// <summary>Other files are only saved, never opened for you.</summary>
        async Task TgSaveFile(TelegramService tg, TgMessage m)
        {
            var name = MediaFiles.SafeName(m.FileName);
            if (!Yes(S.TgSaveFile(name, S.TgSize(m.Size)))) return;
            await TgDo(async () =>
            {
                var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                Directory.CreateDirectory(folder);
                var path = Path.Combine(folder, name);
                for (int n = 2; File.Exists(path); n++)
                    path = Path.Combine(folder, Path.GetFileNameWithoutExtension(name) + " " + n + Path.GetExtension(name));
                Speech.Say(S.MediaGetting);
                var part = path + ".part";
                try
                {
                    await tg.Download(m, part);
                    File.Move(part, path);
                }
                finally { if (File.Exists(part)) File.Delete(part); }
                // Marked as from the internet, so Windows warns before running it.
                try { File.WriteAllText(path + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n"); } catch (Exception) { }
                Sounds.Play("update");
                Speech.Say(S.TgFileSaved(Path.GetFileName(path)));
            });
        }

        // ---- pins ----

        async void TgPin()
        {
            var tg = Connected();
            if (tg == null) return;
            var m = ChosenMessage();
            if (m == null) return;
            bool unpin = m.Pinned, quiet = false, onlyMe = false;
            if (!unpin)
            {
                bool person = m.ChatKey.StartsWith("u");
                int choice = Ask.Choose(this, S.TgPinTitle, person ? S.TgPinPerson : S.TgPinGroup);
                if (choice < 0) return;
                if (person) onlyMe = choice == 1; else quiet = choice == 1;
            }
            await TgDo(async () =>
            {
                await tg.Pin(m.ChatKey, m.Id, unpin, quiet, onlyMe);
                TgPinsChanged(m.ChatKey, new[] { m.Id }, !unpin);
                Speech.Say(unpin ? S.TgNowUnpinned : S.TgNowPinned);
            });
        }

        void TgPinsChanged(string chat, int[] ids, bool pinned)
        {
            bool shown = false;
            foreach (var b in _buffers.Where(x => x.Key == "tg:" + chat))
                foreach (var i in b.All.Where(i => ids.Contains(i.Message.Id)))
                {
                    shown |= b == _current && i.Message.Pinned != pinned;
                    i.Message.Pinned = pinned;
                }
            if (shown) Redraw();
        }

        async void TgShowPinned()
        {
            var tg = Connected();
            if (tg == null) return;
            var chat = HereChat();
            if (chat == null) { Speech.Say(S.TgPickChat); return; }
            List<TgMessage> pinned = null;
            await TgDo(async () => pinned = await tg.Pinned(chat.Key));
            if (pinned == null) return;
            if (pinned.Count == 0) { Speech.Say(S.TgNoPinned); return; }
            var now = DateTime.UtcNow;
            int at = Ask.Choose(this, S.TgPinnedTitle, pinned.Select(m => TgText.Line(m, now, (TimeStyle)_settings.Times)).ToList());
            if (at < 0) return;
            GoToMessage(tg, chat, pinned[at]);
        }

        /// <summary>Gets older messages, a few pages at most, until this one is there.</summary>
        async Task OlderUntil(TelegramService tg, Timeline b, int id)
        {
            for (int page = 0; page < 10 && b.All.Count > 0 && b.All.Min(i => i.Message.Id) > id; page++)
            {
                var older = await HistoryOf(tg, b, b.All.Min(i => i.Message.Id));
                if (tg != _tg || b.AddMessages(older.Select(Item.Of)).Count == 0) break;
            }
        }

        // ---- groups ----

        async void TgNewGroup()
        {
            var tg = Connected();
            if (tg == null) return;
            await TgDo(async () =>
            {
                var people = await tg.People();
                if (people.Count == 0) { Speech.Say(S.TgNoContacts); return; }
                string name;
                List<string> chosen;
                using (var d = new TgNewGroupDialog(people))
                {
                    if (d.ShowDialog(DialogOwner) != DialogResult.OK) return;
                    name = d.GroupName;
                    chosen = d.People;
                }
                var made = await tg.CreateGroup(name, chosen);
                var chat = new TgChat { Key = made.Item1, Title = name, IsGroup = true };
                _tgChats[chat.Key] = chat;
                var list = _buffers.FirstOrDefault(b => b.Key == "telegram");
                if (list != null) list.MoveChatToTop(chat);
                Sounds.Play("tgsent");
                var words = S.TgGroupMade(TgText.Name(name));
                // A box, so it isn't talked over while the new group opens.
                if (made.Item2.Count > 0) MessageBox.Show(this, S.TgNotAdded(string.Join(", ", made.Item2.Select(TgText.Name))), S.AppName);
                OpenChat(chat);
                Speech.Say(words);
            });
        }

        async void TgGroup()
        {
            var tg = Connected();
            if (tg == null) return;
            var chat = HereChat();
            if (chat == null || !chat.IsGroup) { Speech.Say(S.TgNotGroup); return; }
            await TgDo(async () =>
            {
                var info = await tg.Members(chat.Key);
                bool left;
                string name;
                using (var d = new TgGroupDialog(tg, chat.Key, chat.Title, info, who => BlockPerson(tg, who.Key, who.Name)))
                {
                    d.ShowDialog(DialogOwner);
                    left = d.LeftGroup;
                    name = d.GroupName;
                }
                if (left)
                {
                    Forget(chat.Key);
                    Speech.Say(S.TgLeft(TgText.Name(chat.Title)));
                    return;
                }
                if (name == chat.Title) return;
                chat.Title = name;
                foreach (var b in _buffers.Where(x => x.Key == "tg:" + chat.Key)) b.Title = name;
                RememberBuffers();
                FillBufferList();
                Redraw();
            });
        }

        /// <summary>Takes a chat that is gone out of the chat list and closes its buffer.</summary>
        void Forget(string key)
        {
            _tgChats.Remove(key);
            var list = _buffers.FirstOrDefault(b => b.Key == "telegram");
            if (list != null) list.All.RemoveAll(i => i.Id == key);
            bool wasHere = _current != null && _current.Key == "tg:" + key;
            _buffers.RemoveAll(b => b.Key == "tg:" + key);
            if (wasHere)
            {
                _current = null;
                Switch(list ?? _buffers[0], false);
            }
            else
            {
                FillBufferList();
                RedrawInPlace();
            }
            RememberBuffers();
        }

        // ---- blocking ----

        async void TgToggleBlock()
        {
            var tg = Connected();
            if (tg == null) return;
            // The person who wrote the selected message, or the person the chat is with.
            var item = Selected;
            var m = item == null ? null : item.Message;
            string key = null, name = null;
            if (m != null && !m.Mine && m.SenderKey != null && m.SenderKey.StartsWith("u")) { key = m.SenderKey; name = m.Sender; }
            else
            {
                var chat = HereChat();
                if (chat != null && !chat.IsGroup) { key = chat.Key; name = chat.Title; }
            }
            if (key == null) { Speech.Say(S.TgChoosePerson); return; }
            await TgDo(async () => await BlockPerson(tg, key, name));
        }

        /// <summary>Blocks and deletes your chat with them, after asking. Someone already blocked can be unblocked.</summary>
        async Task BlockPerson(TelegramService tg, string key, string name)
        {
            var who = TgText.Name(name);
            // Never yourself: that would delete your Saved Messages.
            if (tg.IsMe(key)) { Speech.Say(S.TgNotYourself); return; }
            try
            {
                if (await tg.IsBlocked(key))
                {
                    if (!Yes(S.TgUnblockQuestion(who))) return;
                    await tg.Unblock(key);
                    Speech.Say(S.TgUnblocked(who));
                    return;
                }
                if (!Yes(S.TgBlockQuestion(who))) return;
                await tg.Block(key);
            }
            catch (Exception ex) { Sounds.Play("error"); Speech.Say(S.TgFailed + TelegramService.Explain(ex)); return; }
            try { await tg.DeleteChat(key); }
            catch (Exception ex) { Sounds.Play("error"); Speech.Say(S.TgBlockedKeptChat(who) + TelegramService.Explain(ex)); return; }
            Forget(key);
            Sounds.Play("dismiss");
            Speech.Say(S.TgBlockedNow(who));
        }

        /// <summary>
        /// Delete in Telegram: deletes your chat with a person (without blocking), or leaves a group.
        /// Always asks first, naming the chat, with No as the default, since it can't be undone.
        /// </summary>
        async void TgDeleteChat()
        {
            var tg = Connected();
            if (tg == null) return;
            var chat = HereChat();
            if (chat == null) { Speech.Say(S.TgPickChat); return; }
            var name = TgText.Name(chat.Title);
            if (tg.IsMe(chat.Key)) { Speech.Say(S.TgKeepSaved); return; }
            if (chat.CanJoin) { Speech.Say(S.TgNotInChat); return; }
            if (!Yes(chat.IsGroup ? S.TgLeaveDeleteQuestion(name) : S.TgDeleteChatQuestion(name))) return;
            bool done = false;
            await TgDo(async () =>
            {
                if (chat.IsGroup) await tg.Leave(chat.Key);
                else await tg.DeleteChat(chat.Key);
                done = true;
            });
            if (!done || tg != _tg) return;
            Forget(chat.Key);
            Sounds.Play("dismiss");
            Speech.Say(chat.IsGroup ? S.TgLeft(name) : S.TgChatDeleted(name));
        }

        /// <summary>
        /// Shift+Delete in Telegram: deletes the selected message, after asking how. "Don't delete" is first,
        /// so pressing Enter straight away keeps it. Only what Telegram allows here is offered.
        /// </summary>
        async void TgDeleteMessage()
        {
            var tg = Connected();
            if (tg == null) return;
            var item = Selected;
            var m = item == null ? null : item.Message;
            if (m == null) { Speech.Say(S.TgChooseMessage); return; }
            if (m.Sponsored) { Speech.Say(S.TgNotAMessage); return; }
            var key = m.ChatKey;
            bool saved = tg.IsMe(key), large = key.StartsWith("s"), person = key.StartsWith("u");
            TgChat chat;
            var other = person && _tgChats.TryGetValue(key, out chat) ? TgText.Name(chat.Title) : TgText.Name(m.ChatTitle);
            // Each choice: its words, and whether it goes for everyone.
            var choices = new List<KeyValuePair<string, bool>>();
            if (saved) choices.Add(new KeyValuePair<string, bool>(S.TgDeleteIt, false));
            else if (person)
            {
                choices.Add(new KeyValuePair<string, bool>(S.TgDeleteForBoth(other), true));
                choices.Add(new KeyValuePair<string, bool>(S.TgDeleteForMe, false));
            }
            else if (large)
                choices.Add(new KeyValuePair<string, bool>(m.Mine ? S.TgDeleteForAll : S.TgDeleteForAllAdmin, true));
            else
            {
                choices.Add(new KeyValuePair<string, bool>(m.Mine ? S.TgDeleteForAll : S.TgDeleteForAllAdmin, true));
                choices.Add(new KeyValuePair<string, bool>(S.TgDeleteForMe, false));
            }
            var rows = new List<string> { S.TgDontDelete };
            rows.AddRange(choices.Select(c => c.Key));
            var said = TgText.Line(m, DateTime.UtcNow, (TimeStyle)_settings.Times);
            int at = Ask.Choose(this, S.TgDeleteMessageTitle(said.Length > 120 ? said.Substring(0, 120) + "..." : said), rows);
            if (at <= 0) return;
            bool everyone = choices[at - 1].Value;
            bool done = false;
            await TgDo(async () => { await tg.DeleteMessage(key, m.Id, everyone); done = true; });
            if (!done || tg != _tg) return;
            TgRemove(i => i.Message != null && i.Message.ChatKey == key && i.Message.Id == m.Id);
            Sounds.Play("dismiss");
            Speech.Say(S.TgMessageDeleted);
        }

        /// <summary>The selected Telegram message, or null after saying to choose one.</summary>
        TgMessage ChosenMessage()
        {
            var m = Selected == null ? null : Selected.Message;
            if (m == null) Speech.Say(S.TgChooseMessage);
            // Nothing can be done to an ad but read or open it.
            else if (m.Sponsored) { Speech.Say(S.TgNotAMessage); return null; }
            return m;
        }

        /// <summary>A message said briefly, for the title of a window about it.</summary>
        string Briefly(TgMessage m)
        {
            var said = TgText.Line(m, DateTime.UtcNow, (TimeStyle)_settings.Times);
            return said.Length > 120 ? said.Substring(0, 120) + "..." : said;
        }

        /// <summary>Ctrl+E: changes the words of a message you sent, or of the words under your picture or file.</summary>
        void TgEdit()
        {
            var tg = Connected();
            if (tg == null) return;
            var m = ChosenMessage();
            if (m == null) return;
            if (!m.Mine) { Speech.Say(S.TgOnlyYours); return; }
            bool edited = false;
            using (var d = new TgMessageDialog(S.TgEditTitle, async (words, file) =>
            {
                var now = await tg.Edit(m.ChatKey, m.Id, words);
                edited = true;
                if (tg != _tg) return;
                if (now != null) TgEdited(now);
                else TgChanged(m.ChatKey, m.Id, was => { var c = was.Copy(); c.Text = words; c.Edited = true; return c; });
            }, () => { }, m.Text, m.Media != null))
                d.ShowDialog(DialogOwner);
            if (!edited) return;
            Sounds.Play("tgsent");
            Speech.Say(S.TgEditedNow);
        }

        /// <summary>Ctrl+B: sends the selected message on to another chat. "Don't forward" comes first.</summary>
        async void TgForward()
        {
            var tg = Connected();
            if (tg == null) return;
            var m = ChosenMessage();
            if (m == null) return;
            // In the chat list's order: pinned chats, then the newest.
            var list = _buffers.FirstOrDefault(b => b.Key == "telegram");
            var chats = (list != null ? list.All.Where(i => i.Chat != null).Select(i => i.Chat) : _tgChats.Values)
                .Where(c => !c.CanJoin).ToList();
            if (chats.Count == 0) { Speech.Say(S.TgNoChatsYet); return; }
            var rows = new List<string> { S.TgDontForward };
            rows.AddRange(chats.Select(c => TgText.Name(c.Title) + (c.IsGroup ? ", " + S.TgGroup : "")));
            int at = Ask.Choose(this, S.TgForwardTitle(Briefly(m)), rows);
            if (at <= 0) return;
            var to = chats[at - 1];
            List<TgMessage> sent = null;
            await TgDo(async () => { sent = await tg.Forward(m.ChatKey, m.Id, to.Key); });
            if (sent == null || tg != _tg) return;
            foreach (var x in sent) Arrived(x);
            Sounds.Play("tgsent");
            Speech.Say(S.TgForwarded(TgText.Name(to.Title)));
        }

        /// <summary>
        /// Ctrl+L: reacts to the selected message, or takes your reaction back. "Don't react" comes first,
        /// then taking yours back if you have one, then the reactions, yours marked.
        /// </summary>
        async void TgReact()
        {
            var tg = Connected();
            if (tg == null) return;
            var m = ChosenMessage();
            if (m == null) return;
            var mine = m.Reactions.Where(r => r.Mine).Select(r => r.Emoji).FirstOrDefault(e => e != null);
            var rows = new List<string> { S.TgDontReact };
            // Each row after the first: the emoji to send, or null to take yours back.
            var picks = new List<string>();
            if (m.Reactions.Any(r => r.Mine))
            {
                rows.Add(S.TgTakeBackReaction(TgText.ReactionName(mine)));
                picks.Add(null);
            }
            foreach (var r in TgText.ReactionChoices)
            {
                var have = m.Reactions.FirstOrDefault(x => x.Emoji != null && x.Emoji.Replace("️", "") == r[0]);
                var row = r[1];
                if (have != null) row += ", " + have.Count + (have.Mine ? ", " + S.TgYours : "");
                rows.Add(row);
                picks.Add(r[0]);
            }
            int at = Ask.Choose(this, S.TgReactTitle(Briefly(m)), rows);
            if (at <= 0) return;
            var emoji = picks[at - 1];
            // Choosing your own reaction again takes it back, as in Telegram's apps.
            if (emoji != null && mine != null && mine.Replace("️", "") == emoji) emoji = null;
            List<TgReaction> now = null;
            bool done = false;
            await TgDo(async () => { now = await tg.React(m.ChatKey, m.Id, emoji); done = true; });
            if (!done || tg != _tg) return;
            if (now != null) TgReactionsChanged(m.ChatKey, m.Id, now);
            Speech.Say(emoji == null ? S.TgReactionTakenBack : S.TgReacted(TgText.ReactionName(emoji)));
        }

        async void TgBlockedList()
        {
            var tg = Connected();
            if (tg == null) return;
            await TgDo(async () =>
            {
                var people = await tg.Blocked();
                if (people.Count == 0) { Speech.Say(S.TgNobodyBlocked); return; }
                TgPerson who;
                using (var d = new TgPersonDialog(S.TgBlockedTitle, people))
                {
                    if (d.ShowDialog(DialogOwner) != DialogResult.OK || d.Person == null) return;
                    who = d.Person;
                }
                if (!Yes(S.TgUnblockQuestion(TgText.Name(who.Name)))) return;
                await tg.Unblock(who.Key);
                Speech.Say(S.TgUnblocked(TgText.Name(who.Name)));
            });
        }
    }
}
