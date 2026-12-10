// Bark Park - the connection to Telegram. Bark Park uses the Telegram API through the WTelegramClient library.
// Nothing here touches the window; things that arrive are handed on through the events.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TL;

namespace BarkPark
{
    partial class TelegramService : IDisposable
    {
        const int ChatsAtOnce = 100, MessagesAtOnce = 40;

        readonly TelegramAccount _account;
        readonly Action<TelegramAccount> _save;
        readonly WTelegram.Client _client;
        readonly Dictionary<string, IPeerInfo> _peers = new Dictionary<string, IPeerInfo>();
        long _myId;
        bool _closed;

        public event Action<TgMessage> Arrived, Edited;
        /// <summary>Message numbers that were deleted, and the large group they were in (null: a person or small group).</summary>
        public event Action<string, int[]> Deleted;
        /// <summary>The chat, the message, and its reactions now.</summary>
        public event Action<string, int, List<TgReaction>> Reacted;
        public event Action<string, int> Unread;
        public event Action<string, string> Typing;
        public event Action Lost;
        /// <summary>Chat, message numbers, and whether they are now pinned.</summary>
        public event Action<string, int[], bool> Pins;

        static TelegramService()
        {
            // The library's own log can hold private things, so none of it is kept.
            WTelegram.Helpers.Log = (level, text) => { };
        }

        public TelegramService(TelegramAccount account, Action<TelegramAccount> save)
        {
            _account = account;
            _save = save;
            _client = new WTelegram.Client(Config, account.Session, bytes =>
            {
                lock (_account)
                {
                    if (_closed) return;
                    _account.Session = bytes;
                    _save(_account);
                }
            });
            _client.OnUpdates += OnUpdates;
            _client.OnOther += other =>
            {
                if (other is ReactorError && !_closed && Lost != null) Lost();
                return Task.FromResult(0);
            };
        }

        string Config(string what)
        {
            switch (what)
            {
                case "api_id": return _account.ApiId.ToString();
                case "api_hash": return _account.ApiHash;
                case "phone_number": return _account.Phone;
                case "app_version": return Mastodon.Version;
                default: return null;
            }
        }

        /// <summary>One step of signing in. Returns what Telegram wants next, or null when you're in.</summary>
        public async Task<string> SignIn(string value)
        {
            var next = await Task.Run(() => _client.Login(value));
            if (next == null)
            {
                _myId = _client.UserId;
                // Remembered now, in case the library saved before the sign-in was complete.
                lock (_account) _save(_account);
            }
            return next;
        }

        /// <summary>Connects with the saved sign-in. Fails if Telegram no longer accepts it.</summary>
        public async Task Resume()
        {
            await Task.Run(async () =>
            {
                await _client.ConnectAsync();
                var me = await _client.Users_GetUsers(InputUser.Self);
                _myId = me[0].ID;
            });
        }

        /// <summary>
        /// Only the chat list replaces what is known: elsewhere Telegram can send a cut-down copy of someone,
        /// which can't be used to write to them.
        /// </summary>
        void Remember(IPeerInfo who, string key, bool replace = false)
        {
            if (who == null || key == null) return;
            lock (_peers)
            {
                IPeerInfo had;
                // A full copy always beats a cut-down one.
                var cut = _peers.TryGetValue(key, out had) && had is User && ((User)had).flags.HasFlag(User.Flags.min)
                    && who is User && !((User)who).flags.HasFlag(User.Flags.min);
                if (replace || had == null || cut) _peers[key] = who;
            }
        }

        IPeerInfo Peer(string key)
        {
            if (key == null) return null;
            IPeerInfo who;
            lock (_peers) _peers.TryGetValue(key, out who);
            return who;
        }

        TgMessage Map(MessageBase raw)
        {
            if (raw == null || raw.Peer == null) return null;
            var key = TelegramMap.KeyOf(raw.Peer);
            var chat = Peer(key);
            if (!TelegramMap.Shown(chat)) return null;
            var m = raw as TL.Message;
            var origin = m != null && m.fwd_from != null && m.fwd_from.from_id != null ? Peer(TelegramMap.KeyOf(m.fwd_from.from_id)) : null;
            return TelegramMap.Message(raw, chat, raw.From == null ? null : Peer(TelegramMap.KeyOf(raw.From)), _myId, origin);
        }

