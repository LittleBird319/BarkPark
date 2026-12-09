// Bark Park - remembering the sign-in. The file is locked with Windows' own protection,
// so only this Windows account on this computer can read it. Your password is never seen or stored.

using System;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;

namespace BarkPark
{
    static class Storage
    {
        static string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Bark Park"); } }
        static string File_ { get { return Path.Combine(Folder, "signin.dat"); } }

        public static void Save(SignIn s)
        {
            Directory.CreateDirectory(Folder);
            using (var m = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(SignIn)).WriteObject(m, s);
                File.WriteAllBytes(File_, ProtectedData.Protect(m.ToArray(), null, DataProtectionScope.CurrentUser));
            }
        }

        public static SignIn Load()
        {
            try
            {
                if (!File.Exists(File_)) return null;
                var bytes = ProtectedData.Unprotect(File.ReadAllBytes(File_), null, DataProtectionScope.CurrentUser);
                using (var m = new MemoryStream(bytes)) return (SignIn)new DataContractJsonSerializer(typeof(SignIn)).ReadObject(m);
            }
            catch (Exception) { return null; }
        }

        static string TelegramFile { get { return Path.Combine(Folder, "telegram.dat"); } }
        static readonly object TelegramLock = new object();

        public static void SaveTelegram(TelegramAccount a)
        {
            lock (TelegramLock)
            {
                Directory.CreateDirectory(Folder);
                using (var m = new MemoryStream())
                {
                    new DataContractJsonSerializer(typeof(TelegramAccount)).WriteObject(m, a);
                    var locked = ProtectedData.Protect(m.ToArray(), null, DataProtectionScope.CurrentUser);
                    // Written beside, then swapped in, so a power cut can't leave half a file.
                    File.WriteAllBytes(TelegramFile + ".new", locked);
                    if (File.Exists(TelegramFile)) File.Replace(TelegramFile + ".new", TelegramFile, null);
                    else File.Move(TelegramFile + ".new", TelegramFile);
                }
            }
        }

        public static TelegramAccount LoadTelegram()
        {
            lock (TelegramLock)
            {
                try
                {
                    if (!File.Exists(TelegramFile)) return null;
                    var bytes = ProtectedData.Unprotect(File.ReadAllBytes(TelegramFile), null, DataProtectionScope.CurrentUser);
                    using (var m = new MemoryStream(bytes)) return (TelegramAccount)new DataContractJsonSerializer(typeof(TelegramAccount)).ReadObject(m);
                }
                catch (Exception) { return null; }
            }
        }

        public static void ForgetTelegram()
        {
            lock (TelegramLock) { try { File.Delete(TelegramFile); } catch (Exception) { } }
        }

        static string SettingsFile { get { return Path.Combine(Folder, "settings.json"); } }

        public static Settings LoadSettings()
        {
            try
            {
                using (var f = File.OpenRead(SettingsFile))
                    return (Settings)new DataContractJsonSerializer(typeof(Settings)).ReadObject(f);
            }
            catch (Exception) { return new Settings(); }
        }

        public static void SaveSettings(Settings s)
        {
            Directory.CreateDirectory(Folder);
            using (var f = File.Create(SettingsFile))
                new DataContractJsonSerializer(typeof(Settings)).WriteObject(f, s);
        }

        public static void Forget()
        {
            try { File.Delete(File_); } catch (Exception) { }
        }
    }
}
