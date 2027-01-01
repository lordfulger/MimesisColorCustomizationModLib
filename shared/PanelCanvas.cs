using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MimesisUi
{
    /// <summary>Connects a panel to the game: mouse, keyboard, cursor and drawing. Both mods compile this file in.</summary>
    internal class PanelCanvas : ICanvas
    {
        private PanelInput _input;
        private Keyboard? _keyboard;
        private GUIStyle? _text;
        private Vector2 _clipOffset;

        internal static float Scale => Mathf.Max(0.5f, Screen.height / 1080f);

        /// <summary>To be called when a panel opens or closes: typed text goes to it, clicks no longer reach the game.</summary>
        internal void Listen(bool on)
        {
            _input = default;
            GameMenus.Shield(on);
            if (_keyboard != null) _keyboard.onTextInput -= OnText;
            _keyboard = on ? Keyboard.current : null;
            if (_keyboard != null) _keyboard.onTextInput += OnText;
        }

        private void OnText(char c) => _input.Typed += c;

        /// <summary>Collects input every frame; the next drawing uses it up.</summary>
        internal void ReadInput()
        {
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 at = mouse.position.ReadValue();
                _input.X = at.x / Scale;
                _input.Y = (Screen.height - at.y) / Scale;
                _input.Pressed |= mouse.leftButton.wasPressedThisFrame;
                _input.Held = mouse.leftButton.isPressed;
                float wheel = mouse.scroll.ReadValue().y; // one notch is 1 or 120, depending on the version
                if (wheel != 0f) _input.Scroll += Mathf.Sign(wheel);
            }
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                _input.Enter |= keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame;
                _input.Backspace |= keyboard.backspaceKey.wasPressedThisFrame;
                if (keyboard.ctrlKey.isPressed && keyboard.vKey.wasPressedThisFrame) _input.Typed += GUIUtility.systemCopyBuffer?.Trim();
            }
        }

        internal static void KeepCursorFree()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        /// <summary>To be called from OnGUI. Reading input ourselves means that one pass per frame is enough.</summary>
        internal void Draw(Action<PanelInput> panel)
        {
            if (Event.current.type != EventType.Repaint) return;
            Matrix4x4 oldMatrix = GUI.matrix;
            int oldDepth = GUI.depth;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1f));
            GUI.depth = -1000;
            PanelInput input = _input;
            input.ScreenWidth = Screen.width / Scale;
            input.ScreenHeight = Screen.height / Scale;
            _input = new PanelInput { X = input.X, Y = input.Y, Held = input.Held };
            try { panel(input); }
            finally
            {
                GUI.color = GUI.contentColor = Color.white;
                GUI.matrix = oldMatrix;
                GUI.depth = oldDepth;
            }
        }

        protected Rect ToRect(Box b) => new Rect(b.X - _clipOffset.x, b.Y - _clipOffset.y, b.W, b.H);

        private static Color Rgb(int rgb, float alpha = 1f) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, alpha);

        public void Fill(Box box, int rgb, float alpha)
        {
            GUI.color = Rgb(rgb, alpha);
            GUI.DrawTexture(ToRect(box), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        public void Text(Box box, string text, int size, int rgb, bool center)
        {
            if (_text == null)
            {
                _text = new GUIStyle(GUI.skin.label) { padding = new RectOffset(), margin = new RectOffset(), clipping = TextClipping.Clip };
                _text.normal.textColor = Color.white;
            }
            _text.fontSize = size;
            _text.wordWrap = size < 12;
            _text.richText = false; // names and descriptions come from other mods
            _text.alignment = center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            GUI.contentColor = Rgb(rgb);
            _text.Draw(ToRect(box), text, false, false, false, false);
            GUI.contentColor = Color.white;
        }

        public virtual void Picture(Box box, string sheet, int index, int count, int tint) { }
        public virtual void Preview(Box box, bool drawable) { }

        public void BeginClip(Box box)
        {
            GUI.BeginClip(ToRect(box));
            _clipOffset = new Vector2(box.X, box.Y);
        }

        public void EndClip()
        {
            GUI.EndClip();
            _clipOffset = Vector2.zero;
        }
    }
}
