using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace P06X
{
    public class XUISection
    {
        public XUISection(string name = "New P06X Section", bool open = false)
        {
            this.gameObject = new GameObject("section: " + name, typeof(RectTransform));
            VerticalLayoutGroup layout = this.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = XUIConfig.section_spacing;
            layout.childControlHeight = false;
            layout.childForceExpandHeight = false;

            Button title = XUIStyle.Button(this.gameObject.transform, "title", XUIStyle.Title, this.Toggle);
            ((RectTransform)title.transform).sizeDelta = new Vector2(XUIConfig.item_width, XUIConfig.title_item_height);
            RectTransform mark = XUIStyle.Box(title.transform, "mark", XUIStyle.Accent);
            mark.GetComponent<Image>().raycastTarget = false;
            mark.anchorMin = Vector2.zero;
            mark.anchorMax = new Vector2(0f, 1f);
            mark.pivot = new Vector2(0f, 0.5f);
            mark.anchoredPosition = Vector2.zero;
            mark.sizeDelta = new Vector2(4f, 0f);
            XUIStyle.Fill(XUIStyle.Label(title.transform, name, 18f, TextAlignmentOptions.MidlineLeft, XUIStyle.Text), 0f, 0f, 0.85f, 1f, 14f, 4f);
            this.sign = XUIStyle.Fill(XUIStyle.Label(title.transform, "", 20f, TextAlignmentOptions.Center, XUIStyle.Accent), 0.88f, 0f, 1f, 1f);

            this.IsCollapsed = !open;
        }

        public XUISection AddItem(XUIItem item)
        {
            item.gameObject.transform.SetParent(this.gameObject.transform, false);
            item.gameObject.SetActive(!this._isCollapsed);
            this.items.Add(item);
            return this;
        }

        public List<XUIItem> Items => this.items;

        public void Toggle() => this.Toggle(this.IsCollapsed);

        public void Toggle(bool Expand) => this.IsCollapsed = !Expand;

        public bool IsCollapsed
        {
            get
            {
                return this._isCollapsed;
            }
            set
            {
                this._isCollapsed = value;
                this.sign.text = value ? "+" : "-";
                foreach (XUIItem item in this.items)
                {
                    item.gameObject.SetActive(!value);
                }
            }
        }

        public GameObject gameObject;

        private readonly List<XUIItem> items = new List<XUIItem>();

        private readonly TextMeshProUGUI sign;

        private bool _isCollapsed;
    }
}