        /// <summary>Remembers who wrote a message and, if it was forwarded, who first wrote it.</summary>
        void RememberWho(MessageBase raw, Func<Peer, IPeerInfo> lookup)
        {
            if (raw == null) return;
            if (raw.From != null) Remember(lookup(raw.From), TelegramMap.KeyOf(raw.From));
            var m = raw as TL.Message;
            if (m != null && m.fwd_from != null && m.fwd_from.from_id != null) Remember(lookup(m.fwd_from.from_id), TelegramMap.KeyOf(m.fwd_from.from_id));
        }

        public async Task<List<TgChat>> Chats()
        {
            var all = await Task.Run(() => _client.Messages_GetDialogs(default(DateTime), 0, null, ChatsAtOnce));
            foreach (var d in all.Dialogs.OfType<TL.Dialog>()) Remember(all.UserOrChat(d.Peer), TelegramMap.KeyOf(d.Peer), true);
            foreach (var m in all.Messages) RememberWho(m, all.UserOrChat);
            var chats = new List<TgChat>();
            foreach (var d in all.Dialogs.OfType<TL.Dialog>())
            {
                var key = TelegramMap.KeyOf(d.Peer);
                var who = Peer(key);
                if (!TelegramMap.Shown(who)) continue;
                var top = all.Messages.FirstOrDefault(m => m.ID == d.TopMessage && TelegramMap.KeyOf(m.Peer) == key);
                chats.Add(new TgChat
                {
                    Key = key,
                    Title = key == "u" + _myId ? S.TgSaved : TelegramMap.NameOf(who),
                    IsGroup = who is ChatBase,
                    Muted = d.notify_settings != null && d.notify_settings.mute_until > DateTime.UtcNow,
                    Unread = d.unread_count,
                    Last = Map(top),
                });
            }
            // Telegram's own order: pinned chats, then the newest.
            return chats;
        }

        InputPeer Input(string key)
        {
            var who = Peer(key);
            if (who == null) throw new InvalidOperationException(S.TgUnknownChat);
            return who.ToInputPeer();
        }

        /// <summary>Newest first. A "before" of 0 means the latest.</summary>
        public async Task<List<TgMessage>> History(string key, int before)
        {
            var input = Input(key);
            var page = await Task.Run(() => _client.Messages_GetHistory(input, before, default(DateTime), 0, MessagesAtOnce));
            foreach (var m in page.Messages) RememberWho(m, page.UserOrChat);
            return page.Messages.Select(Map).Where(m => m != null).ToList();
        }

        public async Task<TgMessage> Send(string key, string text, int replyTo)
        {
            var input = Input(key);
            var sent = await Task.Run(() => _client.SendMessageAsync(input, text, null, replyTo));
            var m = Map(sent) ?? new TgMessage { ChatKey = key, Id = sent.id, Text = text, Date = DateTime.UtcNow };
            m.ChatKey = key;
            m.Mine = true;
            return m;
        }

        /// <summary>Sends a file, with words under it. Pictures go as pictures; anything else as a file.</summary>
        public async Task<TgMessage> SendFile(string key, string path, string caption, int replyTo)
        {
            var input = Input(key);
            var sent = await Task.Run(async () =>
            {
                var file = await _client.UploadFileAsync(path);
                return await _client.SendMediaAsync(input, caption, file, null, replyTo);
            });
            var m = Map(sent) ?? new TgMessage { ChatKey = key, Id = sent.id, Text = caption, Media = S.TgFile, Date = DateTime.UtcNow };
            m.ChatKey = key;
            m.Mine = true;
            return m;
        }

        /// <summary>Changes the words of a message you sent. Returns it as it is now, if Telegram said.</summary>
        public async Task<TgMessage> Edit(string key, int id, string text)
        {
            var input = Input(key);
            var result = await Task.Run(() => _client.Messages_EditMessage(input, id, text));
            var edited = result.UpdateList.OfType<UpdateEditMessage>().Select(u => Map(u.message)).FirstOrDefault(m => m != null);
            if (edited != null) edited.Mine = true;
            return edited;
        }

