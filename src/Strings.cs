// Bark Park - every word the app shows or says is here, so it can be changed or translated in one place.
// Counts always use Count(), so one is never plural ("1 post", "2 posts").

namespace BarkPark
{
    static class S
    {
        public const string AppName = "Bark Park";

        /// <summary>Fun mode uses dog words.</summary>
        public static bool Fun;
        static string F(string plain, string fun) { return Fun ? fun : plain; }

        public static string Count(long n, string one, string many) { return n + " " + (n == 1 ? one : many); }

        public const string Welcome = "Welcome to Bark Park. You're not signed in. Press Control+N to sign in to Mastodon.";
        public const string PostText = "Full post";
        public const string BufferList = "Buffers";
        public const string TgBufferList = "Telegram buffers";
        public const string TgSearchTitle = "Search Telegram";
        public const string TgSearchAll = "Messages in all chats";
        public static string TgSearchIn(string chat) { return "Messages in " + chat; }
        public const string TgSearchPeople = "People and groups, by name or @username";
        public static string TgSearchBuffer(string words, string chat) { return "Telegram search: " + words + (chat == null ? "" : ", in " + chat); }
        public static string TgFindBuffer(string words) { return "Telegram people and groups: " + words; }
        public const string TgSearching = "Searching.";
        public const string TgFoundNothing = "Nothing found.";
        public const string TgNotJoined = "public, not joined";
        public static string TgJoinQuestion(string group) { return "Join " + group + "? Then you can read and write in it."; }
        public static string TgJoined(string group) { return "Joined " + group + "."; }
        public const string TgGoBackFirst = "You're in Telegram. Press Control+Shift+T to go back to Mastodon first.";

