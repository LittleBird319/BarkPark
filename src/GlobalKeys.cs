// Bark Park - keys that work in any program: they are registered with Windows, so pressing one
// reaches Bark Park even while its window is hidden and another program is in front.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BarkPark
{
    sealed class GlobalKeys : NativeWindow, IDisposable
    {
        const int WM_HOTKEY = 0x0312;
        const uint NoRepeat = 0x4000;
        static readonly IntPtr MessageOnly = new IntPtr(-3);

        [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint vk);
        [DllImport("user32.dll", SetLastError = true)] static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        readonly Dictionary<int, string> _ids = new Dictionary<int, string>();

        /// <summary>Called with the action's name when one of the keys is pressed.</summary>
        public event Action<string> Pressed;

        public GlobalKeys()
        {
            // A window that is never shown and gets only messages.
            CreateHandle(new CreateParams { Parent = MessageOnly });
        }

        /// <summary>Registers what the settings say, in place of whatever was set before. Returns the actions Windows refused.</summary>
        public List<string> Apply(Settings s)
        {
            Clear();
            var failed = new List<string>();
            if (s.NoGlobalKeys) return failed;
            int id = 1;
            foreach (var action in HotkeyText.Actions)
            {
                int mods, vk;
                if (!HotkeyText.TryParse(HotkeyText.Current(s, action), out mods, out vk)) continue;
                bool repeats = action == "nextpost" || action == "prevpost" || action == "nextbuffer" || action == "prevbuffer";
                bool ok;
                try { ok = RegisterHotKey(Handle, id, (uint)mods | (repeats ? 0 : NoRepeat), (uint)vk); }
                catch (Exception) { ok = false; }
                if (ok) _ids[id] = action; else failed.Add(action);
                id++;
            }
            return failed;
        }

        void Clear()
        {
            foreach (var id in _ids.Keys)
                try { UnregisterHotKey(Handle, id); } catch (Exception) { }
            _ids.Clear();
        }

        protected override void WndProc(ref Message m)
        {
            string action;
            if (m.Msg == WM_HOTKEY && _ids.TryGetValue((int)m.WParam, out action))
            {
                var pressed = Pressed;
                if (pressed != null) pressed(action);
                return;
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            if (Handle != IntPtr.Zero)
            {
                Clear();
                DestroyHandle();
            }
        }
    }

    /// <summary>Bringing a window to the front, and handing the front back to the program you were in.</summary>
    static class Foreground
    {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr hWnd);

        public static IntPtr Current()
        {
            try { return GetForegroundWindow(); } catch (Exception) { return IntPtr.Zero; }
        }

        /// <summary>Windows lets the program that just got a key for any program take the front.</summary>
        public static void Take(IntPtr window)
        {
            try { SetForegroundWindow(window); } catch (Exception) { }
        }

        public static void Restore(IntPtr window)
        {
            try { if (window != IntPtr.Zero && IsWindow(window)) SetForegroundWindow(window); } catch (Exception) { }
        }

        /// <summary>False while one of Bark Park's own windows is open on top of it, such as the writing window.</summary>
        public static bool IsFree(Control form)
        {
            try { return !form.IsHandleCreated || IsWindowEnabled(form.Handle); } catch (Exception) { return true; }
        }
    }
}
