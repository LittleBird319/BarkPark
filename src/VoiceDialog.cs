// Bark Park - recording a voice message: Windows' own recorder, then Opus in an Ogg file, which is
// what Telegram's apps show and play as a voice message.

using System;
using System.Collections.Generic;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Concentus;
using Concentus.Enums;
using Concentus.Oggfile;

namespace BarkPark
{
    /// <summary>Records from the default microphone with Windows' media command interface.</summary>
    sealed class VoiceRecorder : IDisposable
    {
        const string Alias = "barkparkvoice";
        bool _open;

        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        static extern int mciSendString(string command, StringBuilder answer, int length, IntPtr callback);

        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        static extern bool mciGetErrorString(int error, StringBuilder text, int length);

        static void Do(string command)
        {
            int error = mciSendString(command, null, 0, IntPtr.Zero);
            if (error == 0) return;
            var text = new StringBuilder(256);
            mciGetErrorString(error, text, text.Capacity);
            throw new InvalidOperationException(text.Length > 0 ? text.ToString() : "MCI error " + error);
        }

        public void Start()
        {
            Close();
            Do("open new type waveaudio alias " + Alias);
            _open = true;
            // Telegram's own rate first; a microphone that can't do it records at what it can, and is resampled.
            try { Do("set " + Alias + " bitspersample 16 channels 1 samplespersec 48000 bytespersec 96000 alignment 2"); }
            catch (Exception)
            {
                try { Do("set " + Alias + " bitspersample 16 channels 1 samplespersec 16000 bytespersec 32000 alignment 2"); }
                catch (Exception) { }
            }
            Do("record " + Alias);
        }

        /// <summary>Stops and saves what was recorded as a .wav file.</summary>
        public void Stop(string wavPath)
        {
            if (!_open) return;
            try
            {
                Do("stop " + Alias);
                Do("save " + Alias + " \"" + wavPath + "\"");
            }
            finally { Close(); }
        }

        public void Close()
        {
            if (!_open) return;
            mciSendString("close " + Alias, null, 0, IntPtr.Zero);
            _open = false;
        }

        public void Dispose() { Close(); }
    }

    /// <summary>
    /// Record, stop, listen back, then send. Continue recording adds to the end, as often as you like.
    /// Recording stops by itself at 10 minutes in all. Nothing is sent until you press Send.
    /// </summary>
    class VoiceDialog : Dialog
    {
        const int MostSeconds = 600;
        readonly TextBox _state = new TextBox { ReadOnly = true, TabStop = true };
        readonly Button _record, _more, _listen, _send;
        /// <summary>Each take, in order; joined into one recording whenever you stop.</summary>
        readonly List<string> _pieces = new List<string>();
        /// <summary>Seconds recorded before the take in progress.</summary>
        double _earlier;
        readonly CheckBox _reply;
        readonly Timer _clock = new Timer { Interval = 1000 };
        readonly VoiceRecorder _recorder = new VoiceRecorder();
        readonly Func<string, int, bool, Task> _go;
        readonly string _folder = Path.Combine(Path.GetTempPath(), "Bark Park voice " + Guid.NewGuid().ToString("N"));
        readonly SoundPlayer _player = new SoundPlayer();
        DateTime _started;
        bool _recording, _sending, _sent;
        string _wav;

        string Wav { get { return Path.Combine(_folder, "voice.wav"); } }
        string Ogg { get { return Path.Combine(_folder, "voice.ogg"); } }

        /// <param name="replyTo">Who wrote the selected message, to offer sending as a reply; null for none.</param>
        public VoiceDialog(string title, string replyTo, Func<string, int, bool, Task> send) : base(title, 460, 230)
        {
            _go = send;
            Add(_state, S.TgVoiceState);
            _state.Text = S.TgVoiceReady;
            if (replyTo != null) _reply = Add(new CheckBox { Text = S.TgVoiceAsReply(replyTo), AutoSize = true, UseMnemonic = false });
            _record = Button(S.TgRecordButton, (s, e) => RecordOrStop());
            _more = Button(S.TgContinueButton, (s, e) => ContinueRecording());
            _more.Enabled = false;
            _listen = Button(S.TgListenButton, (s, e) => Listen());
            _send = Button(S.SendButton, (s, e) => Send());
            var cancel = Button(S.CancelButton, null, DialogResult.Cancel);
            Buttons(_record, _more, _listen, _send, cancel);
            CancelButton = cancel;
            _clock.Tick += (s, e) =>
            {
                var seconds = (int)(_earlier + (DateTime.UtcNow - _started).TotalSeconds);
                _state.Text = S.TgRecording(TgText.Duration(seconds));
                if (seconds >= MostSeconds) { StopRecording(true); Speech.Say(S.TgVoiceLongest); }
            };
            Shown += (s, e) => _record.Focus();
            FormClosing += (s, e) =>
            {
                if (_sending) { e.Cancel = true; return; }
                if (!_sent && (_recording || _wav != null) &&
                    MessageBox.Show(this, S.TgVoiceDiscard, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                        MessageBoxDefaultButton.Button2) != DialogResult.Yes) { e.Cancel = true; return; }
                StopRecording(false);
            };
            FormClosed += (s, e) =>
            {
                _clock.Dispose();
                _player.Dispose();
                _recorder.Dispose();
                try { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); } catch (Exception) { }
            };
        }

