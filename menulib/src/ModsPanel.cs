using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MimesisUi;

namespace MimesisMenuLib
{
    internal enum SettingKind { Heading, Switch, Choice, Number, Text, Button, Fixed }

    /// <summary>One setting of a mod. Free of the mod loader, so the tests can use the page.</summary>
    internal sealed class ModSetting
    {
        public string Name = "", Description = "";
        public SettingKind Kind;
        public Func<string> Get = () => "";
        /// <summary>Takes the new value as text. False if it is not acceptable.</summary>
        public Func<string, bool> Set = _ => false;
        public Action? Reset;
        public string[] Choices = Array.Empty<string>();
        public double? Min, Max;
        public bool Whole;
    }

    internal sealed class ModItem
    {
        public string Name = "", Version = "", Author = "";
        /// <summary>Opens the mod's own menu, if it is known how.</summary>
        public Action? OpenMenu;
        public string MenuLabel = "";
        /// <summary>Clicking the mod goes straight to its menu, without a settings page.</summary>
        public bool MenuOnly;
        /// <summary>Asked for when the mod is clicked.</summary>
        public Func<List<ModSetting>> Settings = () => new List<ModSetting>();
    }

    /// <summary>The list behind the Mods button of the Esc menu, and a settings page per mod. Free of Unity, see <see cref="PanelUi"/>.</summary>
    internal sealed class ModsPanel
    {
        private const float Width = 760f, RowHeight = 58f, SettingHeight = 62f;
        private const int VisibleRows = 11;
        private readonly PanelUi _ui = new PanelUi();
        private float _scroll, _settingScroll;
        private ModItem? _mod;
        private List<ModSetting> _settings = new List<ModSetting>();
        private ModSetting? _typing; // the text field in use
        private string _typed = "";

        /// <summary>Back to the list, keeping nothing half-typed.</summary>
        public void Open()
        {
            _mod = null;
            _typing = null;
            _scroll = 0f;
        }

        /// <summary>Returns false once the player wants it closed.</summary>
        public bool Draw(ICanvas canvas, PanelInput input, IReadOnlyList<ModItem> mods)
        {
            _ui.Begin(canvas, input);
            const float height = 34 + 12 + VisibleRows * RowHeight + 116;
            float x = Math.Max(0f, (input.ScreenWidth - Width) / 2), y = Math.Max(0f, (input.ScreenHeight - height) / 2);
            canvas.Fill(new Box(x - 2, y - 2, Width + 4, height + 4), PanelUi.Accent);
            canvas.Fill(new Box(x, y, Width, height), PanelUi.Back);
            canvas.Fill(new Box(x, y, Width, 34), PanelUi.Raised);
            canvas.Text(new Box(x + 14, y, Width - 60, 34), _mod == null ? $"Mods ({mods.Count})" : $"{_mod.Name} {_mod.Version}", 16, PanelUi.Ink);
            bool open = !_ui.Button(new Box(x + Width - 36, y + 4, 30, 26), "X");
            FinishTyping();

            var list = new Box(x + 14, y + 46, Width - 28, VisibleRows * RowHeight);
            var under = new Box(x + 14, list.Y + list.H + 8, Width - 28, 50);
            var bottom = new Box(x + Width / 2 - 80, y + height - 42, 160, 30);
            if (_mod == null)
            {
                DrawList(list, mods);
                canvas.Text(under, "Click a mod to open its menu or settings.", 13, PanelUi.Dim, true);
                return !_ui.Button(bottom, "Back") && open;
            }

            DrawSettings(list, under);
            if (_mod?.OpenMenu != null && _ui.Button(new Box(x + 14, bottom.Y, 260, 30), _mod.MenuLabel)) _mod.OpenMenu();
            if (_ui.Button(bottom with { X = x + Width - 174 }, "All mods")) { FinishTyping(true); _mod = null; }
            return open;
        }

        private void DrawList(Box box, IReadOnlyList<ModItem> mods)
        {
            ModItem? clicked = null;
            _ui.Grid("mods", box, ref _scroll, mods.Count, 1, RowHeight, (row, i) =>
            {
                ModItem mod = mods[i];
                if (_ui.Button(row, "")) clicked = mod;
                _ui.Canvas.Text(new Box(row.X + 12, row.Y + 4, row.W - 170, 26), mod.Name, 16, PanelUi.Ink);
                _ui.Canvas.Text(new Box(row.X + 12, row.Y + 28, row.W - 170, 20), mod.Author.Length > 0 ? "by " + mod.Author : "", 12, PanelUi.Dim);
                _ui.Canvas.Text(new Box(row.X + row.W - 150, row.Y, 100, row.H), mod.Version, 14, PanelUi.Accent, true);
                _ui.Canvas.Text(new Box(row.X + row.W - 36, row.Y, 24, row.H), ">", 16, PanelUi.Dim, true);
            });
            if (clicked == null) return;
            if (clicked.MenuOnly && clicked.OpenMenu != null) { clicked.OpenMenu(); return; }
            _mod = clicked;
            _settings = clicked.Settings();
            _settingScroll = 0f;
        }

