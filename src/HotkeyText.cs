// Bark Park - the keys that work in any program: how they are written down, read back, and said aloud.
// A key is written like "Win+Ctrl+Alt+B". No window is needed here, so the tests can check it.

using System;
using System.Collections.Generic;
using System.Linq;

namespace BarkPark
{
    static class HotkeyText
    {
        // The numbers Windows' RegisterHotKey wants.
        public const int Alt = 1, Control = 2, Shift = 4, Win = 8;

        /// <summary>Everything the keys can do, in the order they are listed.</summary>
        public static readonly string[] Actions =
        {
            "showhide", "nextpost", "prevpost", "nextbuffer", "prevbuffer", "newpost",
            "reply", "firstpost", "lastpost", "readpost", "boost", "favorite",
            "bookmark", "quote", "edit", "deletepost", "deletemessage", "vote",
            "thread", "person", "follow", "block", "mute", "filterperson",
            "hiddenpeople", "hashtags", "media", "openbrowser", "visibility", "search",
            "refresh", "older", "autoread", "dismiss", "clearbuffer", "lists",
            "managelists", "followedtags", "requests", "settings", "choosekeys", "help",
            "quit", "tgchats", "tgvoice", "tgspeed", "tgfirstunread", "tgpin",
            "tgpinned", "tggroup", "tgtopics", "tgreport", "tgnewgroup", "buffer1", "buffer2", "buffer3",
            "buffer4", "buffer5", "buffer6", "buffer7", "buffer8", "buffer9",
            "tgblocked", "tgstop", "signin", "profile", "signout", "tgsignin", "tgsignout", "moveup", "movedown", "startempty", "neworder", "times", "hideboosts", "noemojis", "showapp", "textsize", "contrast", "sounds", "pictures", "inlinepictures", "fun", "autofetch", "checkatstart", "startwithwindows", "keepopen", "globalkeys", "choosesounds", "soundfolder", "filters", "checkupdate", "about"
        };

        static readonly Dictionary<string, int> Codes = MakeCodes();

        static Dictionary<string, int> MakeCodes()
        {
            var c = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (char ch = 'A'; ch <= 'Z'; ch++) c[ch.ToString()] = ch;
            for (char ch = '0'; ch <= '9'; ch++) c[ch.ToString()] = ch;
            for (int i = 1; i <= 12; i++) c["F" + i] = 0x6F + i;
            c["Up"] = 0x26; c["Down"] = 0x28; c["Left"] = 0x25; c["Right"] = 0x27;
            c["Home"] = 0x24; c["End"] = 0x23; c["PageUp"] = 0x21; c["PageDown"] = 0x22;
            c["Num0"] = 0x60; c["Num1"] = 0x61; c["Num2"] = 0x62; c["Num3"] = 0x63; c["Num4"] = 0x64; c["Num5"] = 0x65; c["Num6"] = 0x66; c["Num7"] = 0x67; c["Num8"] = 0x68; c["Num9"] = 0x69; c["NumPlus"] = 0x6B; c["NumMinus"] = 0x6D; c["NumMultiply"] = 0x6A; c["NumDivide"] = 0x6F; c["NumDecimal"] = 0x6E; c["Minus"] = 0xBD; c["Equals"] = 0xBB; c["Semicolon"] = 0xBA; c["Quote"] = 0xDE; c["Backquote"] = 0xC0; c["LeftBracket"] = 0xDB; c["RightBracket"] = 0xDD; c["Backslash"] = 0xDC; c["Escape"] = 0x1B; c["Pause"] = 0x13; c["ScrollLock"] = 0x91; c["PrintScreen"] = 0x2C; c["NumLock"] = 0x90;
            c["Comma"] = 0xBC; c["Slash"] = 0xBF; c["Period"] = 0xBE; c["Tab"] = 0x09; c["Backspace"] = 0x08; c["Insert"] = 0x2D; c["Delete"] = 0x2E; c["Space"] = 0x20; c["Enter"] = 0x0D;
            return c;
        }

