// Bark Park - files fetched for playing: safe names, and turning voice messages into something Windows can play.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Concentus;
using Concentus.Enums;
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

        /// <summary>
        /// An MP3 (what Mastodon makes of every sound you upload) as a .wav beside it, so it can be played faster
        /// without changing how high it sounds.
        /// </summary>
        public static string Mp3ToWav(string path)
        {
            var wav = path + ".wav";
            if (File.Exists(wav)) return wav;
            var all = new List<short>();
            int rate;
            using (var mp3 = new NLayer.MpegFile(path))
            {
                rate = mp3.SampleRate;
                int channels = Math.Max(1, mp3.Channels), got;
                var buffer = new float[4096 * channels];
                while ((got = mp3.ReadSamples(buffer, 0, buffer.Length)) > 0)
                    for (int i = 0; i + channels <= got; i += channels)
                    {
                        float sum = 0;
                        for (int c = 0; c < channels; c++) sum += buffer[i + c];
                        all.Add((short)Math.Max(short.MinValue, Math.Min(short.MaxValue, sum / channels * 32767)));
                    }
            }
            if (all.Count == 0) return null;
            VoiceFile.WriteWav(wav, all.ToArray(), rate);
            return wav;
        }

        /// <summary>
        /// The file to play at a speed. "stretched" says how much faster the file itself now is: 100 means it is
        /// unchanged, and the player has to be asked to go faster.
        /// </summary>
        public static string ForSpeed(string path, int percent, out int stretched)
        {
            stretched = 100;
            if (percent == 100) return path;
            try
            {
                var e = Path.GetExtension(path).ToLowerInvariant();
                // Very long recordings would take too long to rework.
                if (new FileInfo(path).Length > (e == ".mp3" ? 30000000 : 200000000)) return path;
                var wav = e == ".wav" ? path : e == ".mp3" ? Mp3ToWav(path) : null;
                if (wav == null) return path;
                var faster = VoiceFile.AtSpeed(wav, percent);
                if (faster != wav) stretched = percent;
                return faster;
            }
            catch (Exception) { return path; }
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

    /// <summary>Recorded sound into a Telegram voice message.</summary>
    public static class VoiceFile
    {
        /// <summary>Turns a recorded .wav into an Ogg Opus voice message. Returns its length in seconds.</summary>
        public static double ToOgg(string wavPath, string oggPath)
        {
            int rate;
            var samples = ReadWav(wavPath, out rate);
            if (samples.Length == 0) return 0;
            using (var target = File.Create(oggPath))
            {
                var encoder = OpusCodecFactory.CreateEncoder(48000, 1, OpusApplication.OPUS_APPLICATION_VOIP);
                encoder.Bitrate = 32000;
                var ogg = new OpusOggWriteStream(encoder, target, null, rate);
                ogg.WriteSamples(samples, 0, samples.Length);
                ogg.Finish();
            }
            return samples.Length / (double)rate;
        }

        /// <summary>
        /// Joins recordings end to end into one .wav, at the first one's rate (others are resampled to it).
        /// Returns the length in seconds.
        /// </summary>
        public static double Join(IList<string> wavs, string outPath)
        {
            var all = new List<short>();
            int rate = 0;
            foreach (var path in wavs)
            {
                int r;
                var samples = ReadWav(path, out r);
                if (rate == 0) rate = r;
                all.AddRange(r == rate ? samples : Resample(samples, r, rate));
            }
            if (rate == 0) rate = 48000;
            WriteWav(outPath, all.ToArray(), rate);
            return all.Count / (double)rate;
        }

        static short[] Resample(short[] from, int fromRate, int toRate)
        {
            if (from.Length == 0 || fromRate <= 0) return from;
            var to = new short[(int)((long)from.Length * toRate / fromRate)];
            for (int i = 0; i < to.Length; i++)
            {
                double at = i * (double)fromRate / toRate;
                int a = Math.Min((int)at, from.Length - 1), b = Math.Min(a + 1, from.Length - 1);
                to[i] = (short)(from[a] + (from[b] - from[a]) * (at - a));
            }
            return to;
        }

        public static void WriteWav(string path, short[] samples, int rate)
        {
            using (var w = new BinaryWriter(File.Create(path)))
            {
                int bytes = samples.Length * 2;
                w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + bytes); w.Write(new[] { 'W', 'A', 'V', 'E' });
                w.Write(new[] { 'f', 'm', 't', ' ' }); w.Write(16); w.Write((short)1); w.Write((short)1);
                w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
                w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(bytes);
                var raw = new byte[bytes];
                Buffer.BlockCopy(samples, 0, raw, 0, bytes);
                w.Write(raw);
            }
        }

        /// <summary>
        /// Plays a voice faster (or slower) without changing its pitch, as Telegram's apps do. Short pieces are
        /// laid end to end, each one placed where it fits the last best (overlap-add with a search), so voices
        /// don't sound like chipmunks.
        /// </summary>
        public static short[] Stretch(short[] x, int rate, double speed)
        {
            if (x.Length == 0 || Math.Abs(speed - 1) < 0.01) return x;
            int n = Math.Max(64, rate / 25);           // 40 ms pieces
            int hs = n / 2;                            // one written every 20 ms
            int ha = Math.Max(1, (int)Math.Round(hs * speed));   // taken from further along
            int tol = Math.Max(8, rate / 100);         // looking 10 ms either way for the best fit
            int frames = (x.Length - n - tol - hs) / ha;
            if (frames < 2) return x;
            var window = new float[n];
            for (int i = 0; i < n; i++) window[i] = (float)(0.5 - 0.5 * Math.Cos(2 * Math.PI * i / n));
            var y = new float[frames * hs + n];
            int prev = 0;
            for (int k = 0; k < frames; k++)
            {
                int start = 0;
                if (k > 0)
                {
                    // What would naturally follow the last piece; the start that sounds most like it wins.
                    int natural = prev + hs, nominal = k * ha;
                    double bestScore = double.MinValue;
                    start = nominal;
                    for (int d = -tol; d <= tol; d += 2)
                    {
                        int c = nominal + d;
                        if (c < 0 || c + n > x.Length) continue;
                        double score = 0;
                        for (int i = 0; i < hs; i += 2) score += x[natural + i] * (double)x[c + i];
                        if (score > bestScore) { bestScore = score; start = c; }
                    }
                }
                int at = k * hs;
                for (int i = 0; i < n; i++) y[at + i] += x[start + i] * window[i];
                prev = start;
            }
            var result = new short[y.Length];
            for (int i = 0; i < y.Length; i++) result[i] = (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, y[i]));
            return result;
        }

        /// <summary>A voice message's sound at a speed, as a new .wav beside it; the same file at normal speed.</summary>
        public static string AtSpeed(string wavPath, int percent)
        {
            if (percent <= 0 || percent == 100 || !wavPath.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)) return wavPath;
            var faster = Path.ChangeExtension(wavPath, null) + " " + percent + ".wav";
            if (File.Exists(faster)) return faster;
            int rate;
            var samples = ReadWav(wavPath, out rate);
            WriteWav(faster, Stretch(samples, rate, percent / 100.0), rate);
            return faster;
        }

        /// <summary>PCM sound as one channel of 16-bit samples, whatever the recorder gave.</summary>
        public static short[] ReadWav(string path, out int rate)
        {
            rate = 48000;
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length < 12 || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF" || Encoding.ASCII.GetString(bytes, 8, 4) != "WAVE")
                throw new InvalidDataException("Not a WAV file.");
            int channels = 1, bits = 16, at = 12;
            while (at + 8 <= bytes.Length)
            {
                var id = Encoding.ASCII.GetString(bytes, at, 4);
                int size = BitConverter.ToInt32(bytes, at + 4);
                int body = at + 8;
                if (id == "fmt ")
                {
                    channels = BitConverter.ToInt16(bytes, body + 2);
                    rate = BitConverter.ToInt32(bytes, body + 4);
                    bits = BitConverter.ToInt16(bytes, body + 14);
                }
                else if (id == "data")
                {
                    size = Math.Min(size, bytes.Length - body);
                    int step = bits / 8 * channels;
                    if (step <= 0) return new short[0];
                    var result = new short[size / step];
                    for (int i = 0; i < result.Length; i++)
                    {
                        int sum = 0;
                        for (int c = 0; c < channels; c++)
                        {
                            int p = body + i * step + c * (bits / 8);
                            sum += bits == 8 ? (bytes[p] - 128) << 8 : BitConverter.ToInt16(bytes, p);
                        }
                        result[i] = (short)(sum / channels);
                    }
                    return result;
                }
                at = body + size + (size & 1);
            }
            return new short[0];
        }
    }
}
