// Bark Park - the parts of Mastodon's answers that Bark Park uses, and what it remembers.

using System.Collections.Generic;
using System.Runtime.Serialization;

namespace BarkPark
{
    [DataContract]
    public class Account
    {
        [DataMember(Name = "id")] public string Id;
        [DataMember(Name = "acct")] public string Acct;
        [DataMember(Name = "username")] public string Username;
        [DataMember(Name = "display_name")] public string DisplayName;
        [DataMember(Name = "note")] public string Note;
        [DataMember(Name = "url")] public string Url;
        [DataMember(Name = "followers_count")] public long Followers;
        [DataMember(Name = "following_count")] public long Following;
        [DataMember(Name = "statuses_count")] public long Posts;

        /// <summary>Only filled in for your own account.</summary>
        [DataMember(Name = "source")] public AccountSource Source;
        [DataMember(Name = "locked")] public bool Locked;

        [DataMember(Name = "emojis")] public List<CustomEmoji> Emojis;

        public string Name
        {
            get
            {
                var shown = Emoji.Clean(DisplayName, Emojis);
                return string.IsNullOrWhiteSpace(shown) ? Username : shown.Trim();
            }
        }
    }

    [DataContract]
    public class AccountSource
    {
        [DataMember(Name = "privacy")] public string Privacy;
        /// <summary>Your bio as you typed it, not as HTML.</summary>
        [DataMember(Name = "note")] public string Note;
        [DataMember(Name = "fields")] public List<ProfileField> Fields;
    }

    [DataContract]
    public class ProfileField
    {
        [DataMember(Name = "name")] public string Name;
        [DataMember(Name = "value")] public string Value;
    }

    [DataContract]
    public class Media
    {
        [DataMember(Name = "id")] public string Id;
        [DataMember(Name = "type")] public string Type;
        [DataMember(Name = "url")] public string Url;
        [DataMember(Name = "remote_url")] public string RemoteUrl;
        [DataMember(Name = "preview_url")] public string PreviewUrl;
        [DataMember(Name = "description")] public string Description;
    }

    [DataContract]
    public class Mention
    {
        [DataMember(Name = "acct")] public string Acct;
        [DataMember(Name = "url")] public string Url;
    }

    [DataContract]
    public class Tag
    {
        [DataMember(Name = "name")] public string Name;
        [DataMember(Name = "url")] public string Url;
    }

    [DataContract]
    public class Status
    {
        [DataMember(Name = "id")] public string Id;
        [DataMember(Name = "created_at")] public string CreatedAt;
        [DataMember(Name = "account")] public Account Account;
        [DataMember(Name = "content")] public string Content;
        [DataMember(Name = "spoiler_text")] public string SpoilerText;
        [DataMember(Name = "url")] public string Url;
        /// <summary>The post a link in this post points to, once fetched: older-style quotes are just a web address.</summary>
        public Status Linked;
        [DataMember(Name = "reblog")] public Status Reblog;
        [DataMember(Name = "media_attachments")] public List<Media> Attachments;
        [DataMember(Name = "visibility")] public string Visibility;
        [DataMember(Name = "sensitive")] public bool Sensitive;
        [DataMember(Name = "in_reply_to_id")] public string InReplyTo;
        [DataMember(Name = "mentions")] public List<Mention> Mentions;
        [DataMember(Name = "tags")] public List<Tag> Tags;
        [DataMember(Name = "favourited")] public bool Favorited;
        [DataMember(Name = "reblogged")] public bool Boosted;
        [DataMember(Name = "bookmarked")] public bool Bookmarked;
        /// <summary>The app it was posted from. Often missing: the server decides whether to tell.</summary>
        [DataMember(Name = "application")] public PostingApp Application;
        [DataMember(Name = "poll")] public Poll Poll;
        /// <summary>The post this one quotes, as newer servers tell it.</summary>
        [DataMember(Name = "quote")] public QuoteRef Quote;
        [DataMember(Name = "emojis")] public List<CustomEmoji> Emojis;
    }

