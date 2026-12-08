// Bark Park - the parts of Mastodon's answers that Bark Park uses.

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

        public string Name { get { return string.IsNullOrWhiteSpace(DisplayName) ? Username : DisplayName.Trim(); } }
    }

    [DataContract]
    public class Media
    {
        [DataMember(Name = "type")] public string Type;
        [DataMember(Name = "description")] public string Description;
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
        [DataMember(Name = "reblog")] public Status Reblog;
        [DataMember(Name = "media_attachments")] public List<Media> Attachments;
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

    /// <summary>The user's choices.</summary>
    [DataContract]
    public class Settings
    {
        [DataMember] public bool NewestAtBottom;   // false: newest on top
        [DataMember] public int Times;             // a TimeStyle; 0: how long ago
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