        private void DrawSettings(Box box, Box under)
        {
            if (_settings.Count == 0)
            {
                _ui.Canvas.Text(box, _mod!.OpenMenu != null ? "This mod has a menu of its own. Open it with the button below." : "This mod has no settings that can be changed here.", 15, PanelUi.Dim, true);
                return;
            }
            string help = "Changes are saved. Some mods only use them after a restart or in the next lobby.";
            _ui.Grid("settings", box, ref _settingScroll, _settings.Count, 1, SettingHeight, (row, i) =>
            {
                ModSetting s = _settings[i];
                if (s.Kind == SettingKind.Heading)
                {
                    _ui.Canvas.Text(new Box(row.X + 4, row.Y + 20, row.W, row.H - 20), s.Name, 17, PanelUi.Accent);
                    return;
                }
                _ui.Canvas.Fill(row, 0x2A232B); // darker than the buttons on it
                _ui.Canvas.Text(new Box(row.X + 12, row.Y + 4, 380, 24), s.Name, 15, PanelUi.Ink);
                _ui.Canvas.Text(new Box(row.X + 12, row.Y + 28, 380, 26), s.Description, 9, PanelUi.Dim);
                if (_ui.Over(row) && s.Description.Length > 0) help = s.Description;
                Control(s, "setting" + i, new Box(row.X + 404, row.Y + 14, 230, 30));
                if (s.Reset != null && _ui.Button(new Box(row.X + row.W - 74, row.Y + 14, 64, 30), "Default", false, 12)) s.Reset();
            });
            _ui.Canvas.Text(under, help, 11, PanelUi.Ink);
        }

        private void Control(ModSetting s, string id, Box box)
        {
            string value = s.Get();
            switch (s.Kind)
            {
                case SettingKind.Switch:
                    bool on = value == "true";
                    if (_ui.Button(box with { W = 100 }, on ? "On" : "Off", on)) s.Set(on ? "false" : "true");
                    return;
                case SettingKind.Choice:
                    int at = Array.IndexOf(s.Choices, value), count = s.Choices.Length;
                    if (_ui.Button(box with { W = 28 }, "<")) s.Set(s.Choices[(Math.Max(at, 0) + count - 1) % count]);
                    _ui.Canvas.Text(new Box(box.X + 28, box.Y, box.W - 56, box.H), value, 14, PanelUi.Ink, true);
                    if (_ui.Button(new Box(box.X + box.W - 28, box.Y, 28, box.H), ">")) s.Set(s.Choices[(at + 1) % count]);
                    return;
                case SettingKind.Number when s.Min.HasValue && s.Max.HasValue:
                    double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double now);
                    double span = s.Max.Value - s.Min.Value;
                    if (_ui.Track(id, box with { W = 140 }, (float)((now - s.Min.Value) / span)) is float part)
                    {
                        double next = s.Min.Value + span * part;
                        next = s.Whole ? Math.Round(next) : Math.Round(next, span > 20 ? 1 : 2);
                        if (next != now) s.Set(next.ToString("0.####", CultureInfo.InvariantCulture));
                    }
                    Field(s, id + "text", new Box(box.X + 150, box.Y, 80, box.H), s.Get());
                    return;
                case SettingKind.Button:
                    if (_ui.Button(box, value)) s.Set("");
                    return;
                case SettingKind.Fixed:
                    _ui.Canvas.Text(box, value, 13, PanelUi.Dim);
                    return;
                default:
                    Field(s, id + "text", box, value);
                    return;
            }
        }

        private void Field(ModSetting s, string id, Box box, string value)
        {
            string text = _typing == s ? _typed : value;
            if (!_ui.TextField(id, box, ref text, 500)) return;
            if (_typing != s) _typing = s; // the first key already counts
            _typed = text;
            if (_ui.Input.Enter) { FinishTyping(true); _ui.Unfocus(); }
        }

        /// <summary>A typed value counts once the player presses Enter or clicks elsewhere, so that half a number is never used.</summary>
        private void FinishTyping(bool now = false)
        {
            if (_typing == null || !(now || _ui.Input.Pressed)) return;
            if (_typed != _typing.Get()) _typing.Set(_typed.Trim());
            _typing = null;
        }
    }
}