    [DataContract]
    public class CustomEmoji
    {
        [DataMember(Name = "shortcode")] public string Shortcode;
    }

    [DataContract]
    public class Poll
    {
        [DataMember(Name = "id")] public string Id;
        [DataMember(Name = "expires_at")] public string ExpiresAt;
        [DataMember(Name = "expired")] public bool Expired;
        [DataMember(Name = "multiple")] public bool Multiple;
        [DataMember(Name = "votes_count")] public long VotesCount;
        [DataMember(Name = "voters_count")] public long? VotersCount;
        // True once you've voted, and for your own polls.
        [DataMember(Name = "voted")] public bool? Voted;
        [DataMember(Name = "own_votes")] public List<int> OwnVotes;
        [DataMember(Name = "options")] public List<PollOption> Options;
    }

    [DataContract]
    public class PollOption
    {
        [DataMember(Name = "title")] public string Title;
        // Empty while the results are hidden.
        [DataMember(Name = "votes_count")] public long? VotesCount;
    }

    /// <summary>A poll you're writing.</summary>
    public class NewPoll
    {
        public List<string> Answers = new List<string>();
        public int Seconds = 86400;
        public bool Multiple;
    }

    [DataContract]
    public class QuoteRef
    {
        [DataMember(Name = "state")] public string State;
        [DataMember(Name = "quoted_status")] public Status QuotedStatus;
        /// <summary>Servers show a quote inside a quote only by its number.</summary>
        [DataMember(Name = "quoted_status_id")] public string QuotedStatusId;
    }

    /// <summary>A post as it was typed, for editing.</summary>
    [DataContract]
    public class StatusSource
    {
        [DataMember(Name = "text")] public string Text;
        [DataMember(Name = "spoiler_text")] public string SpoilerText;
    }

    [DataContract]
    public class PostingApp
    {
        [DataMember(Name = "name")] public string Name;
    }

    [DataContract]
    public class Notification
    {
        [DataMember(Name = "id")] public string Id;
        [DataMember(Name = "type")] public string Type;
        [DataMember(Name = "created_at")] public string CreatedAt;
        [DataMember(Name = "account")] public Account Account;
        [DataMember(Name = "status")] public Status Status;
    }

    [DataContract]
    public class Conversation
    {
        [DataMember(Name = "id")] public string Id;
        [DataMember(Name = "last_status")] public Status LastStatus;
    }

    [DataContract]
    public class UserList
    {
        [DataMember(Name = "id")] public string Id;
        [DataMember(Name = "title")] public string Title;
    }

    [DataContract]
    public class SearchResult
    {
        [DataMember(Name = "accounts")] public List<Account> Accounts;
        [DataMember(Name = "statuses")] public List<Status> Statuses;
        [DataMember(Name = "hashtags")] public List<Tag> Hashtags;
    }

    [DataContract]
    public class Context
    {
        [DataMember(Name = "ancestors")] public List<Status> Ancestors;
        [DataMember(Name = "descendants")] public List<Status> Descendants;
    }

    [DataContract]
    public class Relationship
    {
        [DataMember(Name = "following")] public bool Following;
        [DataMember(Name = "requested")] public bool Requested;
        [DataMember(Name = "followed_by")] public bool FollowedBy;
        [DataMember(Name = "muting")] public bool Muting;
        [DataMember(Name = "blocking")] public bool Blocking;
    }

    [DataContract]
    public class InstanceInfo
    {
        [DataMember(Name = "configuration")] public InstanceConfiguration Configuration;
        [DataMember(Name = "version")] public string Version;
    }

    [DataContract]
    public class InstanceConfiguration
    {
        [DataMember(Name = "statuses")] public StatusLimits Statuses;
        [DataMember(Name = "polls")] public PollLimits Polls;
    }

