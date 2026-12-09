// Bark Park - checking for and installing updates, the same way Money Grove does it.
// An update is installed only when you say so, and only if it matches its published fingerprint.

using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace BarkPark
{
    [DataContract]
    public class UpdateInfo
    {
        [DataMember] public string Version;
        [DataMember] public string InstallerUrl;
        [DataMember] public string Sha256;
    }

    public static class Updater
    {
        const string Feed = "https://github.com/LittleBird319/BarkPark/releases/latest/download/update.json";
        const string Releases = "https://github.com/LittleBird319/BarkPark/releases/download/";

        static HttpClient Client()
        {
            System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;   // GitHub needs it
            var c = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
            c.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "BarkPark/" + Mastodon.Version);
            return c;
        }

        public static bool IsNewer(string offered, string current)
        {
            Version a, b;
            return System.Version.TryParse(offered, out a) && System.Version.TryParse(current, out b) && a > b;
        }

        /// <summary>The newest release, or null if there are none yet.</summary>
        public static async Task<UpdateInfo> Check()
        {
            using (var c = Client())
            using (var reply = await c.GetAsync(Feed))
            {
                if ((int)reply.StatusCode == 404) return null;
                reply.EnsureSuccessStatusCode();
                return Mastodon.Read<UpdateInfo>(await reply.Content.ReadAsByteArrayAsync());
            }
        }

        /// <summary>Downloads the installer, checks it, and starts it. It waits for Bark Park to close.</summary>
        public static async Task Install(UpdateInfo info)
        {
            if (info.InstallerUrl == null || !info.InstallerUrl.StartsWith(Releases, StringComparison.Ordinal))
                throw new InvalidOperationException(S.UpdateWrong);
            byte[] bytes;
            using (var c = Client()) bytes = await c.GetByteArrayAsync(info.InstallerUrl);
            var print = new StringBuilder();
            using (var sha = SHA256.Create())
                foreach (var b in sha.ComputeHash(bytes)) print.Append(b.ToString("x2"));
            if (!string.Equals(print.ToString(), info.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(S.UpdateWrong);
            var folder = Path.Combine(Path.GetTempPath(), "Bark Park update");
            Directory.CreateDirectory(folder);
            var file = Path.Combine(folder, "Bark Park Setup.exe");
            File.WriteAllBytes(file, bytes);
            Process.Start(new ProcessStartInfo(file, "/S /UPDATE") { UseShellExecute = true });
        }
    }
}
