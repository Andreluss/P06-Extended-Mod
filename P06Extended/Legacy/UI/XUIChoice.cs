using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace P06X
{
    /// <summary>One of a few named options. &lt; and &gt; (or left and right on the pad) go through them; the number is what is saved.</summary>
    public class XUIChoice : XUIItem
    {
        public XUIChoice(string name, XValue<int> BindTo, params string[] options) : base(name)
        {
            this.Options = options;
            this.BindedXValue = BindTo;
            this.initial = BindTo.Value;
            this.BuildLabel();
            this.box = this.Right(XUIStyle.Button(this.gameObject.transform, "choice", XUIStyle.Control, delegate
            {
                this.Cycle(1);
            }));
            this.Arrow("<", 0f, 0.14f, -1);
            this.Arrow(">", 0.86f, 1f, 1);
            this.text = XUIStyle.Fill(XUIStyle.Label(this.box.transform, "", 14f, TextAlignmentOptions.Center, XUIStyle.Number), 0.14f, 0f, 0.86f, 1f, 2f, 2f);
            this.text.enableWordWrapping = false;
            this.text.enableAutoSizing = true;
            this.text.fontSizeMin = 9f;
            this.text.fontSizeMax = 14f;
            this.Show(BindTo.Value);
            BindTo.OnChangeValue += this.Show;
        }

        private void Arrow(string sign, float from, float to, int dir)
        {
            Button button = XUIStyle.Fill(XUIStyle.Button(this.box.transform, sign, XUIStyle.Off, delegate
            {
                this.Cycle(dir);
            }), from, 0f, to, 1f);
            XUIStyle.Fill(XUIStyle.Label(button.transform, sign, 17f, TextAlignmentOptions.Center, XUIStyle.Text), 0f, 0f, 1f, 1f);
        }

        private void Show(int value)
        {
            this.text.text = this.OptionName(value);
        }

        /// <summary>The next option (+1) or the one before (-1), going round.</summary>
        public void Cycle(int dir)
        {
            int n = this.Options.Length;
            if (n == 0) return;
            int to = Clamp(this.BindedXValue.Value);
            for (int i = 0; i < n; i++)
            {
                to = ((to + dir) % n + n) % n;
                if (this.skip == null || !this.skip.Contains(to)) break;
            }
            this.BindedXValue.Value = to;
        }

        /// <summary>Options the arrows pass over; the row can still show them when the value is set elsewhere (Boost Style's Custom).</summary>
        public XUIChoice SkipWhenCycling(params int[] options)
        {
            this.skip = new System.Collections.Generic.HashSet<int>(options);
            return this;
        }

        private System.Collections.Generic.HashSet<int> skip;

        /// <summary>Takes a saved number, with ones out of range made the first option.</summary>
        public void Set(int value)
        {
            int to = value >= 0 && value < this.Options.Length ? value : 0;
            if (this.BindedXValue.Value != to) this.BindedXValue.Value = to;
        }

        private int Clamp(int value) => value >= 0 && value < this.Options.Length ? value : 0;

        public string OptionName(int value) => this.Options.Length == 0 ? "" : this.Options[this.Clamp(value)];

        public int Value => this.BindedXValue.Value;

        public override void ResetToDefault()
        {
            if (this.BindedXValue.Value != this.initial) this.BindedXValue.Value = this.initial;
        }

        public readonly string[] Options;

        private readonly int initial;

        private readonly Button box;

        private readonly TextMeshProUGUI text;

        public readonly XValue<int> BindedXValue;
    }
}
