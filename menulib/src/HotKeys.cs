using System;
using System.Linq;

namespace MimesisMenuLib
{
    /// <summary>Key names as Unity's old and new input systems write them.</summary>
    internal static class HotKeys
    {
        /// <summary>The Windows code of a key, or 0 if there is none that could open a menu.</summary>
        public static int VirtualKey(string name)
        {
            name = name.Trim().ToLowerInvariant();
            if (name.Length == 1 && (char.IsDigit(name[0]) || name[0] >= 'a' && name[0] <= 'z')) return char.ToUpperInvariant(name[0]);
            if (name.Length is 2 or 3 && name[0] == 'f' && int.TryParse(name.Substring(1), out int f) && f >= 1 && f <= 24) return 0x70 + f - 1;
            foreach (string digit in new[] { "digit", "alpha" })
                if (name.Length == 6 && name.StartsWith(digit, StringComparison.Ordinal) && char.IsDigit(name[5])) return name[5];
            foreach (string pad in new[] { "numpad", "keypad" })
                if (name.Length == 7 && name.StartsWith(pad, StringComparison.Ordinal) && char.IsDigit(name[6])) return 0x60 + name[6] - '0';
            return name switch
            {
                "insert" => 0x2D, "delete" => 0x2E, "home" => 0x24, "end" => 0x23, "pageup" => 0x21, "pagedown" => 0x22,
                "tab" => 0x09, "backquote" => 0xC0, "pause" => 0x13, "scrolllock" => 0x91,
                "minus" => 0xBD, "equals" => 0xBB, "semicolon" => 0xBA, "comma" => 0xBC, "period" => 0xBE, "slash" => 0xBF, "backslash" => 0xDC,
                "leftbracket" => 0xDB, "rightbracket" => 0xDD, "quote" => 0xDE,
                _ => 0,
            };
        }

        /// <summary>True if a setting of this name most likely holds the key that opens a mod's menu.</summary>
        public static bool OpensMenu(string setting)
        {
            string name = new string(setting.Where(char.IsLetter).ToArray()).ToLowerInvariant();
            if (new[] { "togglekey", "openkey", "hotkey", "togglehotkey", "uikey", "toggleui", "openui", "keytoggle" }.Contains(name)) return true;
            return new[] { "menu", "panel", "overlay", "window", "settings", "gui" }.Any(name.Contains);
        }
    }
}
