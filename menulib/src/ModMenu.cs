using System;
using System.Collections.Generic;
using System.Globalization;
using MelonLoader;

namespace MimesisMenuLib
{
    /// <summary>
    /// For other mods: adds your own menu or settings to your entry in the Mods list of the Esc menu.
    /// Mods that do nothing are listed too, with their MelonPreferences as settings.
    /// Call this from OnLateInitializeMelon or later, and pass your own mod (<c>this</c>) first.
    /// </summary>
    public static class ModMenu
    {
        internal sealed class Entry
        {
            internal Action? Open;
            internal bool Direct, ShowPreferences = true;
            internal readonly List<ModSetting> Settings = new List<ModSetting>();
        }

        private static readonly Dictionary<MelonBase, Entry> Entries = new Dictionary<MelonBase, Entry>();

        internal static Entry? Of(MelonBase mod) => Entries.TryGetValue(mod, out Entry entry) ? entry : null;

        /// <summary>Opens your own menu when your mod is chosen. The game's own menus are closed first. This can happen in the main menu too, where there is no player yet.</summary>
        /// <param name="open">Shows your menu.</param>
        /// <param name="direct">True: clicking your mod opens your menu at once. False: it shows the settings page with a button for your menu.</param>
        public static void SetMenu(MelonBase mod, Action open, bool direct = true)
        {
            Entry entry = For(mod);
            entry.Open = open ?? throw new ArgumentNullException(nameof(open));
            entry.Direct = direct;
        }

        /// <summary>Whether your MelonPreferences show up as settings by themselves. They do unless you turn that off.</summary>
        public static void ShowPreferences(MelonBase mod, bool show) => For(mod).ShowPreferences = show;

        public static void AddHeading(MelonBase mod, string text) => Add(mod, SettingKind.Heading, text, "");

        public static void AddSwitch(MelonBase mod, string name, Func<bool> get, Action<bool> set, string description = "")
        {
            ModSetting s = Add(mod, SettingKind.Switch, name, description);
            s.Get = Reader(name, () => get() ? "true" : "false");
            s.Set = Writer(name, text => set(text == "true"));
        }

        /// <summary>A slider with a number box. <paramref name="whole"/> allows whole numbers only.</summary>
        public static void AddNumber(MelonBase mod, string name, float min, float max, Func<float> get, Action<float> set, bool whole = false, string description = "")
        {
            if (!(max > min)) throw new ArgumentException("max must be greater than min");
            ModSetting s = Add(mod, SettingKind.Number, name, description);
            s.Min = min;
            s.Max = max;
            s.Whole = whole;
            s.Get = Reader(name, () => get().ToString("0.####", CultureInfo.InvariantCulture));
            s.Set = text =>
            {
                if (!float.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out float value) || float.IsNaN(value)) return false;
                value = Math.Max(min, Math.Min(max, whole ? (float)Math.Round(value) : value));
                return Writer(name, _ => set(value))(text);
            };
        }

        public static void AddChoice(MelonBase mod, string name, string[] choices, Func<string> get, Action<string> set, string description = "")
        {
            if (choices == null || choices.Length == 0) throw new ArgumentException("There must be at least one choice", nameof(choices));
            ModSetting s = Add(mod, SettingKind.Choice, name, description);
            s.Choices = (string[])choices.Clone();
            s.Get = Reader(name, get);
            s.Set = Writer(name, set);
        }

        public static void AddText(MelonBase mod, string name, Func<string> get, Action<string> set, string description = "")
        {
            ModSetting s = Add(mod, SettingKind.Text, name, description);
            s.Get = Reader(name, get);
            s.Set = Writer(name, set);
        }

        public static void AddButton(MelonBase mod, string name, string label, Action click, string description = "")
        {
            ModSetting s = Add(mod, SettingKind.Button, name, description);
            s.Get = () => label;
            s.Set = Writer(name, _ => click());
        }

        private static ModSetting Add(MelonBase mod, SettingKind kind, string name, string description)
        {
            var setting = new ModSetting { Kind = kind, Name = name ?? "", Description = description ?? "" };
            For(mod).Settings.Add(setting);
            return setting;
        }

        private static Entry For(MelonBase mod)
        {
            if (mod == null) throw new ArgumentNullException(nameof(mod));
            if (!Entries.TryGetValue(mod, out Entry entry)) Entries[mod] = entry = new Entry();
            return entry;
        }

        // Another mod's mistake must not break the page, nor fill the log sixty times a second.
        private static Func<string> Reader(string name, Func<string> get)
        {
            bool reported = false;
            return () =>
            {
                try { return get() ?? ""; }
                catch (Exception e)
                {
                    if (!reported) LibMain.Log.Warning($"Setting '{name}' could not be read: {e}");
                    reported = true;
                    return "";
                }
            };
        }

        private static Func<string, bool> Writer(string name, Action<string> set) => text =>
        {
            try { set(text); return true; }
            catch (Exception e) { LibMain.Log.Warning($"Setting '{name}' could not be changed: {e}"); return false; }
        };
    }
}
