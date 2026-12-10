// Tests for Telegram: how its messages become words, without talking to Telegram.

using System;
using System.Linq;
using BarkPark;
using TL;

static partial class Tests
{
    static void Telegram()
    {
        var now = new DateTime(2026, 1, 10, 12, 0, 0, DateTimeKind.Utc);
        var sam = new User { id = 7, first_name = "Sam", last_name = "Lee" };
        var dogs = new Chat { id = 9, title = "Dog club" };
        var news = new Channel { id = 11, title = "News", flags = Channel.Flags.broadcast };
        var big = new Channel { id = 12, title = "Big group", flags = Channel.Flags.megagroup };

        Check(TelegramMap.Shown(sam) && TelegramMap.Shown(dogs) && TelegramMap.Shown(big), "people and groups are shown");
        Check(!TelegramMap.Shown(news), "channels are left out");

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
        Check(TelegramMap.Found(news, "s11", 1) == null, "channels aren't offered");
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
