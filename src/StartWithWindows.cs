// Bark Park - starting with Windows: a line in your own Run list in the registry, nothing else.

using System;
using System.Windows.Forms;
using Microsoft.Win32;

namespace BarkPark
{
    static class StartWithWindows
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        // Where Windows' own Startup apps list keeps what you've turned off there.
        const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        const string Name = "Bark Park";

        /// <summary>True when Bark Park will start when you sign in to Windows, read from Windows each time.</summary>
        public static bool On
        {
            get
            {
                try
                {
                    using (var run = Registry.CurrentUser.OpenSubKey(RunKey))
                        if (run == null || run.GetValue(Name) == null) return false;
                    using (var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey))
                    {
                        // An odd first byte means it was turned off in Windows' Startup apps.
                        var state = approved == null ? null : approved.GetValue(Name) as byte[];
                        return state == null || state.Length == 0 || state[0] % 2 == 0;
                    }
                }
                catch (Exception) { return false; }
            }
        }

        public static void Set(bool on)
        {
            using (var run = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) run.SetValue(Name, "\"" + Application.ExecutablePath + "\"");
                else run.DeleteValue(Name, false);
            }
            // Turning it on here also undoes "off" in Windows' Startup apps, so it really starts.
            using (var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey, true))
                if (approved != null) approved.DeleteValue(Name, false);
        }
    }
}
