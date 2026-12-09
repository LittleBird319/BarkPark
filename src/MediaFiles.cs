// Bark Park - files fetched for playing: safe names, and turning voice messages into something Windows can play.

using System;
using System.IO;
using System.Linq;
using Concentus;
using Concentus.Oggfile;

namespace BarkPark
{
    public static class MediaFiles
    {
        static readonly string[] Playable = { ".mp3", ".m4a", ".aac", ".wav", ".wma", ".flac", ".ogg", ".oga", ".opus",
            ".mp4", ".m4v", ".mov", ".avi", ".wmv", ".mkv", ".webm", ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp" };

        /// <summary>
        /// The ending for a temporary file. Only picture, sound and video endings are ever used, so that opening
        /// the file can never run a program, whatever a server or a sender called it.
        /// </summary>
        public static string Extension(string suggested, string type)
        {
            var e = (suggested ?? "").ToLowerInvariant();
            if (Playable.Contains(e)) return e;
            return type == "video" || type == "gifv" ? ".mp4" : type == "image" ? ".jpg" : ".mp3";
        }

        /// <summary>A sender's file name with anything that isn't allowed in a file name taken out.</summary>
        public static string SafeName(string name)
        {
            var bad = Path.GetInvalidFileNameChars().Concat("<>:\"/\\|?*").ToArray();
            var clean = new string((name ?? "").Where(c => !bad.Contains(c) && !char.IsControl(c)
                && !(c >= 0x200E && c <= 0x200F) && !(c >= 0x202A && c <= 0x202E) && !(c >= 0x2066 && c <= 0x2069)).ToArray()).Trim().Trim('.');
            if (clean.Length > 120) clean = clean.Substring(clean.Length - 120).TrimStart('.');
            return clean.Length == 0 ? "Telegram file" : clean;
        }

        /// <summary>Voice messages are Opus sound, which Windows can't play by itself. Returns a .wav, or the file as it was.</summary>
        public static string Playback(string path)
        {
            var e = Path.GetExtension(path).ToLowerInvariant();
            if (e != ".ogg" && e != ".oga" && e != ".opus") return path;
            var wav = path + ".wav";
            try
            {
                if (ToWav(path, wav)) return wav;
            }
            catch (Exception) { }   // not Opus after all: the player on the computer can try
            return path;
        }

        static bool ToWav(string from, string to)
        {
            using (var source = File.OpenRead(from))
            using (var target = File.Create(to))
            using (var w = new BinaryWriter(target))
            {
                var ogg = new OpusOggReadStream(OpusCodecFactory.CreateDecoder(48000, 1), source);
                Header(w, 0);
                int bytes = 0;
                while (ogg.HasNextPacket && bytes < 700000000)
                {
                    var sound = ogg.DecodeNextPacket();
                    if (sound == null) continue;
                    var raw = new byte[sound.Length * 2];
                    Buffer.BlockCopy(sound, 0, raw, 0, raw.Length);
                    w.Write(raw);
                    bytes += raw.Length;
                }
                w.Seek(0, SeekOrigin.Begin);
                Header(w, bytes);
                return bytes > 0;
            }
        }

        static void Header(BinaryWriter w, int bytes)
        {
            w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + bytes); w.Write(new[] { 'W', 'A', 'V', 'E' });
            w.Write(new[] { 'f', 'm', 't', ' ' }); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(48000); w.Write(96000); w.Write((short)2); w.Write((short)16);
            w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(bytes);
        }
    }
}
