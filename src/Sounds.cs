// Bark Park - sounds. Each sound is a .wav file with a fixed name. Your own files in
// "my sounds folder" (Options menu) are used first, then any that came with Bark Park.
// Every sound goes along with words, so nothing is sound-only.

using System;
using System.IO;
using System.Media;

namespace BarkPark
{
    static class Sounds
    {
        public static readonly string[] Names = { "startup", "newpost", "mention", "message", "notification", "sent", "boost", "favorite", "error" };

        public static string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Bark Park", "Sounds"); } }

        public static void Play(string name)
        {
            if (Item.Look.NoSounds) return;
            try
            {
                var file = Path.Combine(Folder, name + ".wav");
                if (!File.Exists(file)) file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "sounds", name + ".wav");
                if (File.Exists(file)) new SoundPlayer(file).Play();
            }
            catch (Exception) { }   // a damaged sound file is not worth interrupting anyone for
        }

        public static void MakeFolder()
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, "How to add sounds.txt"),
                "Put .wav files in this folder with these names:\r\n\r\n" +
                "startup.wav - Bark Park opens\r\nnewpost.wav - new posts arrive\r\nmention.wav - someone mentions you\r\n" +
                "message.wav - a direct message arrives\r\nnotification.wav - other notifications\r\nsent.wav - your post is sent\r\n" +
                "boost.wav - you boost a post\r\nfavorite.wav - you favorite a post\r\nerror.wav - something didn't work\r\n");
        }
    }
}
