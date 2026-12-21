using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using P06X.Helpers;

namespace P06X
{
    /// <summary>
    /// The mod menu with a controller: View (Back) opens and closes it, the d-pad or the left stick moves,
    /// A switches, left and right change values, LB and RB jump between sections, B closes.
    /// While the menu is open the game gets no controller input, so A doesn't make the character jump.
    /// </summary>
    public class XUIPad
    {
        private static bool open;
        private static float blockUntil;
        // the menu is open, or was just closed and the button that closed it is still down: the game reads no buttons
        public static bool Open
        {
            get => (open && Enabled) || Time.unscaledTime < blockUntil;
            set { open = value; if (!value) blockUntil = Time.unscaledTime + 0.3f; }
        }
        public static bool Reading;   // the menu itself is reading them

        public static bool Enabled
        {
            get { var x = XSingleton<XDebug>.Instance; return x == null || x.Other_PadMenu == null || x.Other_PadMenu.Value; }
        }

        private readonly XUIMenu menu;
        private int at;
        private float nextMove;
        private int heldDir;
        private Image lit;
        private Color litWas;
        private Button litButton;
        private ColorBlock litColors;

        public XUIPad(XUIMenu menu) { this.menu = menu; }

        private struct Entry { public XUISection Section; public XUIItem Item; }

        private List<Entry> Entries()
        {
            var list = new List<Entry>();
            foreach (XUISection s in this.menu.Sections)
            {
                list.Add(new Entry { Section = s });
                if (!s.IsCollapsed) foreach (XUIItem i in s.Items) list.Add(new Entry { Section = s, Item = i });
            }
            return list;
        }

        private static Rewired.Player P => XInput.Controls;

        private static T Read<T>(Func<Rewired.Player, T> f)
        {
            Reading = true;
            // Rewired also maps the keyboard (Backspace is View/Back) and can see it while another window has focus
            try { return P != null && Application.isFocused ? f(P) : default(T); }
            finally { Reading = false; }
        }

        public static bool Pressed(string button) => Read(p => p.GetButtonDown(button));

        private static float Axis(string axis) => Read(p => p.GetAxis(axis));

        public void OnOpen()
        {
            Open = true;
            this.at = 0;
            this.nextMove = Time.unscaledTime + 0.25f;
            this.Highlight();
        }

        public void OnClose()
        {
            Open = false;
            this.Unlight();
        }

        /// <summary>Called every frame while the menu is open. Returns false when B asks to close it.</summary>
        public bool Update()
        {
            List<Entry> list = this.Entries();
            if (list.Count == 0) return true;
            this.at = Mathf.Clamp(this.at, 0, list.Count - 1);

            float y = Axis(XInput.REWIRED_DPAD_Y) + Axis(XInput.REWIRED_LS_Y);
            float x = Axis(XInput.REWIRED_DPAD_X) + Axis(XInput.REWIRED_LS_X);
            int dir = y > 0.5f ? -1 : y < -0.5f ? 1 : 0;
            int side = x > 0.5f ? 1 : x < -0.5f ? -1 : 0;
            int held = dir != 0 ? dir * 2 : side;
            if (held == 0) { this.heldDir = 0; }
            else if (held != this.heldDir || Time.unscaledTime > this.nextMove)
            { // a first press, then repeats while held
                this.nextMove = Time.unscaledTime + (held != this.heldDir ? 0.4f : 0.09f);
                this.heldDir = held;
                if (dir != 0) this.Move(list, dir);
                else this.Side(list[this.at], side);
            }

            if (Pressed(XInput.REWIRED_LEFT_BUMPER)) this.Jump(list, -1);
            if (Pressed(XInput.REWIRED_RIGHT_BUMPER)) this.Jump(list, 1);
            if (Pressed(XInput.REWIRED_A)) this.Activate(list[this.at]);
            if (Pressed(XInput.REWIRED_B)) return false;
            return true;
        }

        private void Move(List<Entry> list, int dir)
        {
            this.at = (this.at + dir + list.Count) % list.Count;
            this.Highlight();
        }

