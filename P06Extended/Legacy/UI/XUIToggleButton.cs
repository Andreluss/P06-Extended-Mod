using TMPro;
using UnityEngine.UI;

namespace P06X
{
    public class XUIToggleButton : XUIItem
    {
        public bool State
        {
            get
            {
                return this.state;
            }
            set
            {
                this.state = value;
                this.text.text = value ? "ON" : "OFF";
                this.text.color = value ? XUIStyle.Text : XUIStyle.Dim;
                XUIStyle.Paint(this.button, value ? XUIStyle.On : XUIStyle.Off);
            }
        }

        public XUIToggleButton(string name, XValue<bool> BindTo) : base(name)
        {
            this.BindedXValue = BindTo;
            this.initial = BindTo.Value;
            this.BuildLabel();
            this.button = this.Right(XUIStyle.Button(this.gameObject.transform, "switch", XUIStyle.Off, delegate
            {
                BindTo.Value = !BindTo.Value;
            }));
            this.text = XUIStyle.Fill(XUIStyle.Label(this.button.transform, "", 14f, TextAlignmentOptions.Center, XUIStyle.Text), 0f, 0f, 1f, 1f, 4f, 2f);
            this.State = BindTo.Value;
            BindTo.OnChangeValue += delegate (bool to)
            {
                this.State = to;
            };
        }

        public override void ResetToDefault()
        {
            if (this.BindedXValue.Value != this.initial) this.BindedXValue.Value = this.initial;
        }

        private readonly bool initial;

        private readonly TextMeshProUGUI text;

        private bool state;

        public readonly Button button;

        public readonly XValue<bool> BindedXValue;
    }
}
