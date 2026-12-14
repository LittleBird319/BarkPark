// Bark Park - playing Telegram voice messages, sound and video, with Enter.

using System;
using System.Collections.Generic;
using System.IO;

namespace BarkPark
{
    partial class MainForm
    {
        /// <summary>Files already fetched, by "chat/id", so playing again is instant.</summary>
        readonly Dictionary<string, string> _playable = new Dictionary<string, string>();
        readonly string _playFolder = Path.Combine(Path.GetTempPath(), "Bark Park play " + Guid.NewGuid().ToString("N"));

        static readonly int[] Speeds = { 100, 150, 200 };

        /// <summary>Voice message speed in percent: 100, 150 or 200.</summary>
        int VoiceSpeed { get { return Array.IndexOf(Speeds, _settings.VoiceSpeed) >= 0 ? _settings.VoiceSpeed : 100; } }

        void RememberVoiceSpeed(int percent)
        {
            _settings.VoiceSpeed = percent;
            SaveSettings();
            MenuChanged();
        }

        /// <summary>Ctrl+Shift+X: the next voice message speed (1x, 1.5x, 2x, then 1x again).</summary>
        void TgNextSpeed()
        {
            int next = Speeds[(Array.IndexOf(Speeds, VoiceSpeed) + 1) % Speeds.Length];
            RememberVoiceSpeed(next);
            Speech.Say(S.TgSpeedNow(S.TgSpeedName(next)));
        }

        /// <summary>
        /// Enter on a Telegram message: the player opens, and sound and video start. False for a message with
        /// nothing to play, which is read in full.
        /// </summary>
        bool TgEnter(Item item)
        {
            var m = item == null ? null : item.Message;
            if (m != null && m.Sponsored) { TgOpenSponsored(m); return true; }
            if (m == null || m.File == null || m.Kind == null) return false;
            TgPlay();
            return true;
        }

        /// <summary>The name a Telegram file is saved under for playing, with the right extension.</summary>
        static string TgFileName(TgMessage m)
        {
            var type = m.Kind == "picture" ? "image" : m.Kind == "voice" ? "audio" : m.Kind;
            var document = m.File as TL.Document;
            var mime = document == null ? "image/jpeg" : document.mime_type ?? "";
            var suggested = mime == "audio/ogg" ? ".ogg" : mime == "audio/mpeg" ? ".mp3" : mime == "audio/mp4" ? ".m4a"
                : mime == "video/webm" ? ".webm" : mime == "image/webp" ? ".webp" : mime == "image/png" ? ".png"
                : Path.GetExtension(MediaFiles.SafeName(m.FileName));
            return "telegram" + m.Id + MediaFiles.Extension(suggested, type);
        }
    }
}
