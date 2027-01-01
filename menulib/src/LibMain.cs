using System;
using System.Collections.Generic;
using MelonLoader;
using MimesisMenuLib;
using MimesisUi;
using UnityEngine;

[assembly: MelonInfo(typeof(LibMain), "MimesisMenuLib", "1.1.2", "Lordfulger")]
[assembly: MelonGame("ReLUGames", "MIMESIS")]

namespace MimesisMenuLib
{
    /// <summary>The Mods buttons in the game's menus and the list behind it.</summary>
    public sealed class LibMain : MelonMod
    {
        /// <summary>What players see. The MelonInfo name stays MimesisMenuLib: other mods find the library by it.</summary>
        internal const string DisplayName = "Mimesis Color Customization Lib";

        internal static MelonLogger.Instance Log = null!;

        private readonly PanelCanvas _canvas = new PanelCanvas();
        private readonly ModsPanel _panel = new ModsPanel();
        private readonly MenuButton[] _buttons = { new EscMenuButton(), new SettingsButton() };
        private MenuButton? _from; // the button that opened the list
        private readonly HashSet<string> _reported = new HashSet<string>();
        private List<ModItem> _mods = new List<ModItem>();
        private bool _open, _keyDown;
        private int _keyToSend;
        private float _keyAt;

        public override void OnEarlyInitializeMelon() => Log = LoggerInstance;

        public override void OnUpdate() => Try("updating the Mods list", () =>
        {
            SendKeys();
            foreach (MenuButton button in _buttons)
                if (button.TakeClick() && !_open) { _from = button; Open(); }
            if (_open && _from?.IsShown != true) Close();
            if (_open) _canvas.ReadInput();
            foreach (MenuButton button in _buttons) Try("adding a Mods button", button.Update);
        });

        public override void OnLateUpdate()
        {
            if (_open) PanelCanvas.KeepCursorFree();
        }

        public override void OnGUI()
        {
            if (_open) Try("drawing the Mods list", () => _canvas.Draw(input => { if (!_panel.Draw(_canvas, input, _mods)) Close(); }));
        }

        private void Open()
        {
            _mods = ModSettings.List(
                open => { LeaveMenus(); Try("opening another mod's menu", open); },
                (name, key) =>
                {
                    LeaveMenus();
                    Log.Msg($"Pressing {name} to open another mod's menu.");
                    _keyToSend = key;
                    _keyAt = Time.unscaledTime + 0.2f; // once the menus are gone
                });
            _panel.Open();
            _open = true;
            _canvas.Listen(true);
        }

        private void Close()
        {
            if (!_open) return;
            _open = false;
            _canvas.Listen(false);
            ModSettings.Save();
        }

        private void LeaveMenus()
        {
            Close();
            GameMenus.Close();
        }

        /// <summary>Presses the key of another mod's menu, and lets go of it a moment later.</summary>
        private void SendKeys()
        {
            if (_keyToSend == 0 || Time.unscaledTime < _keyAt) return;
            _keyDown = !_keyDown;
            ModSettings.SendKey(_keyToSend, _keyDown);
            if (_keyDown) _keyAt = Time.unscaledTime + 0.08f;
            else _keyToSend = 0;
        }

        /// <summary>Must never break the game: log each kind of failure once and carry on.</summary>
        private void Try(string what, Action action)
        {
            try { action(); }
            catch (Exception e)
            {
                if (_reported.Add(what + e.GetType().Name)) Log.Error($"Problem while {what}: {e}");
            }
        }
    }
}
