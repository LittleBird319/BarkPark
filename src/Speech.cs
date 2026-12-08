// Bark Park - speaking through the user's screen reader.
// JAWS is spoken to directly when it is running. Otherwise a standard Windows notification
// is raised, which NVDA and Narrator read. Every message is also shown in the status line.

using System;
using System.Diagnostics;
using System.Reflection;
using System.Windows.Forms;
using System.Windows.Forms.Automation;

namespace BarkPark
{
    static class Speech
    {
        static Label _status;

        public static void Attach(Label status) { _status = status; }

        public static void Say(string text)
        {
            if (_status == null || _status.IsDisposed || string.IsNullOrEmpty(text)) return;
            _status.Text = text;
            if (TryJaws(text)) return;
            try { RaiseUia(text); } catch (Exception) { }
        }

        static bool TryJaws(string text)
        {
            try
            {
                if (Process.GetProcessesByName("jfw").Length == 0) return false;
                var t = Type.GetTypeFromProgID("FreedomSci.JawsApi");
                if (t == null) return false;
                var jaws = Activator.CreateInstance(t);
                t.InvokeMember("SayString", BindingFlags.InvokeMethod, null, jaws, new object[] { text, false });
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
