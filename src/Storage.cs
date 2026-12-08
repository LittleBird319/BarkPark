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

        public static void Forget()
        {
            try { File.Delete(File_); } catch (Exception) { }
        }
    }
}