        /// <summary>Sends a message on to another chat, saying who first wrote it.</summary>
        public async Task<List<TgMessage>> Forward(string fromKey, int id, string toKey)
        {
            var from = Input(fromKey);
            var to = Input(toKey);
            var sent = await Task.Run(() => _client.ForwardMessagesAsync(from, new[] { id }, to));
            var list = new List<TgMessage>();
            foreach (var raw in sent)
            {
                var m = Map(raw);
                if (m == null) continue;
                m.Mine = true;
                list.Add(m);
            }
            return list;
        }

        /// <summary>Reacts with an emoji, or takes your reaction back (null). Returns the reactions now, if Telegram said.</summary>
        public async Task<List<TgReaction>> React(string key, int id, string emoji)
        {
            var input = Input(key);
            var reaction = emoji == null ? null : new Reaction[] { new ReactionEmoji { emoticon = emoji } };
            var result = await Task.Run(() => _client.Messages_SendReaction(input, id, reaction));
            var update = result.UpdateList.OfType<UpdateMessageReactions>().FirstOrDefault();
            if (update != null) return TelegramMap.Reactions(update.reactions);
            var edit = result.UpdateList.OfType<UpdateEditMessage>().Select(u => Map(u.message)).FirstOrDefault(m => m != null);
            return edit == null ? null : edit.Reactions;
        }

        public async Task MarkRead(string key, int upTo)
        {
            var who = Peer(key);
            var channel = who as Channel;
            if (channel != null) await Task.Run(() => _client.Channels_ReadHistory(channel, upTo));
            else if (who != null) await Task.Run(() => _client.Messages_ReadHistory(who.ToInputPeer(), upTo));
        }

        public Task SendTyping(string key)
        {
            var input = Input(key);
            return Task.Run(() => _client.Messages_SetTyping(input, new SendMessageTypingAction()));
        }

        public Task Online(bool online) { return Task.Run(() => _client.Account_UpdateStatus(!online)); }

        public async Task SignOut() { await Task.Run(() => _client.Auth_LogOut()); }

        async Task OnUpdates(UpdatesBase updates)
        {
            foreach (var u in updates.Users.Values) Remember(u, "u" + u.ID);
            foreach (var c in updates.Chats.Values) Remember(c, (c is Channel ? "s" : "c") + c.ID);
            foreach (var update in updates.UpdateList)
            {
                var added = update as UpdateNewMessage;
                var edited = update as UpdateEditMessage;
                if (added != null || edited != null)
                {
                    var raw = added != null ? added.message : edited.message;
                    // A first message from someone new: ask for the chats again, which says who they are.
                    if (raw != null && raw.Peer != null && Peer(TelegramMap.KeyOf(raw.Peer)) == null)
                    {
                        try { await Chats(); } catch (Exception) { }
                    }
                    var m = Map(raw);
                    var handler = added != null ? Arrived : Edited;
                    if (m != null && handler != null) handler(m);
                }
                else if (update is UpdateDeleteChannelMessages)
                {
                    var d = (UpdateDeleteChannelMessages)update;
                    if (Deleted != null) Deleted("s" + d.channel_id, d.messages);
                }
                else if (update is UpdateDeleteMessages)
                {
                    if (Deleted != null) Deleted(null, ((UpdateDeleteMessages)update).messages);
                }
                else if (update is UpdatePinnedMessages)
                {
                    var p = (UpdatePinnedMessages)update;
                    if (Pins != null) Pins(TelegramMap.KeyOf(p.peer), p.messages, p.flags.HasFlag(UpdatePinnedMessages.Flags.pinned));
                }
                else if (update is UpdatePinnedChannelMessages)
                {
                    var p = (UpdatePinnedChannelMessages)update;
                    if (Pins != null) Pins("s" + p.channel_id, p.messages, p.flags.HasFlag(UpdatePinnedChannelMessages.Flags.pinned));
                }
                else if (update is UpdateMessageReactions)
                {
                    var r = (UpdateMessageReactions)update;
                    if (Reacted != null) Reacted(TelegramMap.KeyOf(r.peer), r.msg_id, TelegramMap.Reactions(r.reactions));
                }
                else if (update is UpdateReadHistoryInbox)
                {
                    var r = (UpdateReadHistoryInbox)update;
                    if (Unread != null) Unread(TelegramMap.KeyOf(r.peer), r.still_unread_count);
                }
                else if (update is UpdateReadChannelInbox)
                {
                    var r = (UpdateReadChannelInbox)update;
                    if (Unread != null) Unread("s" + r.channel_id, r.still_unread_count);
                }
                else if (update is UpdateUserTyping)
                {
                    var t = (UpdateUserTyping)update;
                    var key = "u" + t.user_id;
                    if (t.action is SendMessageTypingAction && Typing != null && Peer(key) != null) Typing(key, TelegramMap.NameOf(Peer(key)));
                }
                else if (update is UpdateChannelUserTyping)
                {
                    var t = (UpdateChannelUserTyping)update;
                    var who = Peer(TelegramMap.KeyOf(t.from_id));
                    if (t.action is SendMessageTypingAction && Typing != null && who != null) Typing("s" + t.channel_id, TelegramMap.NameOf(who));
                }
                else if (update is UpdateChatUserTyping)
                {
                    var t = (UpdateChatUserTyping)update;
                    var who = Peer(TelegramMap.KeyOf(t.from_id));
                    if (t.action is SendMessageTypingAction && Typing != null && who != null) Typing("c" + t.chat_id, TelegramMap.NameOf(who));
                }
            }
        }