        public const string MenuAccount = "&Account";
        public const string MenuSignIn = "Sign &in...";
        public const string MenuSignOut = "Sign &out...";
        public const string MenuExit = "E&xit";
        public const string MenuPost = "&Post";
        public static string MenuNew { get { return F("&New post...", "&New bark..."); } }
        public const string MenuReply = "&Reply...";
        public static string MenuBoost { get { return F("&Boost or undo", "&Howl (boost) or undo"); } }
        public static string MenuFavorite { get { return F("&Favorite or undo", "&Pawprint (favorite) or undo"); } }
        public const string MenuBookmark = "Book&mark or undo";
        public const string MenuThread = "Show &conversation";
        public const string MenuPerson = "&About this person...";
        public const string MenuEdit = "&Edit my post...";
        public const string MenuDelete = "&Delete my post...";
        public const string MenuMoveUp = "Move this buffer &up";
        public const string MenuMoveDown = "Move this buffer do&wn";
        public const string EditTitle = "Edit your post";
        public const string SaveButton = "&Save changes";
        public const string Saving = "Saving.";
        public const string Saved = "Post changed.";
        public const string Deleted = "Post deleted.";
        public const string NotYourPost = "That isn't your post.";
        public const string CannotEditPoll = "Bark Park can't edit a post with a poll yet. You can still delete it.";
        public static string DeleteQuestion(string words) { return "Delete this post for good?" + (words.Length > 0 ? "\r\n\r\n" + words : ""); }
        public static string AlreadyAttached(string type) { return "Attached " + (type == "gifv" ? "animation" : type == "unknown" || type == null ? "file" : type); }
        public const string AlreadyFirst = "Already at the top.";
        public const string AlreadyLast = "Already at the bottom.";
        public static string Moved(string title, int place, int all) { return title + " moved. Now " + place + " of " + all + "."; }
        public const string MenuSwitch = "&Switch public or private...";
        public static string Who(string code) { return code == "private" ? "private, followers only" : "public"; }
        public static string NowWho(string code) { return code == "private" ? "Private, followers only." : "Public."; }
        public const string NoSwitchWhileEditing = "Who can see a post can't be changed by editing it. Close this window, then press Control+Shift+P on the post.";
        public const string NoSwitchDirect = "This is a direct message, so it stays that way.";
        public const string NoSwitchPoll = "This post has a poll, and posting it again would lose the votes. You can delete it with the Delete key.";
        public const string NoSwitchQuote = "This post quotes another one, and Bark Park can't post a quote again yet. You can delete it with the Delete key.";
        public static string SwitchQuestion(string to, string words)
        {
            return "Delete this post and post it again as " + Who(to) + "?\r\n\r\n" +
                "The new copy has a new time and no favorites, boosts or replies." +
                (to == "private" ? " People may already have seen the public one." : " Everyone will be able to see it.") +
                (words.Length > 0 ? "\r\n\r\n" + words : "");
        }
        public static string Reposted(string to) { return "Posted again as " + Who(to) + "."; }
        public const string SwitchFailed = "The old post is deleted, but the new one didn't go out. Your words will open in a new post window so you can try again.\r\n\r\n";
        public const string MenuVote = "Vo&te in a poll, or see results...";
        public const string AddPollButton = "Add a po&ll...";
        public static string ChangePollButton(int n) { return "Change po&ll (" + Count(n, "answer", "answers") + ")..."; }
        public const string PollTitle = "Poll";
        public static string PollAnswer(int n) { return "Answer " + n + (n > 2 ? " (optional)" : "") + ":"; }
        public const string PollLengthLabel = "Poll &runs for:";
        public static string PollLength(int seconds)
        {
            return seconds >= 86400 ? Count(seconds / 86400, "day", "days")
                : seconds >= 3600 ? Count(seconds / 3600, "hour", "hours") : Count(seconds / 60, "minute", "minutes");
        }
        public const string PollMultiple = "People can pick &more than one answer";
        public const string PollRemove = "Remo&ve poll";
        public static string PollAdded(int n) { return "Poll added with " + Count(n, "answer", "answers") + "."; }
        public const string PollRemoved = "Poll removed.";
        public const string PollNeedsTwo = "A poll needs at least two answers.";
        public const string PollSame = "Two answers are the same. Make each one different.";
        public const string PollNeedsQuestion = "Write your question in the message first.";
        public const string PollOrFiles = "A post can have attachments or a poll, not both.";
        public const string VoteTitle = "Vote in this poll";
        public const string VoteLabel = "Answers, pick one:";
        public const string VoteButton = "&Vote";
        public const string PickFirst = "Pick an answer first.";
        public const string Voted = "Voted.";
        public const string ResultsTitle = "Poll results";
        public const string NoPollHere = "This post has no poll.";
        public const string MenuRequests = "Follow &requests...";
        public const string RequestsTitle = "People asking to follow you";
        public const string NoRequests = "Nobody is waiting to follow you.";
        public const string AcceptRequest = "Accept: let them follow you";
        public const string DeclineRequest = "Decline";
        public static string Accepted(string who) { return who + " can now follow you."; }
        public static string Declined(string who) { return "Declined " + who + "."; }
        // lists
        public const string MenuManageLists = "&Make and change lists...";
        public const string ManageListsTitle = "Your lists";
        public const string ListNew = "Make a new list";
        public const string ListNameLabel = "List &name:";
        public static string ListMade(string t) { return "List " + t + " made."; }
        public const string ListOpen = "Open this list";
        public const string ListMembers = "See who is on it, or take someone off";
        public const string ListAddPerson = "Add someone from the people you follow";
        public const string ListRename = "Rename it";
        public const string ListDelete = "Delete it";
        public static string ListEmpty(string t) { return "Nobody is on " + t + " yet."; }
        public static string ListMembersTitle(string t) { return "On " + t + ". Choose someone to take off."; }
        public static string RemoveFromListQuestion(string who, string list) { return "Take " + who + " off " + list + "?"; }
        public static string RemovedFromList(string who, string list) { return who + " is off " + list + "."; }
        public static string ListRenamed(string t) { return "Renamed to " + t + "."; }
        public static string DeleteListQuestion(string t) { return "Delete the list " + t + "? The people on it stay followed."; }
        public static string ListDeleted(string t) { return t + " deleted."; }
        public const string ListAddPersonTitle = "Add someone to the list";
        public const string ListFindLabel = "Part of their &name or username:";
        public const string NoOneFollowedMatches = "Nobody you follow matches that. A list can only hold people you follow.";
        public static string AddedToList(string who, string list) { return who + " added to " + list + "."; }
        public const string NoListsYet = "You don't have any lists yet. Make one from the Buffers menu.";
        public static string AddToWhichList(string who) { return "Add " + who + " to which list?"; }
        public const string PersonToList = "Add to a list";
        // profile
        public const string MenuProfile = "Edit my &profile...";
        public const string ProfileTitle = "Your profile";
        public const string ProfileName = "&Name:";
        public const string ProfileBio = "&About you:";
        public const string ProfileLocked = "&People must ask before they follow me";
        public static string ProfileFieldLabel(int n) { return "Detail " + n + " label, such as Website:"; }
        public static string ProfileFieldValue(int n) { return "Detail " + n + " text:"; }
        public const string ProfileAvatar = "Choose a profile pic&ture...";
        public const string ProfileHeader = "Choose a &header picture...";
        public static string ProfileAvatarChosen(string f) { return "Profile picture: " + f + "..."; }
        public static string ProfileHeaderChosen(string f) { return "Header picture: " + f + "..."; }
        public static string PictureChosen(string f) { return "Chosen: " + f + "."; }
        public const string ProfileSaved = "Profile saved.";
        // quotes
        public const string MenuQuote = "&Quote this post...";
        public const string NoQuotes = "Your server doesn't support quote posts yet.";
        public const string NoQuoteDirect = "A direct message can't be quoted.";
        public static string QuoteTitle(string who) { return "Quote " + who; }
        public static string Quoting(string who) { return "Quoting " + who; }
        public static string WasQuoting(string who) { return who + " was quoting"; }
        public static string WasQuotingNothing(string who, string state)
        {
            return who + " was quoting " + (state == "pending" ? "a post whose quote is not approved yet" : state == "accepted" ? "a post that couldn't be loaded" : "a post that can't be shown");
        }
        public const string QuotePending = "Quoting a post. The other server has not approved the quote yet";
        public const string QuoteGone = "Quoting a post that can't be shown";
        public const string QuoteNotLoaded = "Quoting a post that couldn't be loaded";
        public const string SpeedLabel = "S&peed:";
        public const string SpeedNotHere = "This one can't be played faster.";
        public const string NothingPlaying = "Nothing is playing.";
        public static string PlayingAt(string speed) { return "Speed " + speed + "."; }
        public const string OnlyEmojis = "(only emojis)";
        // starting empty
        public const string MenuClearStart = "Start this buffer em&pty each time";
        public const string ClearStartName = "Start empty for ";
        // looks
        public const string MenuTextNormal = "Text size: normal";
        public const string MenuTextLarger = "Text size: larger";
        public const string MenuTextLargest = "Text size: largest";
        public const string MenuContrast = "High contrast (white on black)";
        public const string DogHappy = "A happy cartoon dog";
        public const string DogSleepy = "A sleepy cartoon dog. Nothing here yet.";
        public const string MenuHashtag = "Follow or open a &hashtag...";
        public const string MenuMedia = "Play or &view attachments...";
        public const string MenuOpen = "Open in &web browser";
        public const string MenuBuffers = "&Buffers";
        public static string MenuRefresh { get { return F("&Get new posts", "&Fetch new posts"); } }
        public const string MenuOlder = "Load &older";
        public const string MenuAutoRead = "&Auto-read this buffer";
        public const string MenuDismiss = "&Dismiss this buffer";
        public const string MenuClear = "&Clear this buffer";
        public const string MenuLists = "Open a &list...";
        public const string MenuFollowedTags = "Followed hash&tags...";
        public static string MenuSearch { get { return F("&Search...", "&Sniff out (search)..."); } }
        public const string StateOn = ", on";
        public const string StateOff = ", off";
        public const string StateChosen = ", selected";
        public const string StateNotChosen = ", not selected";
        public const string MenuView = "&View";
        public const string MenuShowApp = "Show which &app posted";
        public const string MenuNewestTop = "Newest posts on &top";
        public const string MenuNewestBottom = "Newest posts at the &bottom";
        public const string NowNewestTop = "Newest posts are now on top.";
        public const string NowNewestBottom = "Newest posts are now at the bottom.";
        public const string MenuTimeAgo = "&Relative time, such as 4 hours ago";
        public const string MenuTimeClock = "&Clock time and date, such as 11:30 PM";
        public const string MenuTimeBoth = "Bot&h clock time and relative time";
        public const string NowTimeAgo = "Posts now show relative time.";
        public const string NowTimeClock = "Posts now show clock time and date.";
        public const string NowTimeBoth = "Posts now show both clock time and relative time.";
        public const string MenuOptions = "&Options";
        public const string MenuFilters = "&Filters...";
        public const string MenuAutoFetch = "Get new posts &automatically";
        public const string MenuFun = "F&un mode (dog words)";
        public const string MenuSounds = "&Sounds";
        public const string MenuChooseSounds = "&Choose sounds...";
        public const string SoundsTitle = "Choose sounds";
        public const string SoundsList = "&Events:";
        public const string SoundPlay = "&Play";
        public const string SoundPick = "&Choose a file...";
        public const string SoundNone = "&No sound";
        public const string SoundUsual = "&Usual sound";
        public const string SoundCannot = "That sound couldn't be played.";
        public const string MenuSoundFolder = "Open my sounds f&older";
        public const string MenuPictures = "Show &pictures";
        public const string PictureLoading = "Loading picture...";
        public const string PictureMissing = "Picture not available";
        public const string MenuInlinePictures = "Pictures in the &list, under their posts";
        public const string MenuCheckAtStart = "Check for updates when Bar&k Park opens";
        public const string MenuStartWithWindows = "Start Bark Park with &Windows";
        public const string MenuKeepOpen = "Keep the window &open";
        public const string MenuGlobalKeys = "Keys that work in any &program";
        public const string MenuChooseKeys = "Choose the keys for any p&rogram...";
        public const string MenuHelp = "&Help";
        public const string MenuKeys = "&Help and keyboard keys";
        public const string MenuUpdate = "Check for &updates";
        public const string MenuAbout = "&About Bark Park";
        public static string On(string what) { return what + " on."; }
        public static string Off(string what) { return what + " off."; }

        public static string BufferTitle(string kind)
        {
            switch (kind)
            {
                case "home": return F("Home", "Home yard");
                case "mentions": return F("Mentions", "Barks at you");
                case "notifications": return "Notifications";
                case "messages": return F("Direct messages", "Whispers (direct messages)");
                case "local": return F("Local", "Neighborhood (local)");
                case "federated": return F("Federated", "Whole park (federated)");
                case "favorites": return F("Favorites", "Pawprints (favorites)");
                case "bookmarks": return F("Bookmarks", "Buried bones (bookmarks)");
                case "sent": return F("Sent", "My barks (sent)");
                case "telegram": return "Telegram chats";
                case "following": return F("Following", "Your Pack (following)");
                case "followers": return F("Followers", "Pack Members (followers)");
                default: return kind;
            }
        }
        public static string SwitchedTo(string title, int count) { return title + ", " + Count(count, "item", "items") + "."; }
        public static string Dismissed(string title) { return title + " dismissed."; }
        public const string CannotDismissHome = "Home stays open.";
        public static string Cleared(string title) { return title + " cleared."; }

