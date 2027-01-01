using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MimesisMenuLib
{
    /// <summary>A Mods button in one of the game's menus: a copy of a button that is already there, so it looks and sounds the same.</summary>
    internal abstract class MenuButton
    {
        private UIPrefabScript? _menu;
        private bool _added, _clicked, _reported;

        protected abstract UIPrefabScript? Find(UIManager ui);
        protected abstract void Add(UIPrefabScript menu);

        internal bool IsShown => _menu != null && _menu.gameObject.activeInHierarchy;

        /// <summary>True once after each click.</summary>
        internal bool TakeClick()
        {
            bool clicked = _clicked;
            _clicked = false;
            return clicked;
        }

        internal void Update()
        {
            UIPrefabScript? menu = Hub.s != null && Hub.s.uiman != null ? Find(Hub.s.uiman) : null;
            if (menu != _menu)
            {
                _menu = menu;
                _added = _reported = false;
            }
            if (_added || !IsShown) return;
            // Its own scale, not lossyScale: that one is always tiny on a canvas drawn by a camera.
            Vector3 scale = _menu!.transform.localScale;
            bool folded = Mathf.Min(Mathf.Abs(scale.x), Mathf.Abs(scale.y)) < 0.01f; // nothing can be measured yet
            if (!_reported)
            {
                _reported = true;
                Canvas canvas = _menu.GetComponentInParent<Canvas>();
                LibMain.Log.Msg($"{GetType().Name}: {_menu.name} is open ({(canvas != null ? canvas.rootCanvas.renderMode.ToString() : "no canvas")}, scale {scale.x:0.###},{scale.y:0.###}, in the world {_menu.transform.lossyScale.x:0.#####}{(folded ? ", waiting for it to unfold" : "")}).");
            }
            if (folded) return;
            _added = true; // even if it fails: once is enough
            Add(menu!);
        }

        protected Transform Copy(Transform source, string label)
        {
            GameObject copy = Object.Instantiate(source.gameObject, source.parent);
            copy.name = "MimesisMenuLib Mods button";
            UIApplyL10N[] translated = copy.GetComponentsInChildren<UIApplyL10N>(true);
            TMP_Text[] texts = translated.Select(t => t.GetComponent<TMP_Text>()).Where(t => t != null).ToArray();
            if (texts.Length == 0) texts = copy.GetComponentsInChildren<TMP_Text>(true);
            // These would turn the copy back into what it was copied from.
            foreach (UIApplyL10N t in translated) Object.DestroyImmediate(t);
            foreach (UIElementMarker marker in copy.GetComponentsInChildren<UIElementMarker>(true)) Object.DestroyImmediate(marker);
            foreach (TMP_Text text in texts) text.text = label;
            Button button = copy.GetComponentInChildren<Button>(true);
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(() => _clicked = true);
            copy.transform.SetSiblingIndex(source.GetSiblingIndex() + 1);
            return copy.transform;
        }

        protected static bool HasLayout(Transform parent)
        {
            LayoutGroup layout = parent.GetComponent<LayoutGroup>();
            return layout != null && layout.enabled;
        }
    }

    /// <summary>In the Esc menu, between Settings and Exit.</summary>
    internal sealed class EscMenuButton : MenuButton
    {
        protected override UIPrefabScript? Find(UIManager ui) => ui.inGameMenu;

        protected override void Add(UIPrefabScript found)
        {
            var menu = (UIPrefab_InGameMenu_new)found;
            Button settings = menu.UE_UI_MenuTextButton_Settings, exit = menu.UE_UI_MenuTextButton_Exit;
            if (settings == null) { LibMain.Log.Warning("No Settings button in the Esc menu, so no Mods button either."); return; }

            Transform from = settings.transform, parent = from.parent, copy = Copy(from, "MODS");
            string how = "in the menu's own layout";
            if (!HasLayout(parent) && exit != null)
            {
                // Without a layout, take the place of Exit and move that one step further.
                Transform last = exit.transform;
                Vector3 step = last.position - from.position;
                copy.position = from.position + step;
                last.position += step;
                how = $"by hand, step {step.x:0.###},{step.y:0.###}";
            }
            LibMain.Log.Msg($"Mods button added to the Esc menu ({how}).");
        }
    }

    /// <summary>On the Settings screen of the main menu and the Esc menu, as a tab below Controls.</summary>
    internal sealed class SettingsButton : MenuButton
    {
        protected override UIPrefabScript? Find(UIManager ui) => ui.settingsUI;

        protected override void Add(UIPrefabScript found)
        {
            var menu = (UIPrefab_Setting)found;
            Button display = menu.UE_UI_MenuTextButtonDisplay, controls = menu.UE_UI_MenuTextButtonControl;
            if (display == null || controls == null) { LibMain.Log.Warning("No Display and Controls tabs on the Settings screen, so no Mods tab either."); return; }

            Canvas.ForceUpdateCanvases();
            Transform tab = Part(controls.transform, display.transform), above = Part(display.transform, controls.transform);
            Vector3 step = tab.position - above.position;
            // Reset Settings and Enter Creator Code sit right below the tabs and have to make room.
            Transform[] below = new[] { menu.UE_UI_Button_ResetSetting, menu.UE_UI_Button_CreatorCode }
                .Where(b => b != null).Select(b => Part(b.transform, tab)).Distinct().ToArray();
            Vector3[] places = below.Select(b => b.position).ToArray();

            Transform copy = Copy(tab, "Mods");
            // The mark of the tab that is open. Ours never is: it opens a window.
            foreach (Transform child in copy.GetComponentsInChildren<Transform>(true))
                if (child.name.Replace(' ', '_') == UIPrefab_Setting.UEID_Checkmark_Control) child.gameObject.SetActive(false);

            bool layout = HasLayout(tab.parent);
            if (layout) LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)menu.transform);
            else copy.position = tab.position + step;
            int moved = 0;
            for (int i = 0; i < below.Length; i++)
            {
                if (HasLayout(below[i].parent)) continue; // has made room by itself
                below[i].position = places[i] + step;
                moved++;
            }
            LibMain.Log.Msg($"Mods tab added to the Settings screen ({(layout ? "in its own layout" : "by hand")}, step {step.x:0.###},{step.y:0.###}, moved {moved} of {below.Length} below).");
        }

        /// <summary>The largest thing around <paramref name="item"/> that does not hold <paramref name="other"/> too.</summary>
        private static Transform Part(Transform item, Transform other)
        {
            while (item.parent != null && !other.IsChildOf(item.parent)) item = item.parent;
            return item;
        }
    }
}