        /// <summary>The keys to choose from, in the order they are listed.</summary>
        public static readonly string[] KeyNames =
            Enumerable.Range('A', 26).Select(c => ((char)c).ToString())
            .Concat(Enumerable.Range('0', 10).Select(c => ((char)c).ToString()))
            .Concat(Enumerable.Range(1, 12).Select(i => "F" + i))
            .Concat(new[] { "Up", "Down", "Left", "Right", "Home", "End", "PageUp", "PageDown", "Insert", "Delete", "Backspace", "Tab", "Comma", "Period", "Slash", "Minus", "Equals", "Semicolon", "Quote", "Backquote", "LeftBracket", "RightBracket", "Backslash", "Escape", "Pause", "ScrollLock", "PrintScreen", "NumLock", "NumPlus", "NumMinus", "NumMultiply", "NumDivide", "NumDecimal", "Space", "Enter" })
            .Concat(Enumerable.Range(0, 10).Select(i => "Num" + i))
            .ToArray();

        /// <summary>The words for a key: "Up" is "Up arrow".</summary>
        public static string KeyLabel(string key)
        {
            switch (key)
            {
                case "Up": return "Up arrow";
                case "Down": return "Down arrow";
                case "Left": return "Left arrow";
                case "Right": return "Right arrow";
                case "PageUp": return "Page Up";
                case "PageDown": return "Page Down";
                case "ScrollLock": return "Scroll Lock";
                case "PrintScreen": return "Print Screen";
                case "NumLock": return "Num Lock";
                case "NumPlus": return "Number pad plus";
                case "NumMinus": return "Number pad minus";
                case "NumMultiply": return "Number pad times";
                case "NumDivide": return "Number pad divide";
                case "NumDecimal": return "Number pad point";
                case "LeftBracket": return "Left bracket";
                case "RightBracket": return "Right bracket";
                case "Backquote": return "Backtick";
                default: return key.Length == 4 && key.StartsWith("Num") && char.IsDigit(key[3]) ? "Number pad " + key[3] : key;
            }
        }

        public static string Default(string action)
        {
            string key;
            switch (action)
            {
                case "showhide": key = "B"; break;
                case "nextpost": key = "Down"; break;
                case "prevpost": key = "Up"; break;
                case "nextbuffer": key = "Right"; break;
                case "prevbuffer": key = "Left"; break;
                case "newpost": key = "N"; break;
                case "reply": key = "R"; break;
                case "firstpost": key = "Home"; break;
                case "lastpost": key = "End"; break;
                case "readpost": key = "Enter"; break;
                case "boost": key = "S"; break;
                case "favorite": key = "L"; break;
                case "bookmark": key = "K"; break;
                case "quote": key = "Q"; break;
                case "edit": key = "E"; break;
                case "deletepost": key = "Backspace"; break;
                case "deletemessage": key = "Z"; break;
                case "vote": key = "V"; break;
                case "thread": key = "T"; break;
                case "person": key = "I"; break;
                case "follow": key = "F"; break;
                case "block": key = "X"; break;
                case "mute": key = "M"; break;
                case "filterperson": key = "Y"; break;
                case "hiddenpeople": key = "U"; break;
                case "hashtags": key = "H"; break;
                case "media": key = "Space"; break;
                case "openbrowser": key = "O"; break;
                case "visibility": key = "F2"; break;
                case "search": key = "F3"; break;
                case "refresh": key = "F5"; break;
                case "older": key = "PageDown"; break;
                case "autoread": key = "A"; break;
                case "dismiss": key = "W"; break;
                case "clearbuffer": key = "F10"; break;
                case "lists": key = "F6"; break;
                case "managelists": key = "F7"; break;
                case "followedtags": key = "F8"; break;
                case "requests": key = "F9"; break;
                case "settings": key = "F11"; break;
                case "choosekeys": key = "F12"; break;
                case "help": key = "F1"; break;
                case "quit": key = "F4"; break;
                case "tgchats": key = "C"; break;
                case "tgvoice": key = "Insert"; break;
                case "tgspeed": key = "PageUp"; break;
                case "tgfirstunread": key = "J"; break;
                case "tgpin": key = "P"; break;
                case "tgpinned": key = "D"; break;
                case "tggroup": key = "G"; break;
                case "tgblocked": key = "Period"; break;
                case "tgstop": key = "Tab"; break;
                case "signin": key = "Minus"; break;
                case "profile": key = "Equals"; break;
                case "signout": key = "Semicolon"; break;
                case "tgsignin": key = "Quote"; break;
                case "tgsignout": key = "Backquote"; break;
                case "moveup": key = "LeftBracket"; break;
                case "movedown": key = "RightBracket"; break;
                case "startempty": key = "Backslash"; break;
                case "neworder": key = "Num0"; break;
                case "times": key = "Num1"; break;
                case "hideboosts": key = "Num2"; break;
                case "noemojis": key = "Num3"; break;
                case "showapp": key = "Num4"; break;
                case "textsize": key = "Num5"; break;
                case "contrast": key = "Num6"; break;
                case "sounds": key = "Num7"; break;
                case "pictures": key = "Num8"; break;
                case "inlinepictures": key = "Num9"; break;
                case "fun": key = "NumPlus"; break;
                case "autofetch": key = "NumMinus"; break;
                case "checkatstart": key = "NumMultiply"; break;
                case "startwithwindows": key = "NumDivide"; break;
                case "keepopen": key = "NumDecimal"; break;
                case "globalkeys": return "";
                case "choosesounds": key = "NumLock"; break;
                case "soundfolder": key = "PrintScreen"; break;
                case "filters": key = "Escape"; break;
                case "checkupdate": key = "Pause"; break;
                case "about": key = "ScrollLock"; break;
                case "tgtopics": key = "Comma"; break;
                case "tgreport": key = "Slash"; break;
                case "tgnewgroup": key = "0"; break;
                case "buffer1": key = "1"; break;
                case "buffer2": key = "2"; break;
                case "buffer3": key = "3"; break;
                case "buffer4": key = "4"; break;
                case "buffer5": key = "5"; break;
                case "buffer6": key = "6"; break;
                case "buffer7": key = "7"; break;
                case "buffer8": key = "8"; break;
                case "buffer9": key = "9"; break;
                default: return "";
            }
            // Windows+Control+Alt, because Windows keeps most other Windows-key combinations for itself.
            return "Win+Ctrl+Alt+" + key;
        }