        public static string Happened(string type)
        {
            switch (type)
            {
                case "mention": return F("mentioned you", "barked at you");
                case "reblog": return F("boosted your post", "howled your bark");
                case "favourite": return F("favorited your post", "left a pawprint on your post");
                case "follow": return F("followed you", "joined your pack");
                case "follow_request": return "asked to follow you";
                case "poll": return "has a poll that ended";
                case "update": return "edited a post";
                case "status": return "posted";
                default: return "sent a notification";
            }
        }

        public const string NewPostTitle = "New post";
        public static string ReplyTitle(string who) { return "Reply to " + who; }
        public const string PostLabel = "&Message:";
        public const string WarningLabel = "Content &warning (leave empty for none):";
        public const string VisibilityLabel = "&Who can see it:";
        public static readonly string[] Visibilities = { "Public", "Quiet public (not in public timelines)", "Followers only", "Only people mentioned (direct message)" };
        public const string AttachmentsLabel = "Attach&ments:";
        public const string AttachButton = "&Attach a file...";
        public const string RemoveButton = "&Remove attachment";
        public const string SendButton = "&Post";
        public const string DescribePrompt = "Describe this file for people who can't see or hear it:";
        public const string DiscardQuestion = "Throw away what you've written?";
        public const string TooManyFiles = "A post can have up to 4 attachments.";
        public const string NothingToPost = "Write something or attach a file first.";
        public const string Posting = "Posting.";
        public const string Posted = "Posted.";

        // ---- hidden window and keys that work in any program ----
        public const string TrayShow = "&Show Bark Park";
        public const string TrayNewPost = "&New post";
        public const string TrayExit = "E&xit";
        public const string WindowHidden = "Bark Park is still running, hidden. Use its show key or the tray icon to bring it back.";
        public static string RunningHidden(string showKey) { return "Bark Park is running. " + showKey + " shows its window."; }
        public const string HkTitle = "Keys for any program";
        public const string HkAction = "&What the key does";
        public const string HkKey = "&Key";
        public const string HkOff = "&Turn this key off";
        public const string HkWin = "&Windows key";
        public const string HkCtrl = "&Control";
        public const string HkAlt = "&Alt";
        public const string HkShift = "&Shift";
        public const string HkReset = "&Standard keys";
        public const string HkAll = "All the keys";
        public const string HkOffWord = "off";
        public const string HkBusy = "Finish with the open Bark Park window first.";
        public const string HkTop = "Top of the list.";
        public const string HkEnd = "End of the list.";
        public const string KeysReady = "Keys saved.";
        public static string HkNoBuffer(int n) { return "There is no buffer number " + n + "."; }
        public static string HkName(string action)
        {
            switch (action)
            {
                case "showhide": return "Show or hide the Bark Park window";
                case "nextpost": return "Next post";
                case "prevpost": return "Previous post";
                case "nextbuffer": return "Next buffer";
                case "prevbuffer": return "Previous buffer";
                case "newpost": return "Write a new post";
                case "reply": return "Reply to the post";
                case "firstpost": return "First post in the buffer";
                case "lastpost": return "Last post in the buffer";
                case "readpost": return "Read the post in full";
                case "boost": return "Boost the post, or forward the message";
                case "favorite": return "Favorite the post, or react to the message";
                case "bookmark": return "Bookmark the post";
                case "quote": return "Quote the post";
                case "edit": return "Edit your post or message";
                case "deletepost": return "Delete your post, or the chat";
                case "deletemessage": return "Delete the Telegram message";
                case "vote": return "Vote in the poll";
                case "thread": return "Open the conversation, or go to the message replied to";
                case "person": return "About this person";
                case "follow": return "Follow or unfollow this person";
                case "block": return "Block or unblock this person";
                case "mute": return "Mute or unmute this person or chat";
                case "filterperson": return "Hide or show this person in the buffer";
                case "hiddenpeople": return "People hidden in the buffer";
                case "hashtags": return "Hashtags in the post";
                case "media": return "Pictures, video and sound in the post";
                case "openbrowser": return "Open the post in the web browser";
                case "visibility": return "Change who can see your post";
                case "search": return "Search";
                case "refresh": return "Refresh the buffer";
                case "older": return "Load older posts";
                case "autoread": return "Read new posts aloud in this buffer, on or off";
                case "dismiss": return "Close this buffer";
                case "clearbuffer": return "Clear this buffer";
                case "lists": return "Open a list";
                case "managelists": return "Manage your lists";
                case "followedtags": return "Followed hashtags";
                case "requests": return "Follow requests";
                case "settings": return "Settings";
                case "choosekeys": return "Choose the keys that work in any program";
                case "help": return "Help and keyboard keys";
                case "quit": return "Exit Bark Park";
                case "tgchats": return "Telegram chats";
                case "tgvoice": return "Record a Telegram voice message";
                case "tgspeed": return "Change the playing speed of Telegram voice messages";
                case "tgfirstunread": return "Go to the first unread Telegram message";
                case "tgpin": return "Pin or unpin the Telegram message";
                case "tgpinned": return "Show the pinned Telegram messages";
                case "tggroup": return "Telegram group: members and settings";
                case "tgblocked": return "Telegram: people you have blocked";
                case "tgstop": return "Stop the sound or video that is playing";
                case "signin": return "Sign in to Mastodon";
                case "profile": return "Edit your Mastodon profile";
                case "signout": return "Sign out of Mastodon";
                case "tgsignin": return "Sign in to Telegram";
                case "tgsignout": return "Sign out of Telegram";
                case "moveup": return "Move this buffer up the list";
                case "movedown": return "Move this buffer down the list";
                case "startempty": return "Start this buffer empty, on or off";
                case "neworder": return "Newest posts at the top or at the bottom";
                case "times": return "Change how times are shown";
                case "hideboosts": return "Hide boosts, on or off";
                case "noemojis": return "Hide emojis, on or off";
                case "showapp": return "Say which app a post was sent with, on or off";
                case "textsize": return "Change the text size";
                case "contrast": return "High contrast, on or off";
                case "sounds": return "Sounds, on or off";
                case "pictures": return "Pictures, on or off";
                case "inlinepictures": return "Pictures inside posts, on or off";
                case "fun": return "Fun mode, on or off";
                case "autofetch": return "Fetch new posts by itself, on or off";
                case "checkatstart": return "Check for a new version at start, on or off";
                case "startwithwindows": return "Start with Windows, on or off";
                case "keepopen": return "Keep the window open, on or off";
                case "globalkeys": return "Keys that work in any program, on or off";
                case "choosesounds": return "Choose the sounds";
                case "soundfolder": return "Open the sound folder";
                case "filters": return "Filters";
                case "checkupdate": return "Check for a new version";
                case "about": return "About Bark Park";
                case "tgtopics": return "Topics of the Telegram group";
                case "tgreport": return "Report spam or abuse in Telegram";
                case "tgnewgroup": return "New Telegram group";
                case "buffer1": return "Go to buffer number 1";
                case "buffer2": return "Go to buffer number 2";
                case "buffer3": return "Go to buffer number 3";
                case "buffer4": return "Go to buffer number 4";
                case "buffer5": return "Go to buffer number 5";
                case "buffer6": return "Go to buffer number 6";
                case "buffer7": return "Go to buffer number 7";
                case "buffer8": return "Go to buffer number 8";
                case "buffer9": return "Go to buffer number 9";
                default: return action;
            }
        }
        public static string HkNeedModifier(string action) { return "Choose at least one of Windows, Control, Alt or Shift for \"" + HkName(action) + "\", so the key never gets in the way of typing."; }
        public static string HkSame(string a, string b) { return "\"" + HkName(a) + "\" and \"" + HkName(b) + "\" have the same keys. Give each its own."; }
        public static string KeysRefused(System.Collections.Generic.IList<string> names)
        {
            return (names.Count == 1 ? "This key is already used by Windows or another program, so it was not set: " : "These keys are already used by Windows or another program, so they were not set: ")
                + string.Join("; ", names) + ". Choose other keys in Options, Choose the keys for any program.";
        }
        public static string Characters(int n, int limit) { return n + " of " + Count(limit, "character", "characters"); }

