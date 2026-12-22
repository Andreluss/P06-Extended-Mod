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
            this.hover.Item = this;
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

        /// <summary>What the option does. Button names go in braces, as in {LT}. Shows in the help while the mouse is here.</summary>
        public XUIItem Describe(string text)
        {
            this.Description = text;
            return this;
        }

        /// <summary>Shows another name than the one the value is saved under.</summary>
        public XUIItem Title(string text)
        {
            this.Label.text = text;
            return this;
        }

        public string Title() => this.Label != null ? this.Label.text : this.Name;

        /// <summary>Who can do a move and with which buttons. Puts it in the list of controls.</summary>
        public XUIItem HowTo(string who, string controls)
        {
            this.Who = who;
            this.Controls = controls;
            return this;
        }

        /// <summary>Something more that is worth knowing about the option.</summary>
        public XUIItem Hint(string text)
        {
            this.Tip = text;
            return this;
        }

        public string Description { get; private set; }

        public string Who { get; private set; }

        public string Controls { get; private set; }

        public string Tip { get; private set; }

        /// <summary>Makes this row depend on another setting: it is dimmed while on(master) is false. Several calls combine (all
        /// must hold). With indent, the row is also moved in a little under its master. The row stays clickable.</summary>
        public XUIItem Under<T>(XValue<T> master, System.Func<T, bool> on, bool indent = true)
        {
            if (this.group == null)
            {
                this.group = this.gameObject.AddComponent<CanvasGroup>();
            }
            if (indent && this.Label != null && this.Label.margin.x < 1f)
            {
                this.Label.margin = new Vector4(18f, 0f, 0f, 0f);
            }
            this.conditions.Add(() => on(master.Value));
            master.OnChangeValue += _ => this.Dim();
            this.Dim();
            return this;
        }

        private void Dim()
        {
            bool all = true;
            foreach (System.Func<bool> c in this.conditions) if (!c()) { all = false; break; }
            this.group.alpha = all ? 1f : 0.4f;
        }

        private CanvasGroup group;

        private readonly System.Collections.Generic.List<System.Func<bool>> conditions = new System.Collections.Generic.List<System.Func<bool>>();

        public virtual void ResetToDefault()
        {
        }
    }
}
