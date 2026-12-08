// Bark Park - every word the app shows or says is here, so it can be changed or translated in one place.
// Counts always use Count(), so one is never plural ("1 post", "2 posts").

namespace BarkPark
{
    static class S
    {
        public const string AppName = "Bark Park";

        public static string Count(long n, string one, string many) { return n + " " + (n == 1 ? one : many); }

        public const string Welcome = "Welcome to Bark Park. You're not signed in. Press Control+N to sign in to Mastodon.";
        public const string HomeList = "Home timeline";
        public const string PostText = "Full post";

        public const string MenuAccount = "&Account";
        public const string MenuSignIn = "Sign &in...";
        public const string MenuSignOut = "Sign &out...";
        public const string MenuExit = "E&xit";
        public const string MenuTimeline = "&Timeline";
        public const string MenuRefresh = "&Fetch new posts";
        public const string MenuOlder = "Load &older posts";
        public const string MenuOpen = "Open post in &browser";
        public const string MenuView = "&View";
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
        public const string MenuHelp = "&Help";
        public const string MenuKeys = "&Keyboard keys";
        public const string MenuAbout = "&About Bark Park";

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

        public const string Fetching = "Fetching your timeline.";
        public const string Busy = "Still fetching. One moment.";
        public const string NothingNew = "No new posts.";
        public const string NoOlder = "No older posts.";
        public const string Empty = "Your home timeline is empty.";
        public const string NotSignedIn = "You're not signed in. Press Control+N to sign in.";
        public const string NoPost = "No post is selected.";
        public static string NewPosts(int n) { return Count(n, "new post", "new posts") + "."; }
        public static string OlderPosts(int n) { return Count(n, "older post", "older posts") + " added."; }
        public static string Loaded(int n) { return Count(n, "post", "posts") + "."; }
        public const string FetchFailed = "Couldn't fetch posts. ";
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
            "Up and Down arrows: move through posts.\r\n" +
            "Enter: read the full post. Escape: go back to the list.\r\n" +
            "F5: fetch new posts.\r\n" +
            "Control+O: load older posts.\r\n" +
            "Control+Enter: open the post in your web browser.\r\n" +
            "Control+N: sign in.\r\n" +
            "F1: this list of keys.";

        public static string About(string version) { return "Bark Park " + version + "\r\nA Mastodon client for everyone."; }
        public static string Crash(string message) { return "Something went wrong. " + message; }
    }
}