        public const string BoostedNow = "Boosted.";
        public const string Unboosted = "Boost removed.";
        public const string FavoritedNow = "Favorited.";
        public const string Unfavorited = "Favorite removed.";
        public const string BookmarkedNow = "Bookmarked.";
        public const string Unbookmarked = "Bookmark removed.";

        public const string PersonTitle = "About this person";
        public const string PersonWhich = "Which person?";
        public const string PersonPosts = "Read their posts";
        public const string PersonFollowing = "See who they follow";
        public const string PersonFollowers = "See their followers";
        public const string PersonFollow = "Follow";
        public const string PersonUnfollow = "Unfollow";
        public const string PersonMute = "Mute";
        public const string PersonUnmute = "Unmute";
        public const string PersonBlock = "Block";
        public const string PersonUnblock = "Unblock";
        public static string Done(string what, string who) { return what + ": " + who + "."; }
        public const string MenuFollow = "Foll&ow or unfollow";
        public const string MenuBlock = "Bloc&k or unblock";
        public const string MenuMute = "M&ute or unmute";
        public const string MenuFilterPerson = "F&ilter a word, hashtag or person...";
        public const string MenuHiddenPeople = "B&locked, muted and filtered...";
        public const string HiddenPeopleTitle = "Choose something to unblock, unmute or unfilter";
        public const string NoHiddenPeople = "You haven't blocked, muted or filtered anything.";
        public const string FilterWhat = "What do you want to filter?";
        public const string FilterTypeWord = "Type a word or phrase to hide...";
        public const string FilterWordPrompt = "Hide posts with this &word or phrase:";
        public static string FilterChoiceRow(FilterType type, string shown, bool hidden)
        {
            var kind = type == FilterType.Hashtag ? "hashtag " : type == FilterType.Person ? "person: " : "";
            return (hidden ? "Unhide " : "Hide ") + kind + shown;
        }
        /// <summary>A filter as it's spoken: "#wordle", "@sam@x.org", or the words in quotes.</summary>
        public static string FilterShown(Filter f)
        {
            switch ((FilterType)f.Type)
            {
                case FilterType.Hashtag: return "#" + f.Value;
                case FilterType.Person: return "@" + f.Value;
                case FilterType.Word: return "\"" + f.Value + "\"";
                default: return f.Value;
            }
        }
        public const string Unfilter = "Unfilter";
        public static string FilteredNow(string who) { return "Filtered: " + who + "."; }
        public static string Unfiltered(string who) { return "Unfiltered: " + who + "."; }
        public const string NoPersonHere = "Select a post or a person first.";
        public const string ThatIsYou = "That's you.";
        public static string RequestSent(string who) { return "Follow request sent to " + who + "."; }
        public static string RequestCancelled(string who) { return "Follow request to " + who + " cancelled."; }
        public static string FollowsYou(string who) { return who + " follows you."; }
        public static string BlockQuestion(string who) { return "Block " + who + "?"; }
        public static string PostsOf(string who) { return "Posts by " + who; }
        public static string FollowingOf(string who) { return "Followed by " + who; }
        public static string FollowersOf(string who) { return "Followers of " + who; }

        public const string HashtagTitle = "Hashtags";
        public const string TypeHashtag = "Type a hashtag...";
        public const string HashtagPrompt = "Hashtag:";
        public const string TagOpen = "Open its posts";
        public const string TagFollow = "Follow it and open its posts";
        public const string TagUnfollow = "Unfollow it";
        public const string NoFollowedTags = "You aren't following any hashtags. Press Control+H to follow one.";
        public const string ListsTitle = "Your lists";
        public const string NoLists = "You don't have any lists. You can make one on your server's website.";
        public const string SearchTitle = "Search";
        public const string SearchLabel = "Search &for:";
        public const string SearchKindLabel = "&Kind:";
        public static readonly string[] SearchKinds = { "People", "Hashtags", "Posts" };
        public static string SearchBuffer(string q) { return "Search: " + q; }
        public const string ThreadBuffer = "Conversation";

        public const string FiltersTitle = "Filters";
        public const string FiltersList = "&Hidden:";
        public static readonly string[] FilterKinds = { "Word or phrase", "Hashtag", "Person", "Server" };
        public const string FilterKindLabel = "&Kind:";
        public const string FilterValueLabel = "&What to hide:";
        public const string FilterAdd = "&Add";
        public const string FilterRemove = "&Remove";
        public const string HideBoosts = "Hide &boosts";
        public const string HideReplies = "Hide re&plies";
        public const string HideNoDescription = "Hide posts with media that has no &description";
        public const string FilterBad = "Type what to hide first. For a server, type something like example.social.";

        public const string MediaTitle = "Attachments";
        public const string MediaList = "&Attachments:";
        public const string PlayButton = "&Play or pause";
        public const string BackButton = "&Back 10 seconds";
        public const string AheadButton = "&Forward 10 seconds";
        public const string CloseButton = "Close";
        public const string NoMedia = "This post has no attachments.";
        public const string MediaNotReady = "This file isn't ready to play. The server may still be processing it. Try again in a minute, or press the Open in browser button.";
        public static string MediaFailedBecause(string kind, string why)
        {
            return "That " + (string.IsNullOrEmpty(kind) ? "file" : kind + " file") + " couldn't be played here" + (string.IsNullOrWhiteSpace(why) ? "" : " (" + BarkPark.PostText.OneLine(why) + ")") + ". Press the Open in browser button.";
        }
        public const string MediaGetting = "Getting the file.";
        public const string MediaPaused = "Paused.";
        public const string MediaStopped = "Stopped.";
        public const string MediaDefaultPlayer = "Windows' own player can't play this one, so it's opening in the player on your computer.";
        public const string MediaFailed = "That file couldn't be played here. Press the Open in browser button.";
        public const string BrowserButton = "&Open in browser";
        public const string VideoVolume = "Volume (0 to 100):";

        public const string UpdateWrong = "The downloaded update didn't match, so nothing was installed.";
        public static string UpdateQuestion(string v) { return "Bark Park " + v + " is available. Install it now? Bark Park will close and open again."; }
        public const string UpToDate = "Bark Park is up to date.";
        public const string NoReleases = "No updates have been published yet.";
        public const string UpdateFailed = "The update check didn't work. ";
        public const string Downloading = "Downloading the update.";
        public const string NothingHere = "Nothing here.";
        public static string AndMore(int n) { return "And " + n + " more."; }

        public const string SignInTitle = "Sign in to Mastodon";
        public const string ServerLabel = "Your Mastodon &server, for example mastodon.social:";
        public const string SignInButton = "&Sign in";
        public const string CancelButton = "Cancel";
        public const string BadServer = "That doesn't look like a server name. Type something like mastodon.social, or your full address such as @name@mastodon.social.";
        public const string Contacting = "Contacting the server.";
        public const string WaitingForBrowser = "Your web browser is opening. Sign in there and choose Authorize, then come back to Bark Park. Press Escape to cancel.";
        public const string SignInFailed = "Sign-in didn't work. ";
        public const string SignInRefused = "The server did not authorize Bark Park.";
        public const string BrowserDoneTitle = "Bark Park";
        public const string BrowserDone = "Bark Park has your answer. You can close this tab and go back to Bark Park.";

        public const string SignOutQuestion = "Sign out of Bark Park? You'll need to sign in again to read your timeline.";
        public const string SignedOut = "Signed out.";
        public static string SignedInAs(string who) { return "Signed in as " + who + "."; }

