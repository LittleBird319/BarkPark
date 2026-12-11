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
        /// <summary>The chat, and until when it's muted (null: not muted).</summary>
        public event Action<string, DateTime?> MuteChanged;
        /// <summary>The chat, and the newest of your messages someone there has now read.</summary>
        public event Action<string, int> SeenUpTo;
        /// <summary>The chat, and its draft now (null: none), from this or another device.</summary>
        public event Action<string, string> DraftChanged;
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
            var result = TelegramMap.Message(raw, chat, raw.From == null ? null : Peer(TelegramMap.KeyOf(raw.From)), _myId, origin);
            // Channel posts have no "read" (Telegram counts views instead), and Saved Messages are only yours.
            var broadcast = chat as Channel;
            if (result != null && result.Mine && key != "u" + _myId && (broadcast == null || !broadcast.IsChannel)) result.Unseen = !SeenBy(key, result.Id);
            return result;
        }

        // ---- read receipts ----

        /// <summary>For each chat, the newest of your messages someone there has read.</summary>
        readonly Dictionary<string, int> _readOut = new Dictionary<string, int>();

        /// <summary>True if someone in the chat has read it, or if Bark Park doesn't know (never claims "not seen" by guessing).</summary>
        bool SeenBy(string key, int id)
        {
            int max;
            lock (_readOut) return !_readOut.TryGetValue(key, out max) || id <= max;
        }

        void ReadUpTo(string key, int max)
        {
            if (key == null) return;
            lock (_readOut)
            {
                int had;
                if (_readOut.TryGetValue(key, out had) && had >= max) return;
                _readOut[key] = max;
            }
            if (SeenUpTo != null) SeenUpTo(key, max);
        }

        // ---- replies ----

        /// <summary>Messages seen lately, by "chat/id", so a reply can say who it answers without asking Telegram.</summary>
        readonly Dictionary<string, TgMessage> _known = new Dictionary<string, TgMessage>();

        void Know(TgMessage m)
        {
            lock (_known)
            {
                if (_known.Count > 5000) _known.Clear();
                _known[m.ChatKey + "/" + m.Id] = m;
            }
        }

        TgMessage Known(string key, int id)
        {
            TgMessage m;
            lock (_known) _known.TryGetValue(key + "/" + id, out m);
            return m;
        }

        /// <summary>Messages in one chat, by number, newest Telegram has. Deleted ones are left out.</summary>
        public async Task<List<TgMessage>> Messages(string key, IEnumerable<int> ids)
        {
            var wanted = ids.Select(i => (InputMessage)new InputMessageID { id = i }).ToArray();
            if (wanted.Length == 0) return new List<TgMessage>();
            var channel = Peer(key) as Channel;
            var page = channel != null
                ? await Task.Run(() => _client.Channels_GetMessages(channel, wanted))
                : await Task.Run(() => _client.Messages_GetMessages(wanted));
            foreach (var m in page.Messages) RememberWho(m, page.UserOrChat);
            var found = page.Messages.Select(Map).Where(m => m != null && m.ChatKey == key).ToList();
            foreach (var m in found) Know(m);
            return found;
        }

        /// <summary>The message a reply answers: remembered, or asked for. Null if it's gone.</summary>
        public async Task<TgMessage> Original(string key, int id)
        {
            var had = Known(key, id);
            if (had != null) return had;
            return (await Messages(key, new[] { id })).FirstOrDefault();
        }

        /// <summary>
        /// Fills in who each reply answers. Messages on the same page are used first; the rest are asked for,
        /// a chat at a time. If Telegram can't say, the reply just says it answers a message.
        /// </summary>
        async Task<List<TgMessage>> WithReplies(List<TgMessage> list)
        {
            foreach (var m in list) Know(m);
            var missing = list.Where(m => m.ReplyToId != 0 && Known(m.ChatKey, m.ReplyToId) == null).GroupBy(m => m.ChatKey);
            foreach (var chat in missing)
            {
                try { await Messages(chat.Key, chat.Select(m => m.ReplyToId).Distinct().ToList()); }
                catch (Exception) { }
            }
            foreach (var m in list.Where(m => m.ReplyToId != 0))
            {
                var o = Known(m.ChatKey, m.ReplyToId);
                if (o == null) continue;
                m.ReplyToMine = o.Mine;
                m.ReplyToWho = o.Sender;
                // A quoted part says more than the start of the message.
                if (string.IsNullOrEmpty(m.ReplyToText))
                {
                    var said = TgText.Body(o);
                    m.ReplyToText = said.Length > 100 ? said.Substring(0, 100) + "..." : said;
                }
            }
            return list;
        }

        async Task<TgMessage> WithReply(TgMessage m)
        {
            if (m != null) await WithReplies(new List<TgMessage> { m });
            return m;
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
                // Known before the last message is put into words, so it can say whether it's been seen.
                ReadUpTo(key, d.read_outbox_max_id);
                var draft = d.draft as DraftMessage;
                var channel = who as Channel;
                chats.Add(new TgChat
                {
                    Key = key,
                    Title = key == "u" + _myId ? S.TgSaved : TelegramMap.NameOf(who),
                    IsGroup = who is ChatBase,
                    IsChannel = channel != null && channel.IsChannel,
                    CantPost = !TelegramMap.CanPost(channel),
                    Muted = d.notify_settings != null && d.notify_settings.mute_until > DateTime.UtcNow,
                    MutedUntil = d.notify_settings != null && d.notify_settings.mute_until > DateTime.UtcNow ? d.notify_settings.mute_until : (DateTime?)null,
                    Unread = d.unread_count,
                    ReadInboxMax = d.read_inbox_max_id,
                    Draft = draft == null || string.IsNullOrWhiteSpace(draft.message) ? null : draft.message,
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
            return await WithReplies(page.Messages.Select(Map).Where(m => m != null).ToList());
        }

        public async Task<TgMessage> Send(string key, string text, int replyTo)
        {
            var input = Input(key);
            var sent = await Task.Run(() => _client.SendMessageAsync(input, text, null, replyTo));
            var m = Map(sent) ?? new TgMessage { ChatKey = key, Id = sent.id, Text = text, Date = DateTime.UtcNow, ReplyToId = replyTo };
            m.ChatKey = key;
            m.Mine = true;
            return await WithReply(m);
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
            var m = Map(sent) ?? new TgMessage { ChatKey = key, Id = sent.id, Text = caption, Media = S.TgFile, Date = DateTime.UtcNow, ReplyToId = replyTo };
            m.ChatKey = key;
            m.Mine = true;
            return await WithReply(m);
        }

        /// <summary>Sends a recorded voice message (Ogg Opus), so it shows and plays as one in every Telegram app.</summary>
        public async Task<TgMessage> SendVoice(string key, string oggPath, int seconds, int replyTo)
        {
            var input = Input(key);
            var sent = await Task.Run(async () =>
            {
                var file = await _client.UploadFileAsync(oggPath);
                var media = new InputMediaUploadedDocument
                {
                    file = file,
                    mime_type = "audio/ogg",
                    attributes = new DocumentAttribute[] { new DocumentAttributeAudio { flags = DocumentAttributeAudio.Flags.voice, duration = seconds } },
                };
                return await _client.SendMessageAsync(input, "", media, replyTo);
            });
            var m = Map(sent) ?? new TgMessage { ChatKey = key, Id = sent.id, Media = S.TgVoice, Kind = "voice", Date = DateTime.UtcNow, ReplyToId = replyTo };
            m.ChatKey = key;
            m.Mine = true;
            return await WithReply(m);
        }

        // ---- polls ----

        /// <summary>Votes, by Telegram's names for the answers, then returns the message with the poll as it is now.</summary>
        public async Task<TgMessage> Vote(string key, int id, string[] options)
        {
            var input = Input(key);
            await Task.Run(() => _client.Messages_SendVote(input, id, options));
            return (await Messages(key, new[] { id })).FirstOrDefault();
        }

        // ---- muting ----

        /// <summary>Telegram's "for good": the furthest time it takes.</summary>
        public static readonly DateTime Forever = new DateTime(2038, 1, 19, 0, 0, 0, DateTimeKind.Utc);

        /// <summary>Mutes a chat until a time, or unmutes it (null).</summary>
        public async Task Mute(string key, DateTime? until)
        {
            var input = Input(key);
            var settings = new InputPeerNotifySettings
            {
                flags = InputPeerNotifySettings.Flags.has_mute_until,
                mute_until = until ?? new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            };
            await Task.Run(() => _client.Account_UpdateNotifySettings(new InputNotifyPeer { peer = input }, settings));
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
                    if (m != null && m.ReplyToId != 0) { try { await WithReply(m); } catch (Exception) { } }
                    else if (m != null) Know(m);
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
                else if (update is UpdateReadHistoryOutbox)
                {
                    var r = (UpdateReadHistoryOutbox)update;
                    ReadUpTo(TelegramMap.KeyOf(r.peer), r.max_id);
                }
                else if (update is UpdateReadChannelOutbox)
                {
                    var r = (UpdateReadChannelOutbox)update;
                    ReadUpTo("s" + r.channel_id, r.max_id);
                }
                else if (update is UpdateDraftMessage)
                {
                    var d = (UpdateDraftMessage)update;
                    var draft = d.draft as DraftMessage;
                    if (d.top_msg_id == 0 && DraftChanged != null)
                        DraftChanged(TelegramMap.KeyOf(d.peer), draft == null || string.IsNullOrWhiteSpace(draft.message) ? null : draft.message);
                }
                else if (update is UpdateNotifySettings)
                {
                    // Muted or unmuted in another Telegram app.
                    var n = (UpdateNotifySettings)update;
                    var peer = n.peer as NotifyPeer;
                    if (peer != null && n.notify_settings != null && MuteChanged != null)
                        MuteChanged(TelegramMap.KeyOf(peer.peer), n.notify_settings.mute_until > DateTime.UtcNow ? n.notify_settings.mute_until : (DateTime?)null);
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
        /// <summary>
        /// True for the rare failure of the handshake that sets up the secret key with a Telegram server
        /// (such as "setClientDHparamsAnswer.new_nonce_hashN mismatch"). Starting again with a new connection works.
        /// </summary>
        public static bool HandshakeGlitch(Exception ex)
        {
            while (ex is AggregateException && ex.InnerException != null) ex = ex.InnerException;
            return ex is WTelegram.WTException && !(ex is RpcException)
                && (ex.Message.Contains("mismatch") || ex.Message.Contains("dh_gen"));
        }

        public static string Explain(Exception ex)
        {
            if (HandshakeGlitch(ex)) return S.TgHandshake;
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
