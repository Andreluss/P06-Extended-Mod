using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace P06X
{
    public class XUIFloatAdjuster : XUIItem
    {
        public float Value
        {
            get
            {
                return this._value;
            }
            set
            {
                this.inputField.text = value.ToString(this.format, CultureInfo.InvariantCulture);
                this._value = value;
            }
        }

        public XUIFloatAdjuster(string name, XValue<float> BindTo, float stepL = -0.25f, float stepR = 0.5f, int precision = 3, float minValue = float.NegativeInfinity, float maxValue = float.PositiveInfinity) : base(name)
        {
            this.MinValue = minValue;
            this.MaxValue = maxValue;
            this.precision = precision;
            this.BindedXValue = BindTo;
            this.initial = BindTo.Value;
            this.format = precision > 0 ? "0." + new string('0', precision) : "0";

            this.BuildLabel();
            this.inputField = this.Right(XUIStyle.Input(this.gameObject.transform, TMP_InputField.CharacterValidation.Decimal));
            this.Step("-", 0f, 0.22f, stepL);
            this.Step("+", 0.78f, 1f, stepR);
            this.stepDown = stepL;
            this.stepUp = stepR;
            this.Value = BindTo.Value;

            this.inputField.onSubmit.AddListener(delegate (string s)
            {
                this.ApplyChanges = true;
                XSingleton<XDebug>.Instance.Invoke(delegate
                {
                    this.inputField.interactable = false;
                    this.inputField.interactable = true;
                }, 0f);
            });
            this.inputField.onEndEdit.AddListener(delegate (string s)
            {
                float typed;
                if (this.ApplyChanges && float.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out typed))
                {
                    BindTo.Value = this.Clamped(typed);
                }
                else
                {
                    this.Value = BindTo.Value;
                }
                this.ApplyChanges = false;
            });
            BindTo.OnChangeValue += delegate (float newValue)
            {
                this.Value = newValue;
            };
        }

        private void Step(string sign, float from, float to, float step)
        {
            Button button = XUIStyle.Fill(XUIStyle.Button(this.inputField.transform, sign, XUIStyle.Off, delegate
            {
                this.BindedXValue.Value = this.Clamped(this.BindedXValue.Value + step);
            }), from, 0f, to, 1f);
            XUIStyle.Fill(XUIStyle.Label(button.transform, sign, 17f, TextAlignmentOptions.Center, XUIStyle.Text), 0f, 0f, 1f, 1f);
        }

        /// <summary>One step down (-1) or up (+1), as the - and + buttons do.</summary>
        public void Nudge(int dir)
        {
            this.BindedXValue.Value = this.Clamped(this.BindedXValue.Value + (dir < 0 ? this.stepDown : this.stepUp));
        }

        private float stepDown, stepUp;

        private float Clamped(float value)
        {
            float digits = Mathf.Pow(10f, this.precision);
            return Mathf.Round(Mathf.Clamp(value, this.MinValue, this.MaxValue) * digits) / digits;
        }

        public override void ResetToDefault()
        {
            if (this.BindedXValue.Value != this.initial) this.BindedXValue.Value = this.initial;
        }

        private readonly string format;

        private readonly int precision;

        private readonly float initial;

        private bool ApplyChanges;

        private readonly TMP_InputField inputField;

        private float _value;

        public readonly XValue<float> BindedXValue;

        private readonly float MinValue;

        private readonly float MaxValue;
    }
}
