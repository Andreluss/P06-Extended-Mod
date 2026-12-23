using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace P06X
{
    public class XUIMenu
    {
        public List<XUISection> Sections => this.sections;

        public XUISection AddSection(XUISection section)
        {
            section.gameObject.transform.SetParent(this.container.transform, false);
            this.sections.Add(section);
            return section;
        }

        public XUIMenu(string title, KeyCode toggleKey)
        {
            if (UnityEngine.Object.FindObjectOfType<EventSystem>() == null)
            {
                UnityEngine.Object.DontDestroyOnLoad(new GameObject("EventSystem").AddComponent<EventSystem>().gameObject.AddComponent<StandaloneInputModule>());
            }

            RectTransform panel = XUIStyle.Box(XSingleton<XDebug>.Instance.XCanvas.transform, "P-06X menu", XUIStyle.Panel);
            panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.zero;
            panel.anchoredPosition = XUIConfig.menu_pos;
            panel.sizeDelta = XUIConfig.menu_size;
            this.gameObject = panel.gameObject;

            RectTransform header = this.Strip("header", 1f, XUIConfig.header_height);
            XUIStyle.Fill(XUIStyle.Label(header, title, 24f, TextAlignmentOptions.MidlineLeft, XUIStyle.Text), 0f, 0f, 0.65f, 1f, 14f, 6f);
            XUIStyle.Fill(XUIStyle.Label(header, toggleKey + ", Backspace or View to close", 13f, TextAlignmentOptions.MidlineRight, XUIStyle.Dim), 0.35f, 0f, 1f, 1f, 14f, 6f); // wider: the longer hint keeps its 13 pt (the title on the left is short)
            RectTransform line = XUIStyle.Box(header, "line", XUIStyle.Accent);
            line.anchorMin = Vector2.zero;
            line.anchorMax = new Vector2(1f, 0f);
            line.anchoredPosition = Vector2.zero;
            line.sizeDelta = new Vector2(0f, 2f);

            this.help = new XUIHelp(this);
            XUIHover.Show = this.ShowHelp;

            this.container = this.BuildScroll();
            XSingleton<XDebug>.Instance.XCanvas.gameObject.AddComponent<XMenuController>().Init(this, toggleKey);
        }

        /// <summary>Shows the help for one option, or for all the moves when there is none.</summary>
        public void ShowHelp(XUIItem item)
        {
            this.helpItem = item;
            this.help.Show(item);
        }

        // After a click, so the help shows the new state
        internal void RefreshHelp() => this.help.Show(this.helpItem);

        // A bar over the whole width, at the top (1) or the bottom (0) of the menu
        private RectTransform Strip(string name, float side, float height)
        {
            RectTransform strip = XUIStyle.Box(this.gameObject.transform, name, XUIStyle.Bar);
            strip.anchorMin = new Vector2(0f, side);
            strip.anchorMax = new Vector2(1f, side);
            strip.pivot = new Vector2(0.5f, side);
            strip.anchoredPosition = Vector2.zero;
            strip.sizeDelta = new Vector2(0f, height);
            return strip;
        }

        private GameObject BuildScroll()
        {
            GameObject view = DefaultControls.CreateScrollView(default(DefaultControls.Resources));
            view.transform.SetParent(this.gameObject.transform, false);
            RectTransform rect = view.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = new Vector2(0f, -XUIConfig.header_height);
            view.GetComponent<Image>().enabled = false;

            ScrollRect scroll = view.GetComponent<ScrollRect>();
            scroll.scrollSensitivity = 40f;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.horizontal = false;
            UnityEngine.Object.Destroy(scroll.horizontalScrollbar.gameObject);
            scroll.horizontalScrollbar = null;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            Scrollbar bar = scroll.verticalScrollbar;
            RectTransform barRect = bar.GetComponent<RectTransform>();
            barRect.anchorMin = new Vector2(1f, 0f);
            barRect.anchorMax = Vector2.one;
            barRect.sizeDelta = new Vector2(XUIConfig.scrollbar_width, 0f);
            barRect.anchoredPosition = new Vector2(-2f, 0f);
            bar.GetComponent<Image>().color = XUIStyle.Row;
            bar.handleRect.parent.GetComponent<RectTransform>().sizeDelta = Vector2.zero;
            bar.handleRect.sizeDelta = Vector2.zero;
            bar.navigation = new Navigation { mode = Navigation.Mode.None };
            XUIStyle.Paint(bar, XUIStyle.Accent);

            GameObject content = scroll.content.gameObject;
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            VerticalLayoutGroup layout = content.AddComponent<VerticalLayoutGroup>();
            layout.childForceExpandHeight = false;
            layout.padding = new RectOffset(XUIConfig.menu_padding, XUIConfig.menu_padding + (int)XUIConfig.scrollbar_width, XUIConfig.menu_padding, XUIConfig.menu_padding);
            layout.spacing = XUIConfig.menu_spacing;
            return content;
        }

        /// <summary>Puts every option back to the value it has in a fresh install.</summary>
        public void ResetToDefault()
        {
            foreach (XUISection section in this.sections)
            {
                foreach (XUIItem item in section.Items) item.ResetToDefault();
            }
        }

        public event Action OnClose;

        public event Action OnOpen;

        private readonly GameObject container;

        private readonly XUIHelp help;

        private XUIItem helpItem;

        private readonly List<XUISection> sections = new List<XUISection>();

        public readonly GameObject gameObject;

        public class XMenuController : MonoBehaviour
        {
            private void Update()
            {
                if (Input.GetKeyDown(this.KeyToggle) || (XUIPad.Enabled && XUIPad.Pressed(Helpers.XInput.REWIRED_BACK))) this.Toggle();
                else if (this.menu.gameObject.activeSelf && XUIPad.Enabled && !this.pad.Update()) this.Toggle();
                if (Input.GetMouseButtonUp(0) && this.menu.gameObject.activeSelf) this.refreshAt = Time.frameCount + 1;
                if (this.refreshAt == Time.frameCount) this.menu.RefreshHelp();
            }

            public void Toggle()
            {
                bool open = !this.menu.gameObject.activeSelf;
                if (open)
                {
                    this.lockBefore = Cursor.lockState;
                    Cursor.lockState = CursorLockMode.None;
                }
                else
                {
                    Cursor.lockState = this.lockBefore;
                    if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                }
                Cursor.visible = open;
                this.menu.gameObject.SetActive(open);
                if (open) this.menu.ShowHelp(null);
                if (open) this.pad.OnOpen(); else this.pad.OnClose();
                if (open && this.menu.OnOpen != null) this.menu.OnOpen();
                if (!open && this.menu.OnClose != null) this.menu.OnClose();
            }

            public void Init(XUIMenu menu, KeyCode KeyToggle)
            {
                this.menu = menu;
                this.KeyToggle = KeyToggle;
                this.pad = new XUIPad(menu);
                menu.gameObject.SetActive(false);
            }

            private int refreshAt;

            private XUIPad pad;

            private CursorLockMode lockBefore;

            public XUIMenu menu;

            public KeyCode KeyToggle;
        }
    }
}