    [DataContract]
    public class PollLimits
    {
        [DataMember(Name = "max_options")] public int MaxOptions;
        [DataMember(Name = "max_characters_per_option")] public int MaxCharacters;
        [DataMember(Name = "min_expiration")] public int MinExpiration;
        [DataMember(Name = "max_expiration")] public int MaxExpiration;
    }

    [DataContract]
    public class StatusLimits
    {
        [DataMember(Name = "max_characters")] public int MaxCharacters;
    }

    [DataContract]
    public class AppRegistration
    {
        [DataMember(Name = "client_id")] public string ClientId;
        [DataMember(Name = "client_secret")] public string ClientSecret;
    }

    [DataContract]
    public class Token
    {
        [DataMember(Name = "access_token")] public string AccessToken;
    }

    [DataContract]
    public class Filter
    {
        [DataMember] public int Type;     // a FilterType
        [DataMember] public string Value;
    }

    /// <summary>A sound the user picked. An empty file means no sound for that event.</summary>
    [DataContract]
    public class SoundChoice
    {
        [DataMember] public string Event;
        [DataMember] public string File;
    }

    [DataContract]
    public class BufferName
    {
        [DataMember] public string Key;
        [DataMember] public string Title;
    }

    /// <summary>The user's choices. Everything is "off" or empty until chosen, so the defaults are the usual ones.</summary>
    [DataContract]
    public class Settings
    {
        [DataMember] public bool NewestAtBottom;   // false: newest on top
        [DataMember] public int Times;             // a TimeStyle; 0: how long ago
        [DataMember] public bool NoApp;            // false: say which app a post came from
        [DataMember] public bool NoAutoFetch;
        [DataMember] public bool Fun;
        [DataMember] public bool NoSounds;
        [DataMember] public List<SoundChoice> SoundFiles;
        [DataMember] public bool NoPictures;
        [DataMember] public bool NoInlinePictures;   // false: pictures show inside the list, under their posts
        [DataMember] public int TextSize;          // 0 normal, 1 larger, 2 largest
        [DataMember] public int VoiceSpeed;        // Telegram voice messages, in percent; 0: normal (100)
        [DataMember] public bool HighContrast;
        [DataMember] public List<string> ClearAtStart;   // buffers that open empty
        [DataMember] public bool NoUpdateCheck;    // false: look for a new version when Bark Park opens
        [DataMember] public List<BufferName> Buffers;
        [DataMember] public List<string> AutoRead;
        [DataMember] public List<Filter> Filters;
        [DataMember] public bool HideBoosts;
        [DataMember] public bool HideReplies;
        [DataMember] public bool HideNoDescription;
        [DataMember] public bool Resume;           // open where you left off
        [DataMember] public bool NoEmojis;
        [DataMember] public string LastBuffer;
        [DataMember] public List<SavedPlace> Places;
        [DataMember] public bool KeepWindowOpen;   // false: Bark Park stays hidden until the show key (or the tray icon)
        [DataMember] public bool NoGlobalKeys;     // false: the keys that work in any program are on
        [DataMember] public List<HotkeyChoice> Hotkeys;   // only what was changed from the standard keys
    }

    /// <summary>One key for any program, as chosen: an empty Keys means the action's key is turned off.</summary>
    [DataContract]
    public class HotkeyChoice
    {
        [DataMember] public string Action;
        [DataMember] public string Keys;
    }

    /// <summary>The row you were on in a buffer when Bark Park closed.</summary>
    [DataContract]
    public class SavedPlace
    {
        [DataMember] public string Buffer;
        [DataMember] public string Row;
    }

    /// <summary>What Bark Park remembers about the signed-in account.</summary>
    [DataContract]
    public class SignIn
    {
        [DataMember] public string Server;
        [DataMember] public string ClientId;
        [DataMember] public string ClientSecret;
        [DataMember] public string AccessToken;
    }
}
