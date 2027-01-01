using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MimesisUi
{
    /// <summary>Keeps our panels and the game's own menus out of each other's way.</summary>
    internal static class GameMenus
    {
        private static GameObject? _shield;

        /// <summary>Closes the Settings screen and the Esc menu, if they are open.</summary>
        internal static void Close()
        {
            UIManager? ui = Hub.s != null ? Hub.s.uiman : null;
            if (ui == null) return;
            if (ui.settingsUI != null && ui.settingsUI.gameObject.activeSelf) ui.CloseGameSettings(); // goes back to the menu before it
            if (ui.inGameMenu != null && ui.isGameMenuOpen) ui.CloseInGameMenu();
        }

        /// <summary>An invisible sheet over all of the game's menus, so that clicks on a panel do not reach the buttons behind it.</summary>
        internal static void Shield(bool on)
        {
            if (on && _shield == null)
            {
                _shield = new GameObject("MimesisUi click shield", typeof(Canvas), typeof(GraphicRaycaster));
                Object.DontDestroyOnLoad(_shield);
                Canvas canvas = _shield.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = short.MaxValue;
                var sheet = new GameObject("sheet", typeof(Image));
                sheet.transform.SetParent(_shield.transform, false);
                sheet.GetComponent<Image>().color = Color.clear;
                var rect = (RectTransform)sheet.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }
            if (_shield != null) _shield.SetActive(on);
            // Otherwise Enter in a text box would press the button that was clicked last.
            if (on && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }
    }
}