        private void Jump(List<Entry> list, int dir)
        {
            for (int k = 1; k <= list.Count; k++)
            {
                int i = (this.at + dir * k + list.Count * 2) % list.Count;
                if (list[i].Item == null) { this.at = i; break; }
            }
            this.Highlight();
        }

        private void Activate(Entry e)
        {
            if (e.Item == null) { e.Section.Toggle(); this.Highlight(); return; }
            if (e.Item is XUIToggleButton t) t.BindedXValue.Value = !t.BindedXValue.Value;
            else if (e.Item is XUIFunctionButton f) f.Action();
            else if (e.Item is XUIFloatAdjuster a) a.Nudge(1);
            else if (e.Item is XUIChoice c) c.Cycle(1);
            this.menu.ShowHelp(e.Item);
        }

        private void Side(Entry e, int side)
        {
            if (e.Item == null) { e.Section.Toggle(side > 0); this.Highlight(); return; }
            if (e.Item is XUIToggleButton t) t.BindedXValue.Value = side > 0;
            else if (e.Item is XUIFloatAdjuster a) a.Nudge(side);
            else if (e.Item is XUIChoice c) c.Cycle(side);
            this.menu.ShowHelp(e.Item);
        }

        private void Unlight()
        {
            if (this.lit != null) this.lit.color = this.litWas;
            if (this.litButton != null) this.litButton.colors = this.litColors;
            this.lit = null;
            this.litButton = null;
        }

        private void Highlight()
        {
            this.Unlight();
            List<Entry> list = this.Entries();
            if (list.Count == 0) return;
            this.at = Mathf.Clamp(this.at, 0, list.Count - 1);
            Entry e = list[this.at];
            GameObject row = e.Item != null ? e.Item.gameObject : e.Section.gameObject.transform.GetChild(0).gameObject;
            this.litButton = e.Item == null ? row.GetComponent<Button>() : null;
            if (this.litButton != null)
            { // a section title: a button, so light it the way the mouse does
                this.litColors = this.litButton.colors;
                XUIStyle.Paint(this.litButton, Color.Lerp(this.litColors.normalColor, XUIStyle.Accent, 0.45f));
            }
            else this.lit = row.GetComponent<Image>();
            if (this.lit != null)
            {
                this.litWas = this.lit.color;
                this.lit.color = XUIStyle.RowHover + new Color(0f, 0f, 0f, 0.25f);
            }
            this.menu.ShowHelp(e.Item);
            this.ScrollTo((RectTransform)row.transform);
        }

        private void ScrollTo(RectTransform row)
        {
            ScrollRect scroll = row.GetComponentInParent<ScrollRect>();
            if (scroll == null) return;
            Canvas.ForceUpdateCanvases();
            RectTransform content = scroll.content, view = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
            float hidden = content.rect.height - view.rect.height;
            if (hidden <= 0f) return;
            float top = -content.InverseTransformPoint(row.TransformPoint(new Vector3(0f, row.rect.yMax, 0f))).y;
            float bottom = -content.InverseTransformPoint(row.TransformPoint(new Vector3(0f, row.rect.yMin, 0f))).y;
            float shown = (1f - scroll.verticalNormalizedPosition) * hidden; // distance of the view's top from the content's top
            if (top < shown) shown = top - 8f;
            else if (bottom > shown + view.rect.height) shown = bottom - view.rect.height + 8f;
            scroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(shown / hidden);
        }

        // While the menu is open, the game sees no controller buttons or sticks
        [HarmonyPatch]
        public class BlockGameInput
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (string name in new[] { "GetButton", "GetButtonDown", "GetButtonUp" })
                    yield return AccessTools.Method(typeof(Rewired.Player), name, new[] { typeof(string) });
            }

            public static void Postfix(ref bool __result)
            {
                if (Open && !Reading) __result = false;
            }
        }

        [HarmonyPatch(typeof(Rewired.Player), "GetAxis", new[] { typeof(string) })]
        public class BlockGameAxes
        {
            public static void Postfix(ref float __result)
            {
                if (Open && !Reading) __result = 0f;
            }
        }
    }
}
