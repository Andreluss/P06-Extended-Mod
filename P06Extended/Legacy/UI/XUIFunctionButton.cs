using System;
using TMPro;
using UnityEngine.UI;

namespace P06X
{
    public class XUIFunctionButton : XUIItem
    {
        public XUIFunctionButton(string name, Action action) : base(name)
        {
            this.Action = action;
            Button button = XUIStyle.Fill(XUIStyle.Button(this.gameObject.transform, "button", XUIStyle.Control, delegate
            {
                action();
            }), 0f, 0f, 1f, 1f, 3f, 3f);
            this.Label = XUIStyle.Fill(XUIStyle.Label(button.transform, name, 15f, TextAlignmentOptions.Center, XUIStyle.Accent), 0f, 0f, 1f, 1f, 6f, 2f);
        }

        public readonly Action Action;
    }
}
