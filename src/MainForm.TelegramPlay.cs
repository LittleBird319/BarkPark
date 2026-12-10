// Bark Park - playing Telegram voice messages and sound right in the list, with Enter.

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BarkPark
{
    /// <summary>One sound at a time, with Windows' media command interface; no window of its own.</summary>
    sealed class InlinePlayer : IDisposable
    {
        const string Alias = "barkparkinline";
        bool _open;

        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        static extern int mciSendString(string command, StringBuilder answer, int length, IntPtr callback);

        static int Do(string command) { return mciSendString(command, null, 0, IntPtr.Zero); }

        string Mode()
        {
            var answer = new StringBuilder(64);
            return mciSendString("status " + Alias + " mode", answer, answer.Capacity, IntPtr.Zero) == 0 ? answer.ToString() : "";
        }

        /// <summary>Something is loaded, playing or paused (not finished).</summary>
        public bool Busy { get { if (!_open) return false; var mode = Mode(); return mode == "playing" || mode == "paused"; } }
        public bool Playing { get { return _open && Mode() == "playing"; } }

        /// <summary>False if Windows can't play it. Starts "from" milliseconds in.</summary>
        public bool Play(string path, int from = 0)
        {
            Close();
            // As "mpegvideo", .wav, .mp3 and .m4a all play.
            if (Do("open \"" + path + "\" type mpegvideo alias " + Alias) != 0) return false;
            _open = true;
            Do("set " + Alias + " time format milliseconds");
            if (Do("play " + Alias + (from > 0 ? " from " + from : "")) == 0) return true;
            Close();
            return false;
        }

        /// <summary>How far in, in milliseconds.</summary>
        public int Position
        {
            get
            {
                if (!_open) return 0;
                var answer = new StringBuilder(32);
                int ms;
                return mciSendString("status " + Alias + " position", answer, answer.Capacity, IntPtr.Zero) == 0 && int.TryParse(answer.ToString(), out ms) ? ms : 0;
            }
        }

        public void Pause() { if (_open) Do("pause " + Alias); }
        public void Resume() { if (_open) Do("resume " + Alias); }

        public void Close()
        {
            if (!_open) return;
            Do("close " + Alias);
            _open = false;
        }

        public void Dispose() { Close(); }
    }

    partial class MainForm
    {
        readonly InlinePlayer _inline = new InlinePlayer();
        /// <summary>"chat/id" of the message playing or paused.</summary>
        string _inlineKey;
        /// <summary>Files already fetched and made playable, by "chat/id", so playing again is instant.</summary>
        readonly Dictionary<string, string> _playable = new Dictionary<string, string>();
        readonly string _playFolder = Path.Combine(Path.GetTempPath(), "Bark Park play " + Guid.NewGuid().ToString("N"));
        bool _inlineHooked;
        /// <summary>For a voice message playing here: its sound at normal speed, and the speed it's playing at.</summary>
        string _inlineVoice;
        int _inlineSpeed = 100;

        static readonly int[] Speeds = { 100, 150, 200 };

        /// <summary>Voice message speed in percent: 100, 150 or 200.</summary>
        int VoiceSpeed { get { return Array.IndexOf(Speeds, _settings.VoiceSpeed) >= 0 ? _settings.VoiceSpeed : 100; } }

        /// <summary>
        /// Ctrl+Shift+X: the next voice message speed (1x, 1.5x, 2x, then 1x again). A voice message playing here
        /// carries on from the same moment at the new speed.
        /// </summary>
        async void TgNextSpeed()
        {
            int next = Speeds[(Array.IndexOf(Speeds, VoiceSpeed) + 1) % Speeds.Length];
            _settings.VoiceSpeed = next;
            SaveSettings();
            MenuChanged();
            Speech.Say(S.TgSpeedNow(S.TgSpeedName(next)));
            if (_inlineVoice == null || !_inline.Playing) return;
            var key = _inlineKey;
            var voice = _inlineVoice;
            // The same moment in the message, at the new speed.
            int at = (int)(_inline.Position * (double)_inlineSpeed / next);
            try
            {
                var path = await Task.Run(() => VoiceFile.AtSpeed(voice, next));
                if (_inlineKey != key || !_inline.Playing) return;
                if (_inline.Play(path, at)) _inlineSpeed = next;
            }
            catch (Exception) { }
        }

        /// <summary>
        /// Enter on a Telegram message: voice and sound play here; pictures, video and files open as with Ctrl+M.
        /// False for a message with nothing to play, which is read in full as before.
        /// </summary>
        bool TgEnter(Item item)
        {
            var m = item == null ? null : item.Message;
            if (m != null && m.Sponsored) { TgOpenSponsored(m); return true; }
            if (m == null || m.File == null || m.Kind == null) return false;
            if (m.Kind == "voice" || m.Kind == "audio") TgPlayHere(m);
            else TgPlay();
            return true;
        }

        /// <summary>Plays, or pauses and resumes the one already playing. Escape stops it.</summary>
        async void TgPlayHere(TgMessage m)
        {
            var tg = Connected();
            if (tg == null) return;
            if (!_inlineHooked)
            {
                _inlineHooked = true;
                FormClosed += (s, e) =>
                {
                    _inline.Dispose();
                    try { if (Directory.Exists(_playFolder)) Directory.Delete(_playFolder, true); } catch (Exception) { }
                };
            }
            var key = m.ChatKey + "/" + m.Id;
            if (_inlineKey == key && _inline.Busy)
            {
                if (_inline.Playing) { _inline.Pause(); Speech.Say(S.MediaPaused); }
                else _inline.Resume();
                return;
            }
            _inline.Close();
            _inlineKey = key;
            _inlineVoice = null;
            string path;
            if (!_playable.TryGetValue(key, out path) || !File.Exists(path))
            {
                Speech.Say(S.MediaGetting);
                try
                {
                    Directory.CreateDirectory(_playFolder);
                    var raw = Path.Combine(_playFolder, TgFileName(m));
                    await tg.Download(m, raw);
                    path = await Task.Run(() => MediaFiles.Playback(raw));
                    _playable[key] = path;
                }
                catch (Exception ex)
                {
                    if (_inlineKey == key) _inlineKey = null;
                    Failed(ex);
                    return;
                }
                // You pressed Enter on something else while this was coming.
                if (_inlineKey != key || IsDisposed) return;
            }
            // Voice messages play at your chosen speed; music and other sound as it is.
            int speed = m.Kind == "voice" ? VoiceSpeed : 100;
            var playing = path;
            if (speed != 100)
            {
                try { playing = await Task.Run(() => VoiceFile.AtSpeed(path, speed)); }
                catch (Exception) { speed = 100; }
                if (_inlineKey != key || IsDisposed) return;
            }
            if (m.Kind == "voice") { _inlineVoice = path; _inlineSpeed = speed; }
            if (!_inline.Play(playing))
            {
                // Windows can't play it here: the player window can hand it to your own player.
                _inlineKey = null;
                TgPlay();
                return;
            }
            // Playing a voice message marks it as heard, as in Telegram's own apps.
            if (!m.Mine && m.Kind == "voice") { try { await tg.MarkListened(m); } catch (Exception) { } }
        }

        /// <summary>Escape in the list: stops what's playing. False if nothing was.</summary>
        bool TgStopPlaying()
        {
            if (!_inline.Busy) return false;
            _inline.Close();
            _inlineKey = null;
            _inlineVoice = null;
            Speech.Say(S.MediaStopped);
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
