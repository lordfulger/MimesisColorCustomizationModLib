using System;
using System.Collections.Generic;

namespace MimesisUi
{
    internal record struct Box(float X, float Y, float W, float H)
    {
        public bool Contains(float x, float y) => x >= X && y >= Y && x < X + W && y < Y + H;
        public Box Inset(float by) => new Box(X + by, Y + by, W - 2 * by, H - 2 * by);
    }

    /// <summary>What the mouse and keyboard did since the last time the panel was drawn, in panel units with y down.</summary>
    internal struct PanelInput
    {
        public float X, Y, Scroll, ScreenWidth, ScreenHeight;
        public bool Pressed, Held, Backspace, Enter;
        public string? Typed;
    }

    internal interface ICanvas
    {
        void Fill(Box box, int rgb, float alpha = 1f);
        void Text(Box box, string text, int size, int rgb, bool center = false);
        void Picture(Box box, string sheet, int index, int count, int tint);
        void Preview(Box box, bool drawable);
        void BeginClip(Box box);
        void EndClip();
    }

    /// <summary>
    /// Buttons, sliders and so on. They read the mouse themselves instead of waiting for Unity's OnGUI mouse events,
    /// which a game built on the newer input system need not deliver. Free of Unity, so the tests can click through the panel.
    /// </summary>
    internal sealed class PanelUi
    {
        public const int Back = 0x211C22, Raised = 0x3A313A, Hover = 0x54464F, Accent = 0xE08A2E, Ink = 0xEDE3D0, Dim = 0xA2968C;

        private string? _hot, _focus; // the control being dragged, and the text field being typed in
        private Box? _clip;
        internal ICanvas Canvas = null!;
        internal PanelInput Input;
        internal bool Enabled = true;

        internal void Begin(ICanvas canvas, PanelInput input)
        {
            Canvas = canvas;
            Input = input;
            Enabled = true;
            _clip = null;
            if (!input.Held && !input.Pressed) _hot = null;
            if (input.Pressed) { _hot = null; _focus = null; }
        }

        internal bool Over(Box box) => Enabled && box.Contains(Input.X, Input.Y) && (_clip == null || _clip.Value.Contains(Input.X, Input.Y));

        internal bool Clicked(Box box) => Input.Pressed && _hot == null && Over(box);

        /// <summary>True from the press on the box until the button is let go, wherever the mouse goes meanwhile.</summary>
        internal bool Dragged(string id, Box box)
        {
            if (Clicked(box)) _hot = id;
            return _hot == id;
        }

        internal bool Button(Box box, string text, bool on = false, int size = 14)
        {
            bool over = Over(box) && _hot == null;
            Canvas.Fill(box, on ? Accent : over ? Hover : Raised);
            Canvas.Text(box, text, size, on ? Back : Enabled ? Ink : Dim, true);
            return Clicked(box);
        }

        internal void Unfocus() => _focus = null;

        /// <summary>A bare slider from 0 to 1. Returns the new place while it is dragged.</summary>
        internal float? Track(string id, Box track, float value)
        {
            const float knob = 12f;
            float? result = null;
            if (Dragged(id, track)) result = value = (Input.X - track.X - knob / 2) / (track.W - knob);
            value = Math.Max(0f, Math.Min(1f, value));
            Canvas.Fill(new Box(track.X, track.Y + track.H / 2 - 2, track.W, 4), Back);
            Canvas.Fill(new Box(track.X + (track.W - knob) * value, track.Y + 3, knob, track.H - 6), _hot == id ? Ink : Accent);
            return result.HasValue ? value : (float?)null;
        }

        internal int Slider(string id, Box row, int value, int min, int max)
        {
            var track = new Box(row.X + 64, row.Y, row.W - 64 - 40, row.H);
            const float knob = 12f;
            if (Dragged(id, track))
            {
                float at = (Input.X - track.X - knob / 2) / (track.W - knob);
                value = (int)Math.Round(min + (max - min) * Math.Max(0f, Math.Min(1f, at)));
            }
            Canvas.Text(new Box(row.X, row.Y, 64, row.H), id, 13, Enabled ? Ink : Dim);
            Canvas.Fill(new Box(track.X, track.Y + track.H / 2 - 2, track.W, 4), Raised);
            float x = track.X + (track.W - knob) * (value - min) / (max - min);
            Canvas.Fill(new Box(x, track.Y + 3, knob, track.H - 6), Enabled ? _hot == id ? Ink : Accent : Raised);
            Canvas.Text(new Box(track.X + track.W + 8, row.Y, 32, row.H), value.ToString(), 13, Enabled ? Ink : Dim);
            return value;
        }

        /// <summary>Returns true while it is being typed in.</summary>
        internal bool TextField(string id, Box box, ref string text, int maxLength)
        {
            if (Clicked(box)) _focus = id;
            bool focus = Enabled && _focus == id;
            if (focus)
            {
                if (Input.Backspace && text.Length > 0) text = text.Substring(0, text.Length - 1);
                foreach (char c in Input.Typed ?? "") if (!char.IsControl(c) && text.Length < maxLength) text += c;
            }
            Canvas.Fill(box, focus ? Accent : Raised);
            Canvas.Fill(box.Inset(2), 0x151217);
            Canvas.Text(new Box(box.X + 8, box.Y, box.W - 8, box.H), Tail(focus ? text + "|" : text, box.W), 14, Enabled ? Ink : Dim);
            return focus;
        }

        /// <summary>The end of a long text matters while typing.</summary>
        private static string Tail(string text, float width)
        {
            int fits = Math.Max(4, (int)((width - 16) / 8f));
            return text.Length > fits ? ".." + text.Substring(text.Length - fits + 2) : text;
        }

        /// <summary>A scrolling grid of cells. Calls <paramref name="cell"/> for each visible one.</summary>
        internal void Grid(string id, Box box, ref float scroll, int count, int columns, float cellHeight, Action<Box, int> cell)
        {
            float barWidth = 12f, cellWidth = (box.W - barWidth - 4) / columns;
            float limit = Math.Max(0f, (count + columns - 1) / columns * cellHeight - box.H);
            if (Over(box)) scroll -= Input.Scroll * cellHeight;

            var bar = new Box(box.X + box.W - barWidth, box.Y, barWidth, box.H);
            float knob = Math.Max(30f, box.H * box.H / (box.H + limit));
            if (limit > 0 && Dragged(id, bar)) scroll = (Input.Y - bar.Y - knob / 2) / (bar.H - knob) * limit;
            scroll = Math.Max(0f, Math.Min(limit, scroll));
            Canvas.Fill(bar, Raised);
            if (limit > 0) Canvas.Fill(new Box(bar.X, bar.Y + (bar.H - knob) * scroll / limit, bar.W, knob), Accent);

            var view = new Box(box.X, box.Y, box.W - barWidth, box.H);
            Canvas.BeginClip(view);
            _clip = view;
            for (int i = 0; i < count; i++)
            {
                float y = box.Y + i / columns * cellHeight - scroll;
                if (y + cellHeight > box.Y && y < box.Y + box.H) cell(new Box(box.X + i % columns * cellWidth, y, cellWidth - 4, cellHeight - 4), i);
            }
            _clip = null;
            Canvas.EndClip();
        }
    }
}