        public static string Fetching { get { return F("Getting your timeline.", "Fetching your timeline."); } }
        public const string Busy = "Still working. One moment.";
        public static string NothingNew { get { return F("Nothing new.", "Nothing new. The park is quiet."); } }
        public const string NoOlder = "Nothing older.";
        public const string NotSignedIn = "You're not signed in. Press Control+N to sign in.";
        public const string NoPost = "Select a post first.";
        public static string NewItems(int n, string title) { return Count(n, "new item", "new items") + " in " + title + "."; }
        public static string OlderItems(int n) { return Count(n, "older item", "older items") + " added."; }
        public static string Loaded(int n) { return Count(n, "item", "items") + "."; }
        public const string FetchFailed = "That didn't work. ";
        public const string SessionEnded = "The server no longer accepts this sign-in. Press Control+N to sign in again.";
        public const string NoAnswer = "The server didn't answer in time.";
        public const string TooMany = "The server says there have been too many requests. Wait a few minutes and try again.";
        public static string ServerSaid(int code) { return "The server answered with error " + code + "."; }
        public const string Unreadable = "The server's answer couldn't be read. Check that this is a Mastodon server.";

        public static string Boosted(string who) { return who + " boosted "; }
        public static string ContentWarning(string text) { return "Content warning: " + text; }
        public const string EnterToRead = "Press Enter to read.";
        public const string NoDescription = "no description";

        public const string Keys =
            "Keys that work in any program (Windows, Control and Alt together with the key; change them in Options)\r\n" +
            "Windows+Control+Alt+B: show or hide the Bark Park window\r\n" +
            "Windows+Control+Alt+Down and Up arrows: next and previous post, spoken without opening the window\r\n" +
            "Windows+Control+Alt+Right and Left arrows: next and previous buffer\r\n" +
            "Windows+Control+Alt+N: write a new post. Windows+Control+Alt+R: reply to the post you are on\r\n" +
            "There are keys for almost everything the window can do: boost, favorite, quote, search, refresh, Telegram chats, topics, reporting and more. The Help page lists them, and Options, Choose the keys for any program, changes them.\r\n" +
            "\r\n" +
            "Reading\r\n" +
            "Up and Down arrows: move through the buffer\r\n" +
            "Left and Right arrows: change buffers\r\n" +
            "Enter: on a post with sound or video, open the player and start it. On any other post, read the full post\r\n" +
            "Shift+Enter: read the full post, whatever is in it. Mentions there have their full @name@server, ready to copy\r\n" +
            "In the player: Space on Play or Control+Space pauses, Control+Left and Right go back and ahead 10 seconds, Control+Shift+X changes the speed, Escape closes it and stops\r\n" +
            "Escape: go back to the list\r\n" +
            "Control+A, in the full post: select all of it, to copy with Control+C. Works in any text box in Bark Park's windows too\r\n" +
            "Control+M: play or view attachments\r\n" +
            "Control+Shift+S: settings\r\n" +
            "Control+Enter: open in your web browser\r\n" +
            "\r\n" +
            "Posting\r\n" +
            "Control+P: new post\r\n" +
            "Control+R: reply\r\n" +
            "Control+Q: quote a post\r\n" +
            "Control+E: edit your post\r\n" +
            "Delete: delete your post\r\n" +
            "Control+Shift+P: switch between public and private, while writing or on your own post\r\n" +
            "Control+V: vote in a poll, or see its results\r\n" +
            "Alt+L: add a poll, while writing\r\n" +
            "Control+B: boost or undo\r\n" +
            "Control+L: favorite or undo\r\n" +
            "Control+K: bookmark or undo\r\n" +
            "\r\n" +
            "In the post window\r\n" +
            "Control+Enter: post\r\n" +
            "F2: say the character count\r\n" +
            "Escape: close\r\n" +
            "\r\n" +
            "People and topics\r\n" +
            "Control+I: about this person (their posts, follow, mute, block)\r\n" +
            "Control+Shift+F: follow or unfollow\r\n" +
            "Control+Shift+B: block or unblock\r\n" +
            "Control+Shift+M: mute or unmute\r\n" +
            "Control+Shift+H: filter (hide): asks whether to hide a word, a hashtag or a person; choose it again to unhide\r\n" +
            "Control+Shift+U: list of people you've blocked or muted and everything you've filtered, to undo\r\n" +
            "Control+T: show the conversation\r\n" +
            "Control+H: hashtags\r\n" +
            "Control+F: search\r\n" +
            "\r\n" +
            "Buffers\r\n" +
            "Control+1: Home\r\n" +
            "Control+2: Mentions\r\n" +
            "Control+3: Notifications\r\n" +
            "Control+4: Direct messages\r\n" +
            "Control+5: Local\r\n" +
            "Control+6: Federated\r\n" +
            "Control+7: Favorites\r\n" +
            "Control+8: Bookmarks\r\n" +
            "Control+9: Sent\r\n" +
            "Control+Shift+1: Following\r\n" +
            "Control+Shift+2: Followers\r\n" +
            "F5: get new posts\r\n" +
            "Control+O: load older\r\n" +
            "Control+Shift+A: turn auto-read on or off for this buffer, in Mastodon or Telegram (Control+A works too, but screen readers also say \"select all\")\r\n" +
            "Control+W: dismiss this buffer\r\n" +
            "Control+Delete: clear this buffer\r\n" +
            "Shift+Left: move this buffer up the list\r\n" +
            "Shift+Right: move this buffer down the list\r\n" +
            "\r\n" +
            "Other\r\n" +
            "Control+N: sign in\r\n" +
            "\r\n" +
            "Telegram\r\n" +
            "Control+Shift+T: your chats; press it again to go back to Mastodon. Telegram and Mastodon each have their own buffers, and this is the way between them\r\n" +
            "Control+F, in Telegram: search messages in all chats or this one, or find people and groups. Enter on a result opens the chat\r\n" +
            "Enter: open the selected chat. On a voice message, sound or video, open the player and start it. On a picture or file, open it as Control+M does. Shift+Enter reads the whole message\r\n" +
            "Control+P: write a message to the chat. If you close without sending, your words are kept as the chat's draft, on all your devices; erase them all and close to remove it\r\n" +
            "Control+R: reply to the selected message\r\n" +
            "Control+U: go to the first message that was unread when you came to this chat\r\n" +
            "Control+I: about the person who wrote the selected message, or the one this chat is with: username, last seen, bio and birthday\r\n" +
            "Your own messages say \"not seen yet\" until someone in the chat reads them\r\n" +
            "In channels, Telegram's sponsored messages come after the newest post and say \"Sponsored\" first. Enter asks before opening where one leads\r\n" +
            "Alt+A, while writing: attach a picture or file to send, with your words under it. Press it again to take the file away\r\n" +
            "Control+E: edit a message you sent\r\n" +
            "Control+B: forward the selected message to another chat\r\n" +
            "Control+L: react to the selected message, or take your reaction back\r\n" +
            "Control+T: go to the message the selected reply answers\r\n" +
            "Control+V: vote in a poll, or see its results\r\n" +
            "Control+Shift+R: record a voice message and send it\r\n" +
            "Control+Shift+X: voice message speed: 1x, 1.5x or 2x, keeping voices at their own pitch. Works while one is playing\r\n" +
            "Control+Shift+M: mute or unmute this chat\r\n" +
            "Control+O: load older messages\r\n" +
            "Control+Enter: send, while writing\r\n" +
            "Control+M: play or view the media in a message, or save its file\r\n" +
            "Control+Shift+I: pin or unpin the selected message\r\n" +
            "Control+Shift+L: pinned messages\r\n" +
            "Control+Shift+N: new group\r\n" +
            "Control+Shift+G: group members and settings\r\n" +
            "Control+Shift+B: block this person and delete the chat, or unblock\r\n" +
            "Control+Shift+U: people you've blocked\r\n" +
            "Delete: delete your chat with this person (without blocking), or leave this group. It asks first\r\n" +
            "Shift+Delete: delete the selected message: for both of you or just you, or for the group. It asks first\r\n" +
            "F1: this list of keys\r\n" +
            "\r\n" +
            "Also in menus: follow requests (if your account is locked), lists, editing your profile, view options, and sound choices.\r\n";

