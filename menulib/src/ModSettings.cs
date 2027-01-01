using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using MelonLoader;
using MelonLoader.Preferences;
using UnityEngine;

namespace MimesisMenuLib
{
    /// <summary>Finds what each loaded mod lets the player change: its MelonLoader preferences and the key of its own menu.</summary>
    internal static class ModSettings
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        private static readonly HashSet<MelonPreferences_Category> Changed = new HashSet<MelonPreferences_Category>();

        internal static List<ModItem> List(Action<Action> openMenu, Action<string, int> openWithKey)
        {
            MelonBase[] melons = MelonBase.RegisteredMelons.Where(m => m.Info != null).ToArray();
            Dictionary<MelonPreferences_Category, MelonBase> owners = Owners(melons);
            var items = new List<ModItem>();
            foreach (MelonBase melon in melons)
            {
                var item = new ModItem { Name = melon is LibMain ? LibMain.DisplayName : melon.Info.Name ?? "?", Version = melon.Info.Version ?? "", Author = melon.Info.Author ?? "" };
                items.Add(item);
                MelonPreferences_Category[] own = MelonPreferences.Categories.Where(c => owners.TryGetValue(c, out MelonBase owner) && owner == melon).ToArray();
                ModMenu.Entry? entry = ModMenu.Of(melon);
                item.Settings = () => (entry?.Settings ?? Enumerable.Empty<ModSetting>())
                    .Concat(entry == null || entry.ShowPreferences ? SettingsOf(own) : Enumerable.Empty<ModSetting>()).ToList();
                if (entry?.Open is Action open)
                {
                    item.MenuLabel = "Open its menu";
                    item.OpenMenu = () => openMenu(open);
                    item.MenuOnly = entry.Direct;
                }
                else if (MenuKey(melon, own) is string key)
                {
                    item.MenuLabel = $"Open its menu ({key})";
                    item.OpenMenu = () => openWithKey(key, HotKeys.VirtualKey(key));
                }
            }
            items.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));

            MelonPreferences_Category[] rest = MelonPreferences.Categories.Where(c => !owners.ContainsKey(c) && !c.IsHidden && c.Entries.Any(e => !e.IsHidden)).ToArray();
            if (rest.Length > 0) items.Add(new ModItem { Name = "Other settings", Author = "", Settings = () => SettingsOf(rest) });
            return items;
        }

        internal static void Save()
        {
            foreach (MelonPreferences_Category category in Changed) category.SaveToFile(false);
            Changed.Clear();
        }

        /// <summary>MelonLoader does not record who made a category, but mods keep theirs in a field. Failing that, go by name.</summary>
        private static Dictionary<MelonPreferences_Category, MelonBase> Owners(MelonBase[] melons)
        {
            var owners = new Dictionary<MelonPreferences_Category, MelonBase>();
            void Claim(object? value, MelonBase melon)
            {
                MelonPreferences_Category? category = value as MelonPreferences_Category ?? (value as MelonPreferences_Entry)?.Category;
                if (category != null && !owners.ContainsKey(category)) owners[category] = melon;
            }
            static bool Holds(FieldInfo f) => typeof(MelonPreferences_Category).IsAssignableFrom(f.FieldType) || typeof(MelonPreferences_Entry).IsAssignableFrom(f.FieldType);

            foreach (MelonBase melon in melons)
                foreach (Type type in TypesOf(melon))
                {
                    if (type.ContainsGenericParameters) continue;
                    FieldInfo[] fields;
                    try { fields = type.GetFields(Any | BindingFlags.Static | BindingFlags.Instance).Where(Holds).ToArray(); }
                    catch (Exception) { continue; } // refers to something that is not installed
                    foreach (FieldInfo field in fields)
                        try { if (field.IsStatic || type.IsInstanceOfType(melon)) Claim(field.GetValue(field.IsStatic ? null : melon), melon); }
                        catch (Exception) { }
                }

            foreach (MelonPreferences_Category category in MelonPreferences.Categories.Where(c => !owners.ContainsKey(c)))
            {
                string id = Plain(category.Identifier);
                MelonBase? best = melons.Where(m => new[] { m.Info.Name, m.MelonAssembly?.Assembly?.GetName().Name }.Select(Plain).Any(n => n.Length > 3 && id.Length > 3 && (id.StartsWith(n) || n.StartsWith(id))))
                    .OrderByDescending(m => Plain(m.Info.Name).Length).FirstOrDefault();
                if (best != null) owners[category] = best;
            }
            return owners;
        }

        private static string Plain(string? name) => new string((name ?? "").Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

        private static IEnumerable<Type> TypesOf(MelonBase melon)
        {
            Assembly? assembly = melon.MelonAssembly?.Assembly;
            if (assembly == null) return Array.Empty<Type>();
            try { return assembly.GetTypes(); }
            catch (ReflectionTypeLoadException e) { return e.Types.Where(t => t != null); }
        }

        private static string? MenuKey(MelonBase melon, MelonPreferences_Category[] categories)
        {
            foreach (MelonPreferences_Entry entry in categories.SelectMany(c => c.Entries))
                if (HotKeys.OpensMenu(entry.Identifier) && entry.GetValueAsString() is string key && HotKeys.VirtualKey(key) != 0) return key;

            // Others keep it in a field of the mod itself.
            for (Type? type = melon.GetType(); type != null && type.Assembly == melon.GetType().Assembly; type = type.BaseType)
                foreach (FieldInfo field in type.GetFields(Any | BindingFlags.Static | BindingFlags.Instance))
                {
                    if (field.FieldType != typeof(KeyCode) && field.FieldType != typeof(UnityEngine.InputSystem.Key)) continue;
                    if (!HotKeys.OpensMenu(field.Name)) continue;
                    string? key = field.GetValue(field.IsStatic ? null : melon)?.ToString();
                    if (key != null && HotKeys.VirtualKey(key) != 0) return key;
                }
            return null;
        }

        private static List<ModSetting> SettingsOf(MelonPreferences_Category[] categories)
        {
            var list = new List<ModSetting>();
            foreach (MelonPreferences_Category category in categories)
            {
                if (category.IsHidden) continue;
                MelonPreferences_Entry[] entries = category.Entries.Where(e => !e.IsHidden).ToArray();
                if (entries.Length == 0) continue;
                if (categories.Length > 1) list.Add(new ModSetting { Kind = SettingKind.Heading, Name = category.DisplayName ?? category.Identifier });
                list.AddRange(entries.Select(SettingOf));
            }
            return list;
        }

        private static ModSetting SettingOf(MelonPreferences_Entry entry)
        {
            Type type = entry.GetReflectedType();
            var setting = new ModSetting
            {
                Name = string.IsNullOrWhiteSpace(entry.DisplayName) ? entry.Identifier : entry.DisplayName,
                Description = (entry.Description ?? "").Replace('\n', ' '),
                Whole = type != typeof(float) && type != typeof(double) && type != typeof(decimal),
            };
            if (type == typeof(bool)) setting.Kind = SettingKind.Switch;
            else if (type.IsEnum && !type.IsDefined(typeof(FlagsAttribute), false) && Enum.GetNames(type).Length <= 24)
            {
                setting.Kind = SettingKind.Choice;
                setting.Choices = Enum.GetNames(type);
            }
            else if (type == typeof(string) || type.IsEnum) setting.Kind = SettingKind.Text;
            else if (type.IsPrimitive && type != typeof(char) || type == typeof(decimal))
            {
                setting.Kind = SettingKind.Number;
                if (entry.Validator is IValueRange range)
                    try
                    {
                        double min = Convert.ToDouble(range.MinValue, CultureInfo.InvariantCulture), max = Convert.ToDouble(range.MaxValue, CultureInfo.InvariantCulture);
                        if (max - min < 1e6) { setting.Min = min; setting.Max = max; } // a slider over billions is of no use
                    }
                    catch (Exception) { }
            }
            else setting.Kind = SettingKind.Fixed; // lists, colors and so on: only in the file

            setting.Get = () => entry.BoxedValue switch
            {
                null => "",
                bool on => on ? "true" : "false",
                IFormattable number when type.IsPrimitive || type == typeof(decimal) => number.ToString(null, CultureInfo.InvariantCulture),
                object other => other.ToString() ?? "",
            };
            setting.Set = text =>
            {
                object value;
                try
                {
                    value = type == typeof(string) ? text : type.IsEnum ? Enum.Parse(type, text, true)
                        : Convert.ChangeType(text.Replace(',', '.'), type, CultureInfo.InvariantCulture);
                }
                catch (Exception) { return false; } // not a value of this kind: the old one stays
                return Change(() => entry.BoxedValue = value);
            };
            if (setting.Kind != SettingKind.Fixed) setting.Reset = () => Change(entry.ResetToDefault);
            return setting;

            bool Change(Action change)
            {
                Changed.Add(entry.Category);
                // The other mod reacts right here, and its mistakes must not break the page.
                try { change(); return true; }
                catch (Exception e) { LibMain.Log.Warning($"'{entry.Identifier}' of '{entry.Category.Identifier}' did not take the change: {e}"); return false; }
            }
        }

        [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] private static extern uint MapVirtualKey(uint code, uint kind);

        /// <summary>Presses or lets go of a key for the game window, which works however the other mod reads the keyboard.</summary>
        internal static void SendKey(int key, bool down)
        {
            bool extended = key >= 0x21 && key <= 0x2E; // page, arrow, insert and delete keys
            keybd_event((byte)key, (byte)MapVirtualKey((uint)key, 0), (extended ? 1u : 0u) | (down ? 0u : 2u), UIntPtr.Zero);
        }
    }
}
