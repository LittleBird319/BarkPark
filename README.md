# Bark Park

A Mastodon client for Windows, made to work for everyone: screen reader users and sighted users alike.

## Download

Get the installer from the [latest release](https://github.com/LittleBird319/BarkPark/releases/latest): the file ending in `.exe`.
It isn't signed, so Windows may say it protected your PC. If you choose to run it, pick "More info" and then "Run anyway".

## Telegram guide

Bark Park can use Telegram as well as Mastodon. You need a Telegram account first, made in the official Telegram app on your phone.

### Signing in

1. In the main window, open the Telegram menu (Alt, then the Telegram menu) and choose "Sign in to Telegram".
2. Type your phone number, starting with + and the country code, such as +1 for the US and Canada. Then press Continue.
3. Telegram sends you a code, usually as a message inside your Telegram app (not always as a text message). Type it and press Continue.
4. If you've turned on two-step verification in Telegram, Bark Park asks for that password too.

That's all. You only do this once: Bark Park remembers the sign-in on this computer. To sign out, choose "Sign out of Telegram" in the Telegram menu. Bark Park also appears under Devices in your Telegram app, where you can remove it.

Problems: "That code isn't right" means a typing mistake; "That code has run out" means start again for a new code. If Telegram says to wait, it has had too many tries from your number, so wait as long as it says.

Building Bark Park yourself from this source? Your build asks for an api_id and api_hash as well. Get your own at my.telegram.org (API development tools), or put them in telegram-app.txt beside build.ps1 (api_id on line 1, api_hash on line 2) so your build asks only for the phone number.

### Getting around

- Ctrl+Shift+T goes to your Telegram chats, and back to Mastodon. Left and Right move between Telegram buffers.
- Enter opens a chat. Ctrl+P writes a message (Ctrl+Enter sends), Ctrl+R replies to the selected message, Ctrl+O loads older messages, Ctrl+U goes to the first unread.
- Ctrl+F searches messages, or finds people and groups.
- Ctrl+M plays or opens a voice message, picture, video or file; Enter plays voice messages right in the list. Ctrl+Shift+R records a voice message.
- Ctrl+E edits your message, Ctrl+B forwards, Ctrl+L reacts, Ctrl+T goes to the message a reply answers, Ctrl+I tells you about a person, Ctrl+V votes in a poll.
- Ctrl+Shift+M mutes a chat, Ctrl+Shift+I pins, Ctrl+Shift+L lists pins, Ctrl+Shift+N makes a group, Ctrl+Shift+G manages a group's members.
- Delete deletes a chat or leaves a group, Shift+Delete deletes one message, Ctrl+Shift+B blocks. Each asks first.
- Ctrl+Shift+O opens the topics of a group that has them. Each topic opens as a buffer of its own, and what you write there goes into that topic.
- Ctrl+Shift+J reports spam or abuse: the message you are on, the person who wrote it, or the whole chat or group. In a large group it can also ban the spammer and delete what they wrote.
- Group admins: Ctrl+Shift+G, then "Manage this person" bans, restricts for a while, lets someone send only text, chooses exactly what they may do, makes an admin with chosen powers, deletes everything they wrote or reports them as spam. "Group permissions" sets what every member may do, "Slow mode" sets the wait between messages, and "Topics on or off" divides the group into topics.
- Everything is also in the Telegram menu, and each version below says more.

## Version 3.16

- Signing in to Telegram asks for just your phone number again. Versions 3.11 to 3.15 also asked for an api_id and api_hash by mistake.
- Enter on a post with sound or video now opens the player and starts it, on Mastodon and Telegram. Shift+Enter reads the whole post or message. A post with a content warning still reads first.
- The player has a speed box (1x, 1.5x, 2x). Control+Left and Right go back and ahead 10 seconds, Control+Space pauses, Control+Shift+X changes speed, and Escape closes it. Sound keeps its normal pitch when faster; video may sound higher.
- Telegram voice messages now play in the player and no longer right in the list.
- Mentions: the full post now shows each @name@server, so a copied mention reaches the person on any server.
- A quote of someone on another server is checked again, so "not approved yet" goes away once their server says yes.

## Version 3.15
- A post that quotes a post that itself quotes another now shows both. Before, you heard only the first quote: if Josh quoted Liam and you quoted Josh, you heard your words and Josh's but not Liam's. Now you hear "Quoting Josh: what Josh said. Josh was quoting Liam: what Liam said." This goes down a few levels. If the inner post can't be loaded or shown, it says so.

## Version 3.14
- New Mastodon posts, notifications and messages now come in at once. Bark Park keeps a live connection to your server, which says "something new" the moment it happens, and the Home, Notifications and Messages buffers are fetched right away, with the same sounds and auto-read as before. The check every minute is still there for the other buffers, such as lists and the local timeline, and as a back-up if the live connection drops. Telegram already came in at once. "Fetch new posts by itself" in Options turns both off.

## Version 3.13
- More keys that work in any program: there is now one for everything the window can do, including the View and Options switches, signing in and out, and moving buffers (about 90 in all; only keys a normal keyboard has). Windows+Control+Alt plus 1 to 9 goes to a buffer, S boosts, L favorites, K bookmarks, Q quotes, E edits, F follows, M mutes, F5 refreshes, F3 searches, C opens your Telegram chats, Insert records a voice message, and more. Help lists them all, and each can be changed or turned off in Options, "Choose the keys for any program". A window a key opens comes to the front, and when you are done you are back in the program you were in.
- Help is now a web page with headings, so you can move through it with H in your screen reader. F1 opens it.
- Telegram groups with topics (Shane, Munchkin Bear asked): Ctrl+Shift+O lists the topics and opens one as a buffer; you can make, rename, close and pin topics if you are an admin.
- Telegram reporting (Ctrl+Shift+J): report a message, a person, a group or channel, or a spammer in a large group, with Telegram's own questions. The spammer choice also bans them and deletes what they wrote.
- Telegram group admin tools, in Ctrl+Shift+G: ban and let back in, restrict a person for an hour, a day, a week or for good, choose exactly what a person may do, make an admin with chosen powers or take admin away, delete everything a person wrote, set what every member may do, slow mode, and topics on or off. Bans and limits for one person need a large group; Telegram says if it needs an admin.

## Version 3.12
- Fixed: the keys that work in any program did nothing until you changed a setting. They now work as soon as Bark Park opens. If Windows or another program already uses one of them, Bark Park says so at start.

## Version 3.11
- Bark Park now stays hidden when it opens, with a tray icon (by the clock). Chris Reagan asked for this. Press Windows+Control+Alt+B from any program to show or hide the window, or use the tray icon, or start Bark Park again. The close button hides the window instead of ending Bark Park: choose Exit in the Account menu, or on the tray icon, to end it. If you'd like the window open as before, turn on "Keep the Bark Park window open" in Settings (Control+Shift+S) or the Options menu.
- Keys that work in any program, with the window hidden or not: Windows+Control+Alt plus Down arrow and Up arrow for the next and previous post (it is spoken), Right arrow and Left arrow for the next and previous buffer, N to write a new post and R to reply. The writing window comes to the front, and when you send or cancel you are back in the program you were in.
- Change any of the keys, or turn one off, in Options, "Choose the keys for any program" (also in Settings). Each key is a list and tick boxes, so there's nothing to press. If Windows or another program already uses a key, Bark Park says which. "Keys that work in any program" in Options turns them all off.
- While the window is hidden, Bark Park speaks straight to NVDA or JAWS. With another screen reader, it uses the Windows voice. NVDA's controller client files come with Bark Park (see "Other software notices").
- Only one Bark Park runs at a time: starting a second shows the first.

## Version 3.10
- Start with Windows: in the Options menu, "Start Bark Park with Windows" opens Bark Park when you sign in to Windows. It is also in Settings (Control+Shift+S). It is off unless you turn it on, and uninstalling Bark Park removes it.
- Buffers set to start empty, such as Home: if nothing new has come in by the time you go to one (or when Bark Park opens on it), it shows the posts it put away, instead of being blank.
- Fixed: in a buffer set to start empty, such as Home, Ctrl+O (older posts) skipped the posts that were put away when Bark Park opened, leaving a gap of hours or days. Now it brings those back first, then carries on further back. The same goes after clearing a buffer with Ctrl+Delete.

## Version 3.9
- Ctrl+A selects all the words when you're reading a post or message (after pressing Enter on it), so Ctrl+C copies the whole thing. It works in the writing windows and other text boxes too. In the list, Ctrl+A still turns auto-read on or off.
- Telegram sign-in now asks only for your phone number. Before, it asked for an api_id and api_hash, which people shouldn't need. If you're already signed in, nothing changes. See the Telegram guide above.
- Fixed: signing in to Telegram could, now and then, stop with "setClientDHparamsAnswer.new_nonce_hashN mismatch". Bark Park now quietly starts the connection again.

## Version 3.8

- Telegram replies say who they answer: "Sam, replying to Ann: Me too", or "replying to you". The full message says what was said. Ctrl+T goes to the message a reply answers, loading older messages if needed.
- Telegram: Ctrl+Shift+M mutes the chat for 1 hour, 8 hours, 2 days or until you unmute it, or unmutes it. Muted chats make no sound except when someone mentions or replies to you; a mute for a while ends by itself.
- Telegram polls read like Mastodon's: the question and answers, and the counts once you've voted. Ctrl+V votes, or shows the results in a text box once you've voted or the poll is closed. Quiz answers say which is right, once you can see the results.
- Telegram: Ctrl+Shift+R records a voice message with your default microphone. Record, Stop, Listen back, then Send, or record again; inside a chat you can send it as a reply to the selected message. It goes as a real voice message, which plays in every Telegram app. Continue recording adds to the end of what you've recorded, as often as you like, and it all goes as one voice message.
- Telegram: Enter on a voice message or sound plays it right in the list, with no window. Enter again pauses and resumes; Escape stops. You can arrow around while it plays. Enter on a picture, video or file opens it as Ctrl+M does. Ctrl+M still opens the player, with its volume and position controls.
- Telegram: read receipts. Your own messages say "not seen yet" until someone in the chat reads them, and stop saying it as soon as they do.
- Telegram: Ctrl+U goes to the first message that was unread when you came to a chat, fetching older messages if needed.
- Telegram: Ctrl+I tells you about a person: username, phone if they share it, when they were last online, bio, birthday, and how many groups you share. It works on the person who wrote the selected message, or the person a chat is with.
- Telegram: drafts. Close the writing window without sending and your words are kept as the chat's draft, on all your devices, as in Telegram's apps. The chat list says "Draft:" with the words, and the next Ctrl+P carries on where you left off. Erase the words and close to remove it.
- Telegram: channels. Channels now appear with your chats. Telegram requires apps that show channels to show its sponsored messages, so a channel can have one after its newest post. It says "Sponsored" first, and Enter asks before opening where it leads. Only a channel's admins can post in it.
- Telegram: voice message speed. Ctrl+Shift+X (also in the Telegram menu) moves between 1x, 1.5x and 2x, and Bark Park remembers it. Voices keep their own pitch, as in Telegram's apps. While a voice message plays, it carries on from the same moment at the new speed. Music and other sound always play at normal speed.

## Version 3.7

- Fixed: moving between buffers with Left and Right said the buffer you were leaving before the one you moved to, in Mastodon and Telegram. Now you only hear where you are.

## Version 3.6

- Telegram: send pictures and files. While writing a message, Attach a file (Alt+A) adds one, and your words go under it; they can be left empty. Pictures go as pictures, anything else as a file, up to 2 GB. Press it again to take the file away.
- Telegram: Ctrl+E edits a message you sent, or the words under your picture or file. Edited messages say "edited", yours and other people's.
- Telegram: Ctrl+B forwards the selected message to another chat, chosen from your chats ("Don't forward" comes first). Forwarded messages say who first wrote them.
- Telegram: Ctrl+L reacts to the selected message: thumbs up, heart, laughing and 20 more, by name. Choosing yours again, or "Take back your reaction", removes it. Messages say their reactions, most first, with yours marked, and they update as people react.
- Telegram: a new dog sound plays when someone reacts to one of your messages (not for your own reactions, and not in muted chats). It can be changed in the sound choices like the others.
- Auto-read is now Ctrl+Shift+A, because screen readers say "select all" for Ctrl+A. Ctrl+A still works. It works in Telegram chats and the chats list as well as Mastodon.

- Telegram: Shift+Delete deletes the selected message (also "Delete this message" in the Telegram menu). It asks how, offering only what Telegram allows: in a chat with a person, for both of you or just you; in a small group, for everyone or just you; in a large group, for everyone (other people's messages need a group admin). "Don't delete" comes first, so Enter straight away keeps the message. Works in search results too.

## Version 3.5

- Telegram: the Delete key deletes a chat without blocking anyone, from the chats list or inside the chat (also "Delete chat or leave group" in the Telegram menu). For a person, your copy of the chat is deleted and they keep theirs. For a group, you leave it and it goes from your chats. It always asks first, with No chosen, since it can't be undone. Saved Messages is never deleted.

## Version 3.4

- Fixed: Telegram and Mastodon are kept apart. In Telegram, Left and Right, the buffer list (now called "Telegram buffers") and moving buffers only show Telegram; in Mastodon, only Mastodon. Ctrl+Shift+T is the way across, and it remembers where you were on each side.
- In Telegram, keys that open Mastodon buffers (Ctrl+1 to 9, hashtags, lists) say to press Ctrl+Shift+T first instead of jumping across.
- Telegram search: Ctrl+F in Telegram searches messages in all your chats or in the chat you're in, or finds people and groups by name or @username. Results open in their own Telegram buffer; Enter opens the chat, right at the message. Ctrl+P and Ctrl+R work on results too. Public groups you find can be joined. Channels aren't shown, as elsewhere in Bark Park.

## Version 3.3

- Telegram has its own dog sounds, so you can tell it from Mastodon by ear: a tiny yip for a private chat, two dogs for a group, a big woof when someone mentions or replies to you in a group, and panting when your message is sent.
- Arrowing onto a Telegram voice message, or a message with a picture, audio, video or file, plays its own Telegram sound.
- Every Telegram sound can be changed or turned off in "Choose sounds".

## Version 3.2

- Poll results (Ctrl+V on a poll that's closed, yours, or that you've voted in) open in a read-only text box you can arrow through line by line, instead of a message box: the question, then each answer on its own line, then the totals. Escape closes it.
- Polls now say how many votes each answer got as well as its percentage, in the results, the list and the full post: "Dogs: 12 votes, 60 percent". In polls where people can pick more than one answer, the total says both, like "31 votes from 20 people".

## Version 3.1

- Fixed: a quoted post now reads as "Quoting Sam: what Sam said", in the list and in the full post, instead of "RE:" and a web address. If it can't be shown, Bark Park says so.
- Settings window: Ctrl+Shift+S.
- New choices: start where you left off, hide boosts, and remove emojis from posts and names (also in the View menu).
- Telegram: Ctrl+M plays voice messages, audio and video, shows pictures, and saves other files to Downloads. Messages with media, and voice messages, have their own sounds.
- Telegram groups: Ctrl+Shift+N makes one; Ctrl+Shift+G shows the members and lets you add, remove, make admins, rename and leave.
- Telegram pins: Ctrl+Shift+I pins or unpins, Ctrl+Shift+L lists pinned messages.
- Telegram blocking: Ctrl+Shift+B asks, then blocks and deletes your copy of the chat. Ctrl+Shift+U lists blocked people, to unblock.
- Ctrl+Shift+T now goes both ways: to your Telegram chats, and from Telegram back to the Mastodon buffer you were in.
- Safety: files fetched for playing are only ever saved as picture, sound or video files.
- Fixed: Ctrl+Shift+H no longer always hides the person. It asks what to filter: type a word or phrase (like Wordle), pick one of the post's hashtags, or pick the person. Choose it again to unhide. Ctrl+Shift+U now lists hidden words and hashtags too, so you can undo them.

## Version 3.0

- Telegram, first part. Sign in from the new Telegram menu with your own api_id and api_hash from my.telegram.org. Your chats (people, bots and groups) are in the "Telegram chats" buffer (Ctrl+Shift+T). Enter opens a chat, Ctrl+P writes to it, Ctrl+R replies, Ctrl+O loads older messages. New messages arrive by themselves, and Ctrl+A reads them aloud.
- Not yet: playing or sending voice messages, audio, video and pictures, and channels.
- Bark Park uses the Telegram API and is part of the Telegram ecosystem. It is not made by Telegram.

## Version 2.3

- New keys for the person on the selected row: Ctrl+Shift+F follows or unfollows, Ctrl+Shift+B blocks or unblocks (it asks before blocking), Ctrl+Shift+M mutes or unmutes, and Ctrl+Shift+H filters (hides) or unfilters. On a boost, Bark Park asks which person.
- Ctrl+Shift+U lists everyone you have blocked, muted or filtered, so you can undo it after their posts are gone.

## Version 2.2

- Pictures now show inside the list, under their posts, so scrolling the list is like scrolling a feed (up to three per post, videos get a play mark). Turn this off with "Pictures in the list" in Options. The picture box beside the full post is used only for the dog in fun mode.
- Fixed: in the menu bar, Left and Right now move from menu to menu straight away. Before, they changed buffers until you had opened a menu with Up or Down.

## Version 2.1

- F1 opens the list of keyboard keys as a text file (Keyboard keys.txt, in the Bark Park folder in AppData), one key and what it does on each line, instead of a message box. Close the window to come back.

## Version 2.0

- Audio and video now play with Windows' media command interface instead of the WPF player, which would not start on some computers. The file is fetched to a temporary folder first. If Windows can't play it, the default player on the computer opens it.
- Bark Park always opens on your home buffer, even if you have moved it down the list.

## Version 1.9

- Posts that quote another post by linking to it now show the original post's words in place of the web address ("Quoting Sam: ..."), in the list and in the full post. If the original can't be fetched, the web address stays.
- Playing an attachment that the server hasn't finished processing now says so, instead of showing an error. Bark Park also asks the server again for a file's address before opening the player, and writes any problem to errors.txt in its AppData folder.

## Version 1.8

- Posts with media have their own sounds: a camera shutter for pictures, a music box for audio, a clapperboard for video. They play once when you arrow onto the post. Change or silence each in Options, Choose sounds.
- Follow requests: if your account is locked, accept or decline people from the Buffers menu.
- Quote posts (Ctrl+Q), on servers that support them (Mastodon 4.5 and newer).
- Make and change lists from the Buffers menu, and add someone to a list from About this person.
- Edit your profile from the Account menu: name, bio, details, pictures, and whether people must ask to follow you.
- Any buffer can start empty each time, so only new things show (Buffers menu).
- View menu: bigger text, and high contrast white on black.
- Fun mode shows a cartoon dog. Bark Park has a paw print icon.

## Version 1.7

- Polls: they're read with the post, Ctrl+V votes or shows results, and you can add one when writing.

## Version 1.6

- Ctrl+Shift+P switches between public and private (followers only), while you write.
- On your own post, Ctrl+Shift+P deletes it and posts it again with the other setting, after asking.

## Version 1.5

- Edit your own posts (Ctrl+E) and delete them (Delete key).
- Move buffers up and down the list (Shift+Left and Shift+Right). The order is remembered.

## Version 1.4

- Fixed: screen readers announced the last buffer (such as Direct messages) when you switched to another one.

## Version 1.3

- Bark Park now looks for a new version each time it opens, and asks before installing it.
  You can turn this off in Options.

## Version 1.2

- New sounds: a swish when your post is sent, and a dog's squeaky toy for other notifications.

## Version 1.1

- Posts now say which app they came from, when your server shares it. Turn this off in the View menu.

## Version 1.0

- Every buffer now updates by itself once a minute, including conversations and searches.
  Turn "Get new posts automatically" off in Options to stop this.

## Version 0.9

- New sounds: a little bell for new posts, a screen door for opening and dismissing buffers,
  and a dog lapping water when you get new or older things.

## Version 0.8

- Menu choices now say whether they are on or off, or selected or not selected.

## Version 0.7

- Dog sounds now come with Bark Park for opening, mentions, direct messages, favorites and errors.
  A dog sound you already have in your Windows Media folder is still used first.

## Version 0.6

- Boosting a post now plays a real hound howl, which comes with Bark Park (public domain; see sounds/CREDITS.txt).

## Version 0.5

- Post, reply, boost, favorite and bookmark, with content warnings, visibility and attachments.
- Buffers: Home, Mentions, Notifications, Direct messages, Local, Federated, Favorites, Bookmarks, Sent,
  Following, Followers, lists, hashtags, people, conversations and search.
- Filters for words, hashtags, people, servers, boosts, replies and media with no description.
- Auto-read for chosen buffers. Fun mode with dog words. Choose your own sound for each event. Pictures and a media player.
- Newest on top or bottom; relative time, clock time, or both.
- Check for updates from the Help menu.

Press F1 in Bark Park for the list of keys.

## Building

Run `./build.sh` (needs Mono and NSIS). The installer is written to `dist/`.