        /// <summary>What is set for an action: the standard keys unless changed. Empty means turned off.</summary>
        public static string Current(Settings s, string action)
        {
            var mine = s == null || s.Hotkeys == null ? null : s.Hotkeys.FirstOrDefault(h => h.Action == action);
            return mine == null ? Default(action) : (mine.Keys ?? "");
        }

        /// <summary>Reads "Win+Ctrl+Alt+B". Needs at least one of Windows, Control, Alt or Shift, so a plain key is never taken over.</summary>
        public static bool TryParse(string text, out int mods, out int vk)
        {
            mods = 0; vk = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var parts = text.Split('+').Select(p => p.Trim()).ToArray();
            for (int i = 0; i < parts.Length - 1; i++)
            {
                switch (parts[i].ToLowerInvariant())
                {
                    case "win": case "windows": mods |= Win; break;
                    case "ctrl": case "control": mods |= Control; break;
                    case "alt": mods |= Alt; break;
                    case "shift": mods |= Shift; break;
                    default: return false;
                }
            }
            return mods != 0 && Codes.TryGetValue(parts[parts.Length - 1], out vk);
        }

        public static string Make(int mods, string key)
        {
            return ((mods & Win) != 0 ? "Win+" : "") + ((mods & Control) != 0 ? "Ctrl+" : "")
                 + ((mods & Alt) != 0 ? "Alt+" : "") + ((mods & Shift) != 0 ? "Shift+" : "") + key;
        }

        /// <summary>For speaking: "Windows plus Control plus Alt plus Up arrow".</summary>
        public static string Spoken(string text)
        {
            int mods, vk;
            if (!TryParse(text, out mods, out vk)) return "";
            var key = text.Split('+').Last().Trim();
            var name = KeyNames.FirstOrDefault(k => string.Equals(k, key, StringComparison.OrdinalIgnoreCase)) ?? key;
            var words = new List<string>();
            if ((mods & Win) != 0) words.Add("Windows");
            if ((mods & Control) != 0) words.Add("Control");
            if ((mods & Alt) != 0) words.Add("Alt");
            if ((mods & Shift) != 0) words.Add("Shift");
            words.Add(KeyLabel(name));
            return string.Join(" plus ", words);
        }
    }
}