        public static string About(string version) { return "Bark Park " + version + "\r\nA Mastodon and Telegram client for everyone.\r\n\r\nBark Park uses the Telegram API and is part of the Telegram ecosystem. It is not made by Telegram."; }
        public const string CannotDismissOnly = "This is your only buffer.";
        public const string MenuTelegram = "&Telegram";
        // settings
        public const string MenuSettings = "Settin&gs...";
        public const string MenuHideBoosts = "Hide &boosts";
        public const string MenuNoEmojis = "Remove &emojis from posts and names";
        public const string SettingsTitle = "Settings";
        public const string SetResume = "Start &where I left off when Bark Park opens";
        public const string SetHideBoosts = "Hide &boosts";
        public const string SetNoEmojis = "Remove &emojis from posts and names";
        public const string SetOrderLabel = "&Order of posts:";
        public static readonly string[] SetOrders = { "Newest on top", "Newest at the bottom" };
        public const string SetTimesLabel = "&Times are told as:";
        public static readonly string[] SetTimeStyles = { "How long ago", "The clock time", "Both" };
        public const string SetShowApp = "Say which &app a post came from";
        public const string SetAutoFetch = "&Check for new posts every minute";
        public const string SetSounds = "Play &sounds";
        public const string SetChooseSounds = "C&hoose sounds...";
        public const string SetFilters = "&Filters...";
        public const string SetPictures = "Show &pictures";
        public const string SetInline = "Show pictures &inside the list";
        public const string SetTextLabel = "Te&xt size:";
        public static readonly string[] SetTextSizes = { "Normal", "Larger", "Largest" };
        public const string SetContrast = "High contrast co&lors";
        public const string SetFun = "&Dog park words and pictures";
        public const string SetUpdates = "Look for a new &version when Bark Park opens";
        public const string SetStartWithWindows = "&Run Bark Park when you sign in to Windows";
        public const string SetKeepOpen = "&Keep the window open (off: it stays hidden)";
        public const string SetGlobalKeys = "Use the keys that work in &any program";
        public const string SetChooseKeys = "Choose the &keys for any program...";
        public const string SettingsSaved = "Settings saved.";
        public const string PlaceNotFound = "The place where you left off is too far back to find, so this starts at the newest.";