        /// <summary>Record starts over (asking first if there's a recording); while recording, it's Stop.</summary>
        void RecordOrStop()
        {
            if (_sending) return;
            if (_recording) { StopRecording(true); return; }
            if (_wav != null && MessageBox.Show(this, S.TgVoiceAgain, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            _pieces.Clear();
            _earlier = 0;
            _wav = null;
            StartPiece(S.TgRecordingNow);
        }

        /// <summary>Adds another take to the end of what's recorded.</summary>
        void ContinueRecording()
        {
            if (_sending || _recording) return;
            if (_wav == null) { RecordOrStop(); return; }
            int rate;
            _earlier = VoiceFile.ReadWav(_wav, out rate).Length / (double)rate;
            if (_earlier >= MostSeconds - 1) { Speech.Say(S.TgVoiceLongest); return; }
            StartPiece(S.TgRecordingMore);
        }

        void StartPiece(string said)
        {
            _player.Stop();
            try
            {
                Directory.CreateDirectory(_folder);
                _recorder.Start();
            }
            catch (Exception ex)
            {
                _recorder.Close();
                Sounds.Play("error");
                MessageBox.Show(this, S.TgNoMicrophone + ex.Message, Text);
                return;
            }
            _recording = true;
            _started = DateTime.UtcNow;
            _record.Text = S.TgStopButton;
            _more.Enabled = false;
            _state.Text = S.TgRecording(TgText.Duration(_earlier));
            Speech.Say(said);
            _clock.Start();
        }

        /// <summary>
        /// Keeps the take and joins it to the ones before, unless "keep" is false (closing without sending).
        /// A take under half a second is left out.
        /// </summary>
        void StopRecording(bool keep)
        {
            if (!_recording) return;
            _clock.Stop();
            _recording = false;
            _record.Text = _pieces.Count > 0 || keep ? S.TgRecordAgainButton : S.TgRecordButton;
            if (!keep) { _recorder.Close(); return; }
            try
            {
                var piece = Path.Combine(_folder, "piece" + _pieces.Count + ".wav");
                _recorder.Stop(piece);
                if ((DateTime.UtcNow - _started).TotalSeconds >= 0.5) _pieces.Add(piece);
                else if (_pieces.Count > 0) Speech.Say(S.TgPieceTooShort);
                var seconds = _pieces.Count == 0 ? 0 : VoiceFile.Join(_pieces, Wav);
                if (seconds < 1)
                {
                    _pieces.Clear();
                    _wav = null;
                    _record.Text = S.TgRecordButton;
                    _state.Text = S.TgVoiceTooShort;
                    Speech.Say(S.TgVoiceTooShort);
                    return;
                }
                _wav = Wav;
                _more.Enabled = seconds < MostSeconds - 1;
                var said = S.TgRecorded(TgText.Duration(seconds), _pieces.Count);
                _state.Text = said;
                Speech.Say(said);
            }
            catch (Exception ex)
            {
                Sounds.Play("error");
                MessageBox.Show(this, S.TgNoMicrophone + ex.Message, Text);
            }
        }

        void Listen()
        {
            if (_recording) StopRecording(true);
            if (_wav == null) { Speech.Say(S.TgVoiceNothingYet); return; }
            try
            {
                _player.Stop();
                _player.SoundLocation = _wav;
                _player.Play();
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Text); }
        }

        async void Send()
        {
            if (_sending) return;
            if (_recording) StopRecording(true);
            if (_wav == null) { Speech.Say(S.TgVoiceNothingYet); return; }
            _player.Stop();
            _sending = true;
            Speech.Say(S.TgSendingVoice);
            try
            {
                var wav = _wav;
                var ogg = Ogg;
                var seconds = await Task.Run(() => VoiceFile.ToOgg(wav, ogg));
                if (seconds < 1) throw new InvalidDataException(S.TgVoiceTooShort);
                await _go(ogg, (int)Math.Round(seconds), _reply != null && _reply.Checked);
                _sent = true;
                _sending = false;
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                _sending = false;
                // The recording is kept, so it can be sent again.
                MessageBox.Show(this, S.TgSendFailed + TelegramService.Explain(ex), Text);
            }
        }
    }
}
