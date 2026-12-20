using TMPro;

namespace P06X
{
    public class XUIStringInput : XUIItem
    {
        public string Value
        {
            get
            {
                return this._value;
            }
            set
            {
                this._value = value;
                this.inputField.text = value;
            }
        }

        public XUIStringInput(string name, XValue<string> BindTo, TMP_InputField.CharacterValidation validation = TMP_InputField.CharacterValidation.None) : base(name)
        {
            this.BindedXValue = BindTo;
            this.initial = BindTo.Value;
            this.BuildLabel();
            this.inputField = this.Right(XUIStyle.Input(this.gameObject.transform, validation));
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
                if (!this.ApplyChanges || string.IsNullOrEmpty(s))
                {
                    this.Value = BindTo.Value;
                }
                else
                {
                    BindTo.Value = s;
                }
                this.ApplyChanges = false;
            });
            BindTo.OnChangeValue += delegate (string newValue)
            {
                this.Value = newValue;
            };
        }

        public override void ResetToDefault()
        {
            if (this.BindedXValue.Value != this.initial) this.BindedXValue.Value = this.initial;
        }

        private readonly string initial;

        private bool ApplyChanges;

        private readonly TMP_InputField inputField;

        private string _value;

        public readonly XValue<string> BindedXValue;
    }
}