        // Telegram: files, pins, groups and blocking
        public const string MenuTgMedia = "Play or &view media...";
        public const string MenuTgPin = "Pi&n or unpin message";
        public const string MenuTgPinned = "Pinne&d messages...";
        public const string MenuTgNewGroup = "New &group...";
        public const string MenuTgGroup = "Group &members and settings...";
        public const string MenuTgBlock = "&Block or unblock this person...";
        public const string MenuTgBlocked = "Bloc&ked people...";
        public const string MenuTgDeleteChat = "Dele&te chat or leave group...";
        public const string MenuTgDeleteMessage = "Delete this m&essage...";
        public static string TgDeleteMessageTitle(string message) { return "Delete this message? " + message; }
        public const string TgDontDelete = "Don't delete";
        public const string TgDeleteIt = "Delete it";
        public static string TgDeleteForBoth(string who) { return "Delete for me and " + who; }
        public const string TgDeleteForMe = "Delete just for me";
        public const string TgDeleteForAll = "Delete for everyone in the group";
        public const string TgDeleteForAllAdmin = "Delete for everyone in the group (only group admins can)";
        public const string TgMessageDeleted = "Message deleted.";
        // sending files
        public const string TgFileTypes = "All files|*.*|Pictures|*.jpg;*.jpeg;*.png;*.gif;*.webp|Sound|*.mp3;*.wav;*.ogg;*.opus;*.m4a;*.flac|Video|*.mp4;*.m4v;*.mov;*.webm";
        public static string TgRemoveFileButton(string name) { return "Remove &attached file: " + name; }
        public static string TgFileAttached(string name) { return "Attached " + name + ". Your words go under it, and can be left empty."; }
        public static string TgFileRemoved(string name) { return name + " is no longer attached."; }
        public const string TgFileEmpty = "That file is empty.";
        public const string TgFileTooBig = "That file is bigger than 2 GB, which is the most Telegram takes.";
        public const string TgSendingFile = "Sending the file. This can take a while for a big one.";
        public const string TgFileRefused = "Telegram didn't take that file.";
        public const string TgCaptionTooLong = "The words under a file can be at most 1024 characters.";
        // editing
        public const string MenuTgEdit = "&Edit your message...";
        public const string TgEditTitle = "Edit your message";
        public const string TgEditedNow = "Message edited.";
        public const string TgEditFailed = "The message wasn't changed. ";
        public const string TgEdited = "edited";
        public const string TgOnlyYours = "You can only edit messages you sent.";
        public const string TgTooLateToEdit = "It's too late to edit that message. Telegram allows it for 48 hours.";
        // forwarding
        public const string MenuTgForward = "&Forward message...";
        public static string TgForwardTitle(string message) { return "Forward to which chat? " + message; }
        public const string TgDontForward = "Don't forward";
        public static string TgForwarded(string to) { return "Forwarded to " + to + "."; }
        public static string TgForwardedFrom(string who) { return "Forwarded from " + who; }
        public const string TgSomeone = "someone";
        public const string TgNoChatsYet = "Your chats haven't loaded yet.";
        public const string TgNoForwarding = "This chat doesn't allow forwarding its messages.";
        // reactions
        public const string MenuTgReact = "Rea&ct to message...";
        public static string TgReactTitle(string message) { return "React with? " + message; }
        public const string TgDontReact = "Don't react";
        public static string TgTakeBackReaction(string name) { return "Take back your reaction, " + name; }
        public const string TgYours = "yours";
        public const string TgIncludingYours = "including yours";
        public static string TgReactionsAre(string list) { return "reactions: " + list; }
        public const string TgOtherReaction = "custom reaction";
        public static string TgReacted(string name) { return "Reacted with " + name + "."; }
        public const string TgReactionTakenBack = "Reaction taken back.";
        public const string TgReactionNotAllowed = "This chat doesn't allow that reaction.";
        // replies
        public static string TgReplyingTo(string who) { return "replying to " + who; }
        public const string TgYouLower = "you";
        public const string TgReplyingToMessage = "replying to a message";
        public const string MenuTgTopics = "&Topics in this group";
        public const string MenuTgReport = "Report spam or &abuse";
        public const string MenuTgReplyTo = "Go to the message this &replies to";
        public const string TgNotAReply = "This message isn't a reply.";
        public const string TgReplyGone = "The message it replies to has been deleted.";
        // polls
        public const string MenuTgVote = "&Vote or see poll results...";
        public static string TgPollIs(string question) { return "Poll: " + question; }
        public const string TgRightAnswer = "(right answer)";
        // muting
        public const string MenuTgMute = "Mute or unmute this c&hat...";
        public static string TgMuteQuestion(string chat) { return "Mute " + chat + "? It makes no sound then, except when someone mentions or replies to you."; }
        public static string TgMutedQuestion(string chat, string until) { return chat + " is muted" + (until.Length > 0 ? " " + until : "") + "."; }
        public const string TgDontMute = "Don't mute";
        public const string TgMuteHour = "For 1 hour";
        public const string TgMuteEight = "For 8 hours";
        public const string TgMuteTwoDays = "For 2 days";
        public const string TgMuteForGood = "Until I unmute it";
        public const string TgKeepMuted = "Keep it muted";
        public const string TgUnmute = "Unmute";
        public static string TgMutedFor(string time) { return "for " + time; }
        public const string TgUntilUnmuted = "until you unmute it";
        public static string TgMutedNow(string chat, string until) { return chat + " muted " + until + "."; }
        public static string TgUnmuted(string chat) { return chat + " unmuted."; }
        // voice messages
        public const string MenuTgVoice = "Record a voice &message...";
        public static string TgVoiceTitle(string chat) { return "Voice message to " + chat; }
        public const string TgVoiceState = "&Recording:";
        public const string TgVoiceReady = "Press Record to start, using your default microphone.";
        public static string TgVoiceAsReply(string who) { return "Send as a reply to " + who; }
        public const string TgRecordButton = "Re&cord";
        public const string TgStopButton = "&Stop";
        public const string TgRecordAgainButton = "Re&cord again";
        public const string TgListenButton = "&Listen";
        public static string TgRecording(string time) { return "Recording, " + time + ". Press Stop when you're done."; }
        public const string TgRecordingNow = "Recording.";
        public static string TgRecorded(string time, int pieces)
        {
            return (pieces > 1 ? "Recorded " + time + " in all, from " + pieces + " parts." : "Recorded " + time + ".")
                + " Listen, send it, continue recording, or record again.";
        }
        public const string TgContinueButton = "Co&ntinue recording";
        public static string MenuTgSpeed(string speed) { return "Voice message s&peed: " + speed; }
        public static string TgSpeedName(int percent) { return percent == 150 ? "1.5x" : percent == 200 ? "2x" : "1x, normal"; }
        public static string TgSpeedNow(string speed) { return "Voice messages play at " + speed + "."; }
        public const string TgRecordingMore = "Recording more.";
        public const string TgPieceTooShort = "That part was too short, so it wasn't added.";
        public const string TgVoiceLongest = "Voice messages here can be up to 10 minutes, so recording stopped.";
        public const string TgVoiceTooShort = "That was too short to send. Record again.";
        public const string TgVoiceNothingYet = "Record something first.";
        public const string TgVoiceAgain = "Record again? What you recorded is thrown away.";
        public const string TgVoiceDiscard = "Throw away this voice message?";
        public const string TgSendingVoice = "Sending the voice message.";
        public const string TgNoMicrophone = "Bark Park couldn't record. Check that a microphone is connected, and that Windows lets desktop apps use it (Settings, Privacy, Microphone). ";
        public const string TgTooManyReactions = "This message has as many different reactions as Telegram allows. Choose one already on it.";
        public static string TgDeleteChatQuestion(string who)
        {
            return "Delete your chat with " + who + "?\r\n\r\nYour copy of the messages is deleted and can't be brought back. " + who + " keeps theirs. They aren't blocked.";
        }
        public static string TgLeaveDeleteQuestion(string group)
        {
            return "Leave the group " + group + " and delete it from your chats?\r\n\r\nTo come back, someone in the group has to add you again, unless it's public.";
        }
        public static string TgChatDeleted(string who) { return "Chat with " + who + " deleted."; }
        public const string TgKeepSaved = "Saved Messages is your own notes, so Bark Park doesn't delete it.";
        public const string TgNotInChat = "You aren't in this group, so there's nothing to delete.";
        public const string TgNothingToPlay = "There's nothing here to play or view.";
        public const string TgChooseMessage = "Choose a message first.";
        public static string TgSaveFile(string name, string size) { return "Save the file " + name + ", " + size + ", to your Downloads folder? Only open files from people you trust."; }
        public static string TgFileSaved(string name) { return "Saved to Downloads as " + name + "."; }
        public static string TgSize(long bytes)
        {
            if (bytes < 1000) return Count(bytes, "byte", "bytes");
            if (bytes < 1000000) return Count(bytes / 1000, "kilobyte", "kilobytes");
            return Count(bytes / 1000000, "megabyte", "megabytes");
        }
        public const string TgPinned = "pinned";
        public const string TgPinTitle = "Pin message";
        public static readonly string[] TgPinGroup = { "Pin and tell the members", "Pin quietly" };
        public static readonly string[] TgPinPerson = { "Pin for both of you", "Pin only for you" };
        public const string TgNowPinned = "Pinned.";
        public const string TgNowUnpinned = "Unpinned.";
        public const string TgPinnedTitle = "Pinned messages. Enter goes to one";
        public const string TgNoPinned = "Nothing is pinned in this chat.";
        public const string TgPinTooOld = "That message is too far back to go to. Here it is.";
        public const string TgNewGroupTitle = "New group";
        public const string TgGroupNameLabel = "Group &name:";
        public const string TgPickPeople = "People to add. Space chooses or unchooses one";
        public const string TgPickPerson = "Choose a person";
        public const string TgChosen = ", chosen";
        public const string TgNotChosen = ", not chosen";
        public const string TgNeedName = "Type a name for the group.";
        public const string TgNeedPeople = "Choose at least one person.";
        public const string TgNoContacts = "There's nobody to add yet. Add contacts or start a chat in your Telegram app first.";
        public static string TgGroupMade(string name) { return "Group " + name + " is made."; }
        public static string TgNotAdded(string names) { return "Telegram's privacy settings didn't allow adding: " + names + "."; }
        public static string TgGroupTitle(string name) { return "Group: " + name; }
        public const string TgMembersLabel = "&Members:";
        public static string TgMemberCount(int shown, int total)
        {
            return total > shown ? "Showing " + shown + " of " + Count(total, "member", "members") + "." : Count(total, "member", "members") + ".";
        }
        public const string TgAddButton = "&Add someone...";
        public const string TgRemoveButton = "&Remove from group";
        public const string TgAdminButton = "Make or unmake a&dmin";
        public const string TgRenameButton = "Re&name group...";
        public const string TgLeaveButton = "&Leave group...";
        public const string TgBlockButton = "&Block this person...";
        public static string TgAdded(string who) { return who + " was added."; }
        public static string TgRemoved(string who) { return who + " was removed."; }
        public static string TgRemoveQuestion(string who) { return "Remove " + who + " from the group?"; }
        public static string TgMadeAdmin(string who) { return who + " is now an admin."; }
        public static string TgUnmadeAdmin(string who) { return who + " is no longer an admin."; }
        public static string TgRenamed(string name) { return "The group is now called " + name + "."; }
        public static string TgLeaveQuestion(string name) { return "Leave the group " + name + "?"; }
        public static string TgLeft(string name) { return "You left " + name + "."; }
        public const string TgChooseMember = "Choose a member first.";
        public const string TgThatsYou = "you";
        public const string TgOwner = "owner";
        public const string TgAdmin = "admin";
        public const string TgNotGroup = "That isn't a group. Choose a group first.";
        public const string TgNoMembers = "Telegram doesn't let you see who is in this group.";
        public const string TgNoGroupMade = "Telegram didn't make the group.";
        public const string TgUnknownPerson = "Bark Park doesn't know enough about that person yet. Open the chat list and try again.";
        public const string TgChoosePerson = "Choose a chat with a person, or a message they wrote.";
        public const string TgNotYourself = "That's you.";
        public static string TgBlockQuestion(string who)
        {
            return "Block " + who + " and delete your chat with them?\r\n\r\nThe chat is deleted from your side and can't be brought back. They keep their copy.";
        }
        public static string TgBlockedNow(string who) { return who + " is blocked and the chat is deleted."; }
        public static string TgBlockedKeptChat(string who) { return who + " is blocked, but the chat couldn't be deleted. "; }
        public static string TgUnblockQuestion(string who) { return who + " is blocked. Unblock them?"; }
        public static string TgUnblocked(string who) { return who + " is unblocked."; }
        public const string TgBlockedTitle = "Blocked people. Enter unblocks one";
        public const string TgNobodyBlocked = "You haven't blocked anyone on Telegram.";
        public const string TgNotAllowed = "Telegram says you aren't allowed to do that here. It may need an admin.";
        public const string TgPrivacy = "Their privacy settings don't allow that.";
        public const string TgAlreadyIn = "They're already in the group.";
        public const string TgTooFew = "Telegram needs at least one other person it can add.";
        public const string TgNoChange = "Nothing changed.";

