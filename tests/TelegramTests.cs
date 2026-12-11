// Tests for Telegram: how its messages become words, without talking to Telegram.

using System;
using System.Linq;
using BarkPark;
using TL;

static partial class Tests
{
    /// <summary>A 440 Hz tone as a 16-bit mono WAV, like a microphone recording.</summary>
    static void WriteTone(string path, int rate, double seconds)
    {
        int n = (int)(rate * seconds);
        using (var w = new System.IO.BinaryWriter(System.IO.File.Create(path)))
        {
            w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + n * 2); w.Write(new[] { 'W', 'A', 'V', 'E' });
            w.Write(new[] { 'f', 'm', 't', ' ' }); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(n * 2);
            for (int i = 0; i < n; i++) w.Write((short)(12000 * Math.Sin(2 * Math.PI * 440 * i / rate)));
        }
    }

    static void Telegram()
    {
        var now = new DateTime(2026, 1, 10, 12, 0, 0, DateTimeKind.Utc);
        var sam = new User { id = 7, first_name = "Sam", last_name = "Lee" };
        var dogs = new Chat { id = 9, title = "Dog club" };
        var news = new Channel { id = 11, title = "News", flags = Channel.Flags.broadcast };
        var big = new Channel { id = 12, title = "Big group", flags = Channel.Flags.megagroup };

        var glitch = new WTelegram.WTException("setClientDHparamsAnswer.new_nonce_hashN mismatch");
        Check(TelegramService.HandshakeGlitch(glitch), "a failed key handshake is started again");
        Check(TelegramService.HandshakeGlitch(new AggregateException(glitch)), "even when wrapped");
        Check(TelegramService.Explain(glitch) == S.TgHandshake, "and explained in plain words if it keeps failing");
        Check(!TelegramService.HandshakeGlitch(new RpcException(400, "PHONE_NUMBER_INVALID")), "Telegram's own answers are not retried");
        Check(!TelegramService.HandshakeGlitch(new Exception("mismatch")), "nor other problems");

        Check(TelegramMap.Shown(sam) && TelegramMap.Shown(dogs) && TelegramMap.Shown(big), "people and groups are shown");
        Check(TelegramMap.Shown(news), "channels are shown, with their sponsored messages");
        Check(!TelegramMap.Shown(new Channel { id = 13, title = "Gone", flags = Channel.Flags.broadcast | Channel.Flags.left }), "but not channels you left");
        Check(!TelegramMap.CanPost(news), "only a channel's admins can post");
        Check(TelegramMap.CanPost(new Channel { id = 14, flags = Channel.Flags.broadcast | Channel.Flags.creator }), "its owner can");
        Check(TelegramMap.CanPost(new Channel { id = 15, flags = Channel.Flags.broadcast, admin_rights = new ChatAdminRights { flags = ChatAdminRights.Flags.post_messages } }), "and admins who may post");
        Check(TelegramMap.CanPost(big) && TelegramMap.CanPost(null), "anyone can write in groups and to people");
        Equal("News, channel, @news", TgText.Line(new TgChat { Title = "News", IsGroup = true, IsChannel = true }, now, TimeStyle.Ago) + ", @news", "a channel is said to be one");

        // Read receipts and drafts.
        var mine = new Message { id = 30, peer_id = new PeerUser { user_id = 7 }, message = "Walk?", date = now.AddMinutes(-1), flags = Message.Flags.out_ };
        var waiting = TelegramMap.Message(mine, sam, null, 1);
        waiting.Unseen = true;
        Equal("You: Walk?, not seen yet, 1 minute ago", TgText.Line(waiting, now, TimeStyle.Ago), "your message not read yet");
        Check(TgText.Full(waiting, now, TimeStyle.Ago).Contains("1 minute ago, not seen yet"), "said in full too");
        Equal("Sam Lee. Draft: Back at 5, then", TgText.Line(new TgChat { Title = "Sam Lee", Draft = "Back at 5,\nthen" }, now, TimeStyle.Ago), "a chat's draft is said");

        // Sponsored messages.
        var ad = TelegramMap.SponsoredMessage(new SponsoredMessage { random_id = new byte[] { 1, 2 }, title = "Kibble Co", message = "Tasty kibble", url = "https://example.com/k", button_text = "Learn more", sponsor_info = "Kibble Co Ltd" }, "s11", "News", 0);
        Check(ad.Sponsored && ad.Id == int.MaxValue, "an ad sits after every real post");
        Equal("Sponsored, Kibble Co: Tasty kibble, Learn more", TgText.Line(ad, now, TimeStyle.Ago), "an ad says so first");
        var adFull = TgText.Full(ad, now, TimeStyle.Ago);
        Check(adFull.StartsWith("Sponsored: Kibble Co") && adFull.Contains("Kibble Co Ltd") && adFull.Contains("Enter opens: Learn more, https://example.com/k"), "an ad in full says who and where it leads");

        // About a person.
        var rex = new User { id = 20, first_name = "Rex", username = "rexdog", phone = "15551234567", status = new UserStatusOffline { was_online = now.AddMinutes(-5) }, flags = User.Flags.contact };
        var about = TelegramMap.AboutPerson(rex, new UserFull { about = "Good boy.", birthday = new Birthday { day = 3, month = 4 }, common_chats_count = 2 }, now);
        Equal("Rex\r\nUsername: @rexdog\r\nPhone: +15551234567\r\nLast seen 5 minutes ago\r\nIn your contacts\r\nBirthday: April 3\r\n2 groups in common\r\n\r\nBio:\r\nGood boy.", about, "about a person");
        Equal("Online now", TelegramMap.LastSeen(new UserStatusOnline(), now), "online now");
        Check(TelegramMap.LastSeen(null, now) == null, "nothing said when they hide it");
        Check(TelegramMap.AboutPerson(new User { id = 21, first_name = "Bot", flags = User.Flags.bot }, null, now).Contains("A bot"), "bots are said to be bots");

        var hello = new Message { id = 5, peer_id = new PeerUser { user_id = 7 }, message = "Hello", date = now.AddMinutes(-1) };
        var m = TelegramMap.Message(hello, sam, null, 1);
        Equal("u7", m.ChatKey, "chat key");
        Equal("Sam Lee: Hello, 1 minute ago", TgText.Line(m, now, TimeStyle.Ago), "incoming line");
        Check(!m.Mine, "not mine");

        hello.flags = Message.Flags.out_;
        Equal("You: Hello, 1 minute ago", TgText.Line(TelegramMap.Message(hello, sam, null, 1), now, TimeStyle.Ago), "my line");
        hello.flags = 0;

        // Edited, forwarded and reactions.
        var dog = new Message { id = 6, peer_id = new PeerUser { user_id = 7 }, message = "Woof", date = now.AddMinutes(-1), edit_date = now };
        Equal("Sam Lee: Woof, edited, 1 minute ago", TgText.Line(TelegramMap.Message(dog, sam, null, 1), now, TimeStyle.Ago), "edited is said");
        dog.flags = Message.Flags.edit_hide;
        Check(!TelegramMap.Message(dog, sam, null, 1).Edited, "a hidden edit isn't said");
        dog.flags = 0;
        dog.edit_date = default(DateTime);
        dog.fwd_from = new MessageFwdHeader { from_id = new PeerUser { user_id = 8 } };
        var ann = new User { id = 8, first_name = "Ann" };
        Equal("Sam Lee: Forwarded from Ann. Woof, 1 minute ago", TgText.Line(TelegramMap.Message(dog, sam, null, 1, ann), now, TimeStyle.Ago), "forwarded from someone");
        dog.fwd_from = new MessageFwdHeader { from_name = "Hidden Hound" };
        Check(TgText.Body(TelegramMap.Message(dog, sam, null, 1)).StartsWith("Forwarded from Hidden Hound. "), "forwarded from someone hidden");
        dog.fwd_from = new MessageFwdHeader();
        Check(TgText.Body(TelegramMap.Message(dog, sam, null, 1)).StartsWith("Forwarded from someone. "), "forwarded from no one known");
        dog.fwd_from = null;
        dog.reactions = new MessageReactions
        {
            results = new[]
            {
                new ReactionCount { reaction = new ReactionEmoji { emoticon = "❤" }, count = 1 },
                new ReactionCount { reaction = new ReactionEmoji { emoticon = "\U0001F44D" }, count = 3, flags = ReactionCount.Flags.has_chosen_order },
                new ReactionCount { reaction = new ReactionCustomEmoji { document_id = 5 }, count = 2 },
            }
        };
        Equal("Sam Lee: Woof, reactions: thumbs up 3, including yours; custom reaction 2; heart 1, 1 minute ago",
            TgText.Line(TelegramMap.Message(dog, sam, null, 1), now, TimeStyle.Ago), "reactions, most first, yours said");
        Equal("heart", TgText.ReactionName("❤️"), "a heart with or without its variation selector");

        // Replies.
        var answer = new Message { id = 9, peer_id = new PeerUser { user_id = 7 }, message = "Me too", date = now.AddMinutes(-1),
            reply_to = new MessageReplyHeader { reply_to_msg_id = 6, flags = MessageReplyHeader.Flags.has_reply_to_msg_id } };
        var r = TelegramMap.Message(answer, sam, null, 1);
        Equal(6, r.ReplyToId, "a reply knows what it answers");
        Equal("Sam Lee, replying to a message: Me too, 1 minute ago", TgText.Line(r, now, TimeStyle.Ago), "reply before its original is known");
        r.ReplyToWho = "Ann"; r.ReplyToText = "Woof";
        Equal("Sam Lee, replying to Ann: Me too, 1 minute ago", TgText.Line(r, now, TimeStyle.Ago), "reply to someone");
        Check(TgText.Full(r, now, TimeStyle.Ago).Contains("Replying to Ann: Woof"), "the full message says what it answers");
        r.ReplyToMine = true;
        Equal("Sam Lee, replying to you: Me too, 1 minute ago", TgText.Line(r, now, TimeStyle.Ago), "reply to you");
        answer.reply_to = new MessageReplyHeader { reply_to_msg_id = 6, reply_to_peer_id = new PeerUser { user_id = 8 }, flags = MessageReplyHeader.Flags.has_reply_to_msg_id };
        Equal(0, TelegramMap.Message(answer, sam, null, 1).ReplyToId, "a reply to another chat's message isn't followed");

        // Polls.
        var tgPoll = new TL.Poll
        {
            id = 77,
            question = new TextWithEntities { text = "Cats or dogs?" },
            answers = new PollAnswerBase[] { new PollAnswer { text = new TextWithEntities { text = "Cats" }, option = "0" }, new PollAnswer { text = new TextWithEntities { text = "Dogs" }, option = "1" } },
        };
        var asked = new Message { id = 10, peer_id = new PeerChat { chat_id = 9 }, date = now.AddMinutes(-1), media = new MessageMediaPoll { poll = tgPoll } };
        var p = TelegramMap.Message(asked, dogs, sam, 1);
        Equal("Sam Lee: Poll: Cats or dogs? Cats; Dogs. 0 votes, open, 1 minute ago", TgText.Line(p, now, TimeStyle.Ago), "a poll before voting hides the counts");
        Check(p.Poll.Voted != true, "not voted yet");
        Equal("1", p.PollOptions[1], "Telegram's names for answers are kept for voting");
        ((MessageMediaPoll)asked.media).results = new PollResults
        {
            total_voters = 4,
            results = new[] { new PollAnswerVoters { option = "0", voters = 1 }, new PollAnswerVoters { option = "1", voters = 3, flags = PollAnswerVoters.Flags.chosen } },
        };
        p = TelegramMap.Message(asked, dogs, sam, 1);
        Check(p.Poll.Voted == true, "voted");
        Equal("Cats or dogs?\n\nCats: 1 vote, 25 percent\nDogs: 3 votes, 75 percent (your vote)\n\n4 votes, open.", TgText.PollResults(p, now), "poll results");
        tgPoll.flags = TL.Poll.Flags.closed;
        Check(TelegramMap.Message(asked, dogs, sam, 1).Poll.Expired, "a closed poll is closed");

        // A voice message survives being made: encoded as Opus, then played back by Bark Park's own decoder.
        var folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "BarkParkTest" + Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(folder);
        try
        {
            var wav = System.IO.Path.Combine(folder, "tone.wav");
            WriteTone(wav, 16000, 2.0);
            int rate;
            Equal(32000, VoiceFile.ReadWav(wav, out rate).Length, "a recording is read");
            Equal(16000, rate, "at its own rate");
            var ogg = System.IO.Path.Combine(folder, "voice.ogg");
            Equal(2.0, Math.Round(VoiceFile.ToOgg(wav, ogg), 1), "voice message length");
            var back = MediaFiles.Playback(ogg);
            Check(back.EndsWith(".wav"), "the voice message decodes");
            int backRate;
            var played = VoiceFile.ReadWav(back, out backRate);
            Check(backRate == 48000 && Math.Abs(played.Length / 48000.0 - 2.0) < 0.1, "it plays for about as long as it was recorded");
            Check(played.Max(x => Math.Abs((int)x)) > 3000, "and it isn't silent");

            // Continue recording: takes are joined end to end, even at different rates.
            var second = System.IO.Path.Combine(folder, "more.wav");
            WriteTone(second, 48000, 1.5);
            var joined = System.IO.Path.Combine(folder, "joined.wav");
            Equal(3.5, Math.Round(VoiceFile.Join(new[] { wav, second }, joined), 2), "two takes make one recording");
            int joinedRate;
            Equal(56000, VoiceFile.ReadWav(joined, out joinedRate).Length, "at the first take's rate");
            Equal(3.5, Math.Round(VoiceFile.ToOgg(joined, ogg), 1), "and they send as one voice message");

            // Speed: twice as fast takes half as long, and the voice keeps its pitch.
            int toneRate;
            var tone = VoiceFile.ReadWav(second, out toneRate);
            Func<short[], double> pitch = s =>
            {
                int crossings = 0;
                for (int i = 1; i < s.Length; i++) if ((s[i - 1] < 0) != (s[i] < 0)) crossings++;
                return crossings / 2.0 / (s.Length / (double)toneRate);
            };
            foreach (var speed in new[] { 1.5, 2.0 })
            {
                var fast = VoiceFile.Stretch(tone, toneRate, speed);
                Check(Math.Abs(fast.Length / (double)toneRate - 1.5 / speed) < 0.06, "at " + speed + "x it's " + (1.5 / speed).ToString("0.00") + " seconds");
                Check(Math.Abs(pitch(fast) - 440) < 15, "at " + speed + "x the pitch stays 440 Hz (it was " + pitch(fast).ToString("0") + ")");
                Check(fast.Skip(toneRate / 10).Take(toneRate / 2).Max(x => Math.Abs((int)x)) > 8000, "at " + speed + "x it isn't quieter");
            }
            Check(ReferenceEquals(tone, VoiceFile.Stretch(tone, toneRate, 1.0)), "normal speed is left as it is");
            var at2 = VoiceFile.AtSpeed(second, 200);
            Check(at2 != second && System.IO.File.Exists(at2), "a faster copy is made beside it");
            Equal(second, VoiceFile.AtSpeed(second, 100), "and none at normal speed");
        }
        finally { try { System.IO.Directory.Delete(folder, true); } catch (Exception) { } }

        Func<int, bool, string> audio = (seconds, voice) =>
        {
            hello.message = "";
            hello.media = new MessageMediaDocument
            {
                document = new Document
                {
                    attributes = new DocumentAttribute[] { new DocumentAttributeAudio { duration = seconds, flags = voice ? DocumentAttributeAudio.Flags.voice : 0, title = voice ? null : "Song" } }
                }
            };
            return TgText.Body(TelegramMap.Message(hello, sam, null, 1));
        };
        Equal("Voice message, 1 second", audio(1, true), "one second");
        var spoken = TelegramMap.Message(hello, sam, null, 1);
        Check(spoken.Kind == "voice" && spoken.File != null && spoken.SenderKey == "u7", "voice message can be fetched");
        Equal("Voice message, 1 minute 5 seconds", audio(65, true), "minutes and seconds");
        Equal("Audio Song, 2 minutes", audio(120, false), "music");

        hello.media = new MessageMediaPhoto { ttl_seconds = 10 };
        hello.message = "secret words";
        Check(!TgText.Body(TelegramMap.Message(hello, sam, null, 1)).Contains("secret"), "view-once is not shown");
        Check(TelegramMap.Message(hello, sam, null, 1).File == null, "view-once can't be fetched");
        hello.media = null;
        hello.message = "bye";
        hello.flags = Message.Flags.pinned;
        Check(TgText.Line(TelegramMap.Message(hello, sam, null, 1), now, TimeStyle.Ago).Contains("bye, pinned,"), "pinned is said");
        hello.flags = 0;
        Check(!TelegramMap.Shown(new Chat { id = 9, flags = Chat.Flags.left }), "a group you left is not listed");
        hello.ttl_period = 60;
        Equal(hello.date.AddSeconds(60), TelegramMap.Message(hello, sam, null, 1).Expires.Value, "disappearing time");
        Check(TelegramMap.Message(new MessageService { id = 1 }, sam, null, 1) == null, "joins and such are skipped");

        var chat = new TgChat { Key = "c9", Title = "Dog club", IsGroup = true, Unread = 1, Last = new TgMessage { Sender = "Sam", Text = "Woof", Date = now.AddMinutes(-1) } };
        Equal("Dog club, group, 1 unread message. Sam: Woof, 1 minute ago", TgText.Line(chat, now, TimeStyle.Ago), "one unread");
        chat.Unread = 2;
        Check(TgText.Line(chat, now, TimeStyle.Ago).Contains("2 unread messages"), "two unread");

        // Search results from all chats say which chat, unless the sender's name already does.
        var found = new TgMessage { ChatKey = "c9", ChatTitle = "Dog club", Sender = "Sam", Text = "Wordle 3/6", Date = now.AddMinutes(-1), ShowChat = true };
        Equal("Dog club. Sam: Wordle 3/6, 1 minute ago", TgText.Line(found, now, TimeStyle.Ago), "search result in a group");
        found.ChatKey = "u7"; found.ChatTitle = "Sam";
        Equal("Sam: Wordle 3/6, 1 minute ago", TgText.Line(found, now, TimeStyle.Ago), "search result from someone, in your chat with them");
        found.Mine = true;
        Equal("Sam. You: Wordle 3/6, 1 minute ago", TgText.Line(found, now, TimeStyle.Ago), "your own message found, says the chat");
        found.ShowChat = false;
        Equal("You: Wordle 3/6, 1 minute ago", TgText.Line(found, now, TimeStyle.Ago), "inside a chat, no chat name");

        // Finding people and groups: channels, you, and deleted accounts are left out; public groups can be joined.
        sam.username = "samlee";
        Equal("Sam Lee, @samlee", TgText.Line(TelegramMap.Found(sam, "u7", 1), now, TimeStyle.Ago), "found person");
        var foundNews = TelegramMap.Found(news, "s11", 1);
        Check(foundNews != null && foundNews.IsChannel && foundNews.CantPost, "channels are found, and can only be read");
        Check(TelegramMap.Found(sam, "u7", 7) == null, "you aren't offered");
        Check(TelegramMap.Found(new User { id = 8, flags = User.Flags.deleted }, "u8", 1) == null, "deleted accounts aren't offered");
        var open = new Channel { id = 13, title = "Wordle fans", username = "wordlefans", flags = Channel.Flags.megagroup | Channel.Flags.left };
        Equal("Wordle fans, @wordlefans, group, public, not joined", TgText.Line(TelegramMap.Found(open, "s13", 1), now, TimeStyle.Ago), "public group to join");
        Check(!TelegramMap.Found(big, "s12", 1).CanJoin, "a group you're in needs no joining");

        var buffer = new Timeline("tg:u7", "Sam");
        Func<int, Item> row = id => Item.Of(new TgMessage { Id = id });
        buffer.AddMessages(new[] { row(3), row(2) });
        buffer.AddMessages(new[] { row(1) });
        buffer.AddMessages(new[] { row(4), row(3) });
        Equal("4,3,2,1", string.Join(",", buffer.All.Select(i => i.Id)), "messages stay newest first, none twice");

        var list = new Timeline("telegram", "Telegram chats");
        list.SetChats(new[] { Item.Of(chat) });
        var first = list.All[0];
        list.SetChats(new[] { Item.Of(new TgChat { Key = "u7" }), Item.Of(new TgChat { Key = "c9" }) });
        Check(ReferenceEquals(first, list.All[1]), "a chat row is kept when the list is refreshed");

        // The library and its helpers load, and a connection can be set up and closed without signing in.
        using (var service = new TelegramService(new TelegramAccount { ApiId = 1, ApiHash = new string('a', 32), Phone = "+15550000000" }, a => { }))
            Check(service != null, "Telegram library loads");
    }
}