        public void Dispose()
        {
            lock (_account) _closed = true;
            try { _client.Dispose(); } catch (Exception) { }
        }

        /// <summary>Telegram's short error names, in words.</summary>
        public static string Explain(Exception ex)
        {
            var rpc = ex as RpcException;
            if (rpc == null) return ex.Message;
            if (rpc.Message.StartsWith("FLOOD_WAIT")) return S.TgWait(rpc.X);
            switch (rpc.Message)
            {
                case "API_ID_INVALID": return S.TgBadId;
                case "PHONE_NUMBER_INVALID": return S.TgBadPhone;
                case "PHONE_CODE_INVALID": return S.TgBadCode;
                case "PHONE_CODE_EXPIRED": return S.TgOldCode;
                case "PASSWORD_HASH_INVALID": return S.TgBadPassword;
                case "CHAT_ADMIN_REQUIRED": case "RIGHT_FORBIDDEN": case "CHAT_WRITE_FORBIDDEN": case "MESSAGE_DELETE_FORBIDDEN": return S.TgNotAllowed;
                case "USER_PRIVACY_RESTRICTED": case "USER_NOT_MUTUAL_CONTACT": return S.TgPrivacy;
                case "USER_ALREADY_PARTICIPANT": return S.TgAlreadyIn;
                case "MESSAGE_NOT_MODIFIED": return S.TgNoChange;
                case "MESSAGE_EDIT_TIME_EXPIRED": return S.TgTooLateToEdit;
                case "MESSAGE_AUTHOR_REQUIRED": return S.TgOnlyYours;
                case "CHAT_FORWARDS_RESTRICTED": return S.TgNoForwarding;
                case "REACTION_INVALID": case "REACTION_EMPTY": return S.TgReactionNotAllowed;
                case "REACTIONS_TOO_MANY": return S.TgTooManyReactions;
                case "FILE_PARTS_INVALID": case "FILE_PART_SIZE_INVALID": case "MEDIA_EMPTY": case "MEDIA_INVALID": return S.TgFileRefused;
                case "MEDIA_CAPTION_TOO_LONG": return S.TgCaptionTooLong;
                case "USERS_TOO_FEW": return S.TgTooFew;
                case "CHAT_NOT_MODIFIED": return S.TgNoChange;
                case "AUTH_KEY_UNREGISTERED": case "SESSION_REVOKED": case "SESSION_EXPIRED": return S.TgSignedOutThere;
                default: return rpc.Message;
            }
        }

        public static bool SignInGone(Exception ex)
        {
            var rpc = ex as RpcException;
            return rpc != null && rpc.Code == 401;
        }
    }
}