        public const string MenuTgSignIn = "Sign &in to Telegram...";
        public const string MenuTgSignOut = "Sign &out of Telegram...";
        public const string MenuTgChats = "&Chats, or back to Mastodon";
        public const string MenuTgWrite = "&Write a message...";
        public const string TgSignInTitle = "Sign in to Telegram";
        public const string TgIntro = "Bark Park uses the Telegram API. Type the two values from my.telegram.org, and your phone number. They are kept only on this computer.";
        public const string TgIntroPhone = "Type the phone number of your Telegram account. Telegram then sends you a code, usually inside your Telegram app. Your sign-in is kept only on this computer.";
        public const string TgIdLabel = "api_&id (a number):";
        public const string TgHashLabel = "api_&hash (32 letters and numbers):";
        public const string TgShowHash = "&Show the api_hash";
        public const string TgPhoneLabel = "&Phone number, starting with + and the country code:";
        public const string TgContinue = "&Continue";
        public const string TgCodeLabel = "Telegram sent you a code, usually inside your Telegram app. Code:";
        public const string TgPasswordLabel = "Your Telegram two-step verification password:";
        public const string TgNeedId = "The api_id is a number. Please check it.";
        public const string TgNeedHash = "The api_hash is 32 characters, using numbers and the letters a to f. Please check it.";
        public const string TgNeedPhone = "Type your whole phone number, starting with + and the country code, such as +1.";
        public const string TgConnecting = "Talking to Telegram.";
        public const string TgNoAccount = "That number has no Telegram account yet. Make one in the official Telegram app first.";
        public static string TgUnexpected(string what) { return "Telegram asked for something Bark Park doesn't know yet: " + what; }
        public const string TgGaveUp = "Signing in didn't work after several tries. Check what you typed and try again later.";
        public const string TgSignedIn = "Signed in to Telegram.";
        public const string TgAlready = "You're already signed in to Telegram.";
        public const string TgNotSignedIn = "You're not signed in to Telegram. Use the Telegram menu to sign in.";
        public const string TgNotConnected = "Telegram isn't connected. Choose Sign in to Telegram to try again.";
        public const string TgSignOutQuestion = "Sign out of Telegram in Bark Park?";
        public const string TgSignedOut = "Signed out of Telegram.";
        public const string TgSignedOutHereOnly = "Bark Park has forgotten the sign-in, but couldn't tell Telegram. In your Telegram app, look under Devices to remove it.";
        public const string TgSignedOutThere = "Telegram has signed Bark Park out. Sign in again from the Telegram menu.";
        public const string TgFailed = "Telegram problem. ";
        public const string TgLost = "Lost the connection to Telegram. Trying again shortly.";
        public static string TgWait(int seconds) { return "Telegram says to wait " + TgText.Duration(seconds) + " before trying again."; }
        public const string TgBadId = "Telegram doesn't accept that api_id and api_hash.";
        public const string TgHandshake = "Bark Park couldn't set up a secure connection with Telegram. Please try again in a moment.";
        public const string TgBadPhone = "Telegram doesn't accept that phone number.";
        public const string TgBadCode = "That code isn't right.";
        public const string TgOldCode = "That code has run out. Start again to get a new one.";
        public const string TgBadPassword = "That two-step password isn't right.";
        public const string TgUnknownChat = "That chat isn't in your latest 100 chats, so Bark Park can't open it yet.";
        public const string TgPickChat = "Choose a chat first.";
        public const string TgNotYet = "That doesn't work on Telegram yet.";
        public static string TgWriteTitle(string who) { return "Message to " + who; }
        public const string TgMessageLabel = "&Message. Control and Enter sends:";
        public const string TgEmpty = "There's nothing to send.";
        public static string TgTooLong(int over) { return "The message is too long by " + Count(over, "character", "characters") + "."; }
        public const string TgDiscard = "Throw away what you wrote?";
        public const string TgSendFailed = "The message didn't send. ";
        public const string TgSent = "Sent.";
        public static string TgTyping(string who) { return who + " is typing."; }
        public const string TgYou = "You";
        public const string TgGroup = "group";
        public const string TgChannel = "channel";

        // Read receipts
        public const string TgNotSeen = "not seen yet";

        // First unread message
        public const string MenuTgFirstUnread = "Go to the first &unread message";
        public const string TgNoUnreadHere = "No unread messages here.";
        public static string TgFirstUnread(int count) { return count == 1 ? "The unread message." : "First of " + count + " unread messages."; }
        public const string TgUnreadNotLoaded = "Fetching older messages to find where you stopped reading.";

        // About a person
        public const string MenuTgAbout = "&About this person";
        public static string TgAboutTitle(string name) { return "About " + name; }
        public const string TgAboutWhom = "Pick a person's message, or a one-to-one chat, to hear about them.";
        public const string TgDeletedAccount = "Deleted account";
        public const string TgIsBot = "A bot";
        public const string TgScam = "Telegram warns: reported as a scam";
        public const string TgFake = "Telegram warns: reported as pretending to be someone else";
        public const string TgVerified = "Verified by Telegram";
        public static string TgUsernameIs(string names) { return "Username: " + names; }
        public static string TgPhoneIs(string phone) { return "Phone: " + phone; }
        public const string TgOnlineNow = "Online now";
        public static string TgLastSeen(string ago) { return "Last seen " + ago; }
        public const string TgSeenRecently = "Last seen recently";
        public const string TgSeenThisWeek = "Last seen within a week";
        public const string TgSeenThisMonth = "Last seen within a month";
        public const string TgMutualContact = "In your contacts, and you're in theirs";
        public const string TgContactOfYours = "In your contacts";
        public static string TgBirthdayIs(string day) { return "Birthday: " + day; }
        public static string TgGroupsInCommon(int n) { return Count(n, "group", "groups") + " in common"; }
        public const string TgBio = "Bio:";

        // Drafts
        public static string TgDraftIs(string words) { return "Draft: " + words; }
        public const string TgDraftKept = "Kept as a draft.";
        public const string TgDraftRemoved = "Draft removed.";
        public const string TgDraftFailed = "Couldn't keep the draft: ";
        public const string TgDiscardFile = "The file can't be kept with a draft. Close anyway? Your words are kept.";

        // Channels and their sponsored messages
        public const string TgSponsored = "Sponsored";
        public const string TgSponsor = "Sponsor";
        public static string TgSponsorOpens(string where) { return "Enter opens: " + where; }
        public static string TgSponsorQuestion(string url) { return "Open this sponsored link in your browser?\r\n\r\n" + url; }
        public const string TgCantPost = "Only the channel's admins can post here.";
        public const string TgNotAMessage = "That's a sponsored message, not one from the channel.";
        public const string TgMuted = "muted";
        public const string TgSaved = "Saved Messages";
        public const string TgNoName = "Someone";
        public const string TgPhoto = "Photo";
        public const string TgVoice = "Voice message";
        public const string TgAudio = "Audio";
        public const string TgVideo = "Video";
        public const string TgVideoMessage = "Video message";
        public const string TgGif = "Animation";
        public const string TgSticker = "Sticker";
        public const string TgFile = "File";
        public const string TgContact = "Contact";
        public const string TgPlace = "Location";
        public const string TgPoll = "Poll";
        public const string TgSomething = "Something Bark Park can't show yet";
        public const string TgViewOnce = "View-once photo or video, open it in the Telegram app";

        public static string Crash(string message) { return "Something went wrong. " + message; }
    }
}
