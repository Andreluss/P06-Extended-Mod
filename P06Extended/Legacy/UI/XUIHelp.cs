using System.Text;
using Rewired;
using TMPro;
using UnityEngine;

namespace P06X
{
    using Helpers;

    /// <summary>
    /// The panel beside the mod menu that tells how everything works. Without the mouse on an option it lists the controls
    /// of every move. All of it comes from the menu items, so the menu is the only place where the features are explained.
    /// </summary>
    public class XUIHelp
    {
        private const string Off = "<color=#E07070>OFF</color>";
        private const string On = "<color=#5FD98A>ON</color>";

        private static readonly string[,] Buttons =
        {
            { "{A}", "A", XInput.REWIRED_A }, { "{B}", "B", XInput.REWIRED_B }, { "{X}", "X", XInput.REWIRED_X }, { "{Y}", "Y", XInput.REWIRED_Y },
            { "{LB}", "LB", XInput.REWIRED_LEFT_BUMPER }, { "{RB}", "RB", XInput.REWIRED_RIGHT_BUMPER },
            { "{LT}", "LT", XInput.REWIRED_LEFT_TRIGGER }, { "{RT}", "RT", XInput.REWIRED_RIGHT_TRIGGER },
            { "{Back}", "View", XInput.REWIRED_BACK }
        };

        private readonly XUIMenu menu;
        private readonly TextMeshProUGUI title;
        private readonly TextMeshProUGUI body;

        public XUIHelp(XUIMenu menu)
        {
            this.menu = menu;
            RectTransform panel = XUIStyle.Box(menu.gameObject.transform, "help", XUIStyle.Panel);
            panel.anchorMin = panel.anchorMax = Vector2.right;
            panel.pivot = Vector2.zero;
            panel.anchoredPosition = new Vector2(8f, 0f);
            panel.sizeDelta = XUIConfig.help_size;

            RectTransform header = XUIStyle.Box(panel, "header", XUIStyle.Bar);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = Vector2.one;
            header.pivot = new Vector2(0.5f, 1f);
            header.anchoredPosition = Vector2.zero;
            header.sizeDelta = new Vector2(0f, XUIConfig.header_height);
            this.title = XUIStyle.Fill(XUIStyle.Label(header, "", 20f, TextAlignmentOptions.MidlineLeft, XUIStyle.Text), 0f, 0f, 1f, 1f, 14f, 6f);

            this.body = XUIStyle.Label(panel, "", 15f, TextAlignmentOptions.TopLeft, XUIStyle.Text);
            XUIStyle.Fill(this.body, 0f, 0f, 1f, 1f, 14f, 0f);
            this.body.rectTransform.offsetMin = new Vector2(14f, 10f);
            this.body.rectTransform.offsetMax = new Vector2(-14f, -XUIConfig.header_height - 10f);
            this.body.enableWordWrapping = true;
        }

        /// <summary>Shows one option, or the list of all controls for null.</summary>
        public void Show(XUIItem item)
        {
            this.title.text = item == null ? "How to play" : item.Title();
            this.body.text = item == null ? this.Overview() : Details(item);
        }

        private string Overview()
        {
            StringBuilder text = new StringBuilder();
            foreach (XUISection section in this.menu.Sections)
            {
                foreach (XUIItem item in section.Items)
                {
                    if (item.Controls == null) continue;
                    XUIToggleButton toggle = item as XUIToggleButton;
                    bool isOff = toggle != null && !toggle.State;
                    text.Append("<b><color=#FFC74D>").Append(item.Title()).Append("</color></b>");
                    if (isOff) text.Append("  ").Append(Off);
                    text.Append("  <color=#9FB2D9>").Append(item.Who).Append("</color>\n");
                    text.Append(WithButtons(item.Controls, false)).Append("\n<size=40%>\n</size>");
                }
            }
            text.Append("<color=#9FB2D9>Point at an option for more. Every option can be switched off.\nKeyboard: F12 or Backspace opens this menu. Controller: View opens it, the d-pad moves, A switches, left and right change values, LB and RB jump between sections, B closes.</color>");
            return text.ToString();
        }

        private static string Details(XUIItem item)
        {
            StringBuilder text = new StringBuilder();
            XUIToggleButton toggle = item as XUIToggleButton;
            if (toggle != null) text.Append("Now ").Append(toggle.State ? On : Off).Append("\n\n");
            XUIChoice choice = item as XUIChoice;
            if (choice != null) text.Append("Now <color=#FFC74D>").Append(choice.OptionName(choice.Value)).Append("</color>\n\n");
            if (item.Who != null) text.Append("<color=#FFC74D>Who</color>\n").Append(item.Who).Append("\n\n");
            if (item.Controls != null) text.Append("<color=#FFC74D>How</color>\n").Append(WithButtons(item.Controls, true)).Append("\n\n");
            if (item.Description != null) text.Append("<color=#FFC74D>What it does</color>\n").Append(WithButtons(item.Description, true));
            if (item.Tip != null) text.Append("\n\n<color=#FFC74D>Good to know</color>\n").Append(WithButtons(item.Tip, true));
            return text.ToString();
        }

        /// <summary>Puts in the names of the buttons, with the key that the game has for them now.</summary>
        public static string WithButtons(string text, bool showKeys)
        {
            for (int i = 0; i < Buttons.GetLength(0); i++)
            {
                if (!text.Contains(Buttons[i, 0])) continue;
                string key = showKeys ? KeyFor(Buttons[i, 2]) : null;
                text = text.Replace(Buttons[i, 0], "<b>" + Buttons[i, 1] + "</b>" + (key != null ? " <color=#9FB2D9>(" + key + ")</color>" : ""));
            }
            return text;
        }

        private static string KeyFor(string action)
        {
            if (!ReInput.isReady || XInput.Controls == null) return null;
            ActionElementMap map = XInput.Controls.controllers.maps.GetFirstElementMapWithAction(ControllerType.Keyboard, action, true);
            return map != null ? map.elementIdentifierName : null;
        }
    }
}
