// Bark Park - sounds. For each event the first of these is used: the file you picked in "Choose sounds",
// a .wav with the event's name in your sounds folder, a dog sound in the Media folder of Windows, one that
// came with Bark Park (for some events this comes before the Media folder), and last a standard Windows sound.
// Media folder suggestions are only names: your files are never copied or shared.
// Every sound goes along with words, so nothing is sound-only.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace BarkPark
{
    static class Sounds
    {
        public static readonly string[] Names = { "startup", "newpost", "mention", "message", "notification", "sent", "boost", "favorite", "error", "open", "dismiss", "update", "picture", "audio", "video", "voice",
            "tgmessage", "tggroup", "tgmention", "tgsent", "tgmedia", "tgreaction" };

        static readonly string[] Words = { "Bark Park opens", "New posts arrive", "Someone mentions you", "A direct message arrives",
            "Other notifications", "Your post is sent", "You boost a post", "You favorite a post", "Something didn't work",
            "You open a new buffer", "You dismiss a buffer", "A conversation or search updates, or you get more yourself",
            "A picture or file in a post", "Audio in a post", "A video in a post", "Telegram: you arrow onto a voice message",
            "Telegram: a message in a private chat", "Telegram: a message in a group", "Telegram: someone mentions or replies to you in a group",
            "Telegram: your message is sent", "Telegram: you arrow onto a message with a picture, audio, video or file",
            "Telegram: someone reacts to your message" };

        // The first that exists is used: a dog-park choice if you have it, otherwise one Windows comes with.
        static readonly string[][] Suggested =
        {
            new[] { "dogbark.wav", "Windows Logon.wav" },
            new[] { "pop.wav", "Windows Navigation Start.wav" },
            new[] { "small dog.wav", "Windows Notify Messaging.wav" },
            new[] { "whistle.wav", "Windows Message Nudge.wav" },
            new[] { "dog.wav", "Windows Notify System Generic.wav" },
            new[] { "WHOOSH.WAV", "Windows Notify Calendar.wav" },
            new[] { "howler.wav", "tada.wav" },
            new[] { "big kiss.wav", "Windows Ding.wav" },
            new[] { "uh-oh.WAV", "Windows Error.wav" },
            new[] { "Windows Navigation Start.wav", "Windows Navigation Start.wav" },
            new[] { "Windows Minimize.wav", "Windows Minimize.wav" },
            new[] { "Windows Navigation Start.wav", "Windows Navigation Start.wav" },
            new[] { "Windows Navigation Start.wav", "Windows Navigation Start.wav" },
            new[] { "Windows Navigation Start.wav", "Windows Navigation Start.wav" },
            new[] { "Windows Navigation Start.wav", "Windows Navigation Start.wav" },
            new[] { "Speech On.wav", "Speech On.wav" },
            // Telegram has its own dogs, so it never sounds like Mastodon. These fall back to Windows sounds only if missing.
            new[] { "Windows Message Nudge.wav", "Windows Message Nudge.wav" },
            new[] { "Windows Notify Messaging.wav", "Windows Notify Messaging.wav" },
            new[] { "Windows Notify Messaging.wav", "Windows Notify Messaging.wav" },
            new[] { "Windows Notify Calendar.wav", "Windows Notify Calendar.wav" },
            new[] { "Windows Navigation Start.wav", "Windows Navigation Start.wav" },
            new[] { "Windows Ding.wav", "Windows Ding.wav" }
        };

        static readonly string[] IncludedFirst = { "boost", "newpost", "open", "dismiss", "update", "sent", "notification", "picture", "audio", "video", "voice",
            "tgmessage", "tggroup", "tgmention", "tgsent", "tgmedia", "tgreaction" };

        public static string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Bark Park", "Sounds"); } }

        public static string WindowsMedia { get { return Path.Combine(Environment.GetEnvironmentVariable("WINDIR") ?? @"C:\Windows", "Media"); } }

        static SoundChoice Choice(Settings s, string name)
        {
            return s.SoundFiles == null ? null : s.SoundFiles.FirstOrDefault(c => c.Event == name);
        }

        /// <summary>The file that would play, or null for silence.</summary>
        public static string FileFor(Settings s, string name)
        {
            var chosen = Choice(s, name);
            if (chosen != null)
            {
                if (string.IsNullOrEmpty(chosen.File)) return null;
                if (File.Exists(chosen.File)) return chosen.File;
            }
            var mine = Path.Combine(Folder, name + ".wav");
            var included = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "sounds", name + ".wav");
            var media = Suggested[Array.IndexOf(Names, name)].Select(f => Path.Combine(WindowsMedia, f)).ToArray();
            // A dog sound you already have beats the included one. For these events the included one comes first.
            var places = new List<string> { mine, media[0], included, media[1] };
            if (IncludedFirst.Contains(name)) places = new List<string> { mine, included, media[0], media[1] };
            return places.FirstOrDefault(File.Exists);
        }

        /// <summary>Picks a file, "" for no sound, or null to go back to the usual one.</summary>
        public static void Choose(Settings s, string name, string file)
        {
            if (s.SoundFiles == null) s.SoundFiles = new List<SoundChoice>();
            s.SoundFiles.RemoveAll(c => c.Event == name);
            if (file != null) s.SoundFiles.Add(new SoundChoice { Event = name, File = file });
        }

        public static string Describe(Settings s, string name)
        {
            var file = FileFor(s, name);
            return Words[Array.IndexOf(Names, name)] + ": " + (file == null ? "no sound" : Path.GetFileName(file));
        }

        // Windows' own player: it also handles .wav files with compressed sound inside, as many older ones have.
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        static extern bool PlaySound(string file, IntPtr module, uint flags);
        const uint Async = 0x1, NoDefault = 0x2, FromFile = 0x20000;

        public static bool PlayFile(string file)
        {
            try { return file != null && PlaySound(file, IntPtr.Zero, Async | NoDefault | FromFile); }
            catch (Exception) { return false; }   // a damaged sound file is not worth interrupting anyone for
        }

        public static void Play(string name)
        {
            if (!Item.Look.NoSounds) PlayFile(FileFor(Item.Look, name));
        }

        public static void MakeFolder()
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Path.Combine(Folder, "How to add sounds.txt"),
                "Easiest: in Bark Park, choose \"Choose sounds\" in the Options menu.\r\n\r\n" +
                "Or put .wav files in this folder with these names:\r\n\r\n" +
                string.Join("", Names.Select((n, i) => n + ".wav - " + Words[i] + "\r\n")));
        }
    }
}
