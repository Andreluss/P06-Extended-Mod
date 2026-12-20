using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace P06X
{
    public class XUIItem
    {
        /// <param name="name">Also the name under which the value is saved, so changing it loses what people have set.</param>
        public XUIItem(string name)
        {
            this.Name = name;
            RectTransform row = XUIStyle.Box(null, "item: " + name, XUIStyle.Row);
            row.sizeDelta = new Vector2(XUIConfig.item_width, XUIConfig.item_height);
            this.gameObject = row.gameObject;
            this.hover = this.gameObject.AddComponent<XUIHover>();
            this.hover.Background = this.gameObject.GetComponent<Image>();
        }

        public string Name { get; private set; }

        public GameObject gameObject;

        private readonly XUIHover hover;

        protected TextMeshProUGUI Label;

        protected void BuildLabel()
        {
            this.Label = XUIStyle.Fill(
                XUIStyle.Label(this.gameObject.transform, this.Name, 15f, TextAlignmentOptions.MidlineLeft, XUIStyle.Text),
                0f, 0f, XUIConfig.label_share, 1f, 10f, 3f);
        }

        /// <summary>Puts a control on the right side of the row.</summary>
        protected T Right<T>(T control) where T : Component => XUIStyle.Fill(control, XUIConfig.label_share, 0f, 1f, 1f, 3f, 3f);

        /// <summary>One sentence that shows at the bottom of the menu while the mouse is here.</summary>
        public XUIItem Describe(string text)
        {
            this.hover.Description = text;
            return this;
        }

        /// <summary>Shows another name than the one the value is saved under.</summary>
        public XUIItem Title(string text)
        {
            this.Label.text = text;
            return this;
        }

        public virtual void ResetToDefault()
        {
        }
    }
}
