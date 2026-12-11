// Bark Park - speaking through the user's screen reader.
// JAWS is spoken to directly when it is running. Otherwise a standard Windows notification
// is raised, which NVDA and Narrator read. Every message is also shown in the status line.
// While the window is hidden, or a key for any program was pressed, a notification from a window
// nobody can see may not be read. So NVDA is spoken to directly too, and if no screen reader that Bark Park
// can speak to directly is running, the Windows voice speaks instead.

using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Forms.Automation;

namespace BarkPark
{
    static class Speech
    {
        static Label _status;

        /// <summary>Says whether the main window can't be seen (hidden or minimized).</summary>
        public static Func<bool> IsHidden;

        /// <summary>True while a key for any program is being handled: speak directly, and cut off what was being said.</summary>
        public static bool Hot;

        public static void Attach(Label status) { _status = status; }

        public static void Say(string text)
        {
            if (_status == null || _status.IsDisposed || string.IsNullOrEmpty(text)) return;
            _status.Text = text;
            bool direct = Hot || (IsHidden != null && IsHidden());
            if (TryJaws(text, Hot)) return;
            if (direct)
            {
                if (TryNvda(text, Hot)) return;
                // Not NVDA either: the Windows voice, so there is always something to hear.
                if (!NvdaRunning() && TrySapi(text, Hot)) return;
            }
            try { RaiseUia(text); } catch (Exception) { }
        }

        static bool TryJaws(string text, bool flush)
        {
            try
            {
                if (Process.GetProcessesByName("jfw").Length == 0) return false;
                var t = Type.GetTypeFromProgID("FreedomSci.JawsApi");
                if (t == null) return false;
                var jaws = Activator.CreateInstance(t);
                t.InvokeMember("SayString", BindingFlags.InvokeMethod, null, jaws, new object[] { text, flush });
                return true;
            }
            catch (Exception) { return false; }
        }

        // ---- NVDA, through the controller client files that come with Bark Park ----

        [DllImport("nvdaControllerClient32.dll", EntryPoint = "nvdaController_testIfRunning")] static extern int NvdaTest32();
        [DllImport("nvdaControllerClient32.dll", EntryPoint = "nvdaController_speakText", CharSet = CharSet.Unicode)] static extern int NvdaSpeak32(string text);
        [DllImport("nvdaControllerClient32.dll", EntryPoint = "nvdaController_cancelSpeech")] static extern int NvdaCancel32();
        [DllImport("nvdaControllerClient64.dll", EntryPoint = "nvdaController_testIfRunning")] static extern int NvdaTest64();
        [DllImport("nvdaControllerClient64.dll", EntryPoint = "nvdaController_speakText", CharSet = CharSet.Unicode)] static extern int NvdaSpeak64(string text);
        [DllImport("nvdaControllerClient64.dll", EntryPoint = "nvdaController_cancelSpeech")] static extern int NvdaCancel64();

        static bool NvdaRunning()
        {
            try
            {
                if (Process.GetProcessesByName("nvda").Length == 0) return false;
                return (Environment.Is64BitProcess ? NvdaTest64() : NvdaTest32()) == 0;
            }
            catch (Exception) { return false; }
        }

        static bool TryNvda(string text, bool interrupt)
        {
            try
            {
                if (!NvdaRunning()) return false;
                if (Environment.Is64BitProcess)
                {
                    if (interrupt) NvdaCancel64();
                    return NvdaSpeak64(text) == 0;
                }
                if (interrupt) NvdaCancel32();
                return NvdaSpeak32(text) == 0;
            }
            catch (Exception) { return false; }
        }

        // ---- the Windows voice ----

        static object _voice;
        static Type _voiceType;

        [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint action, uint param, ref bool value, uint winIni);

        /// <summary>True when Windows says a screen reader is running (Narrator counts). Someone with none is not talked at.</summary>
        static bool ScreenReaderOn()
        {
            try { bool on = false; return SystemParametersInfo(0x0046, 0, ref on, 0) && on; }
            catch (Exception) { return false; }
        }

        static bool TrySapi(string text, bool interrupt)
        {
            try
            {
                if (Environment.OSVersion.Platform != PlatformID.Win32NT || !ScreenReaderOn()) return false;
                if (_voiceType == null) _voiceType = Type.GetTypeFromProgID("SAPI.SpVoice");
                if (_voiceType == null) return false;
                if (_voice == null) _voice = Activator.CreateInstance(_voiceType);
                // 1: speak without waiting, 2: cut off what was being said, 16: plain text, not markup.
                _voiceType.InvokeMember("Speak", BindingFlags.InvokeMethod, null, _voice, new object[] { text, interrupt ? 1 | 2 | 16 : 1 | 16 });
                return true;
            }
            catch (Exception) { return false; }
        }

        static void RaiseUia(string text)
        {
            if (!_status.IsHandleCreated) return;
            _status.AccessibilityObject.RaiseAutomationNotification(
                AutomationNotificationKind.Other, AutomationNotificationProcessing.All, text);
        }
    }
}
