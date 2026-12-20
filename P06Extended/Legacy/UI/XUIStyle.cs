using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace P06X
{
    /// <summary>
    /// The colours and the basic pieces that every part of the mod menu is made of.
    /// </summary>
    public static class XUIStyle
    {
        public static readonly Color Panel = new Color(0.03f, 0.05f, 0.11f, 0.94f);
        public static readonly Color Bar = new Color(0.07f, 0.13f, 0.28f, 1f);
        public static readonly Color Title = new Color(0.10f, 0.19f, 0.40f, 1f);
        public static readonly Color Row = new Color(0.45f, 0.60f, 1f, 0.07f);
        public static readonly Color RowHover = new Color(0.45f, 0.65f, 1f, 0.20f);
        public static readonly Color Control = new Color(0.10f, 0.14f, 0.26f, 1f);
        public static readonly Color Accent = new Color(0.30f, 0.66f, 1f, 1f);
        public static readonly Color On = new Color(0.10f, 0.50f, 0.28f, 1f);
        public static readonly Color Off = new Color(0.20f, 0.22f, 0.30f, 1f);
        public static readonly Color Text = new Color(0.93f, 0.96f, 1f, 1f);
        public static readonly Color Dim = new Color(0.62f, 0.70f, 0.85f, 1f);
        public static readonly Color Number = new Color(1f, 0.78f, 0.30f, 1f);

        private static TMP_FontAsset _font;

        /// <summary>The font of the game's own message box.</summary>
        public static TMP_FontAsset Font
        {
            get
            {
                if (_font != null) return _font;
                GameObject box = Resources.Load("Defaultprefabs/UI/MessageBox_E3") as GameObject;
                TextMeshProUGUI text = box != null ? box.GetComponentInChildren<TextMeshProUGUI>(true) : null;
                return _font = text != null ? text.font : TMP_Settings.defaultFontAsset;
            }
        }

        public static RectTransform Box(Transform parent, string name, Color color)
        {
            GameObject box = new GameObject(name, typeof(RectTransform), typeof(Image));
            box.transform.SetParent(parent, false);
            box.GetComponent<Image>().color = color;
            return (RectTransform)box.transform;
        }

        /// <summary>Fills the part of the parent between two corners (0 to 1), with a margin in units.</summary>
        public static T Fill<T>(T part, float left, float bottom, float right, float top, float marginX = 0f, float marginY = 0f) where T : Component
        {
            RectTransform rect = (RectTransform)part.transform;
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = new Vector2(marginX, marginY);
            rect.offsetMax = new Vector2(-marginX, -marginY);
            return part;
        }

        public static TextMeshProUGUI Label(Transform parent, string text, float size, TextAlignmentOptions alignment, Color color)
        {
            GameObject label = new GameObject("text", typeof(RectTransform));
            label.transform.SetParent(parent, false);
            TextMeshProUGUI mesh = label.AddComponent<TextMeshProUGUI>();
            mesh.font = Font;
            mesh.text = text;
            mesh.color = color;
            mesh.alignment = alignment;
            mesh.enableWordWrapping = false;
            mesh.raycastTarget = false;
            mesh.enableAutoSizing = true; // a long name gets smaller instead of running out of its row
            mesh.fontSizeMin = 8f;
            mesh.fontSizeMax = size;
            return mesh;
        }

        public static Button Button(Transform parent, string name, Color color, UnityAction onClick)
        {
            RectTransform box = Box(parent, name, Color.white);
            Button button = box.gameObject.AddComponent<Button>();
            button.targetGraphic = box.GetComponent<Image>();
            Paint(button, color);
            // A button that stays selected would be pressed again by the jump button while playing
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(delegate
            {
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                onClick();
            });
            return button;
        }

        public static void Paint(Selectable control, Color color)
        {
            control.colors = new ColorBlock
            {
                normalColor = color,
                selectedColor = color,
                highlightedColor = Color.Lerp(color, Accent, 0.35f),
                pressedColor = Color.Lerp(color, Accent, 0.6f),
                disabledColor = color,
                colorMultiplier = 1f,
                fadeDuration = 0.06f
            };
        }

        public static TMP_InputField Input(Transform parent, TMP_InputField.CharacterValidation validation)
        {
            GameObject field = TMP_DefaultControls.CreateInputField(default(TMP_DefaultControls.Resources));
            field.transform.SetParent(parent, false);
            TMP_InputField input = field.GetComponent<TMP_InputField>();
            input.fontAsset = Font;
            input.pointSize = 14f;
            input.textComponent.alignment = TextAlignmentOptions.Center;
            input.textComponent.color = Number;
            input.selectionColor = new Color(Accent.r, Accent.g, Accent.b, 0.5f);
            input.customCaretColor = true;
            input.caretColor = Text;
            input.characterValidation = validation;
            input.navigation = new Navigation { mode = Navigation.Mode.None };
            if (input.placeholder != null) input.placeholder.gameObject.SetActive(false);
            Paint(input, Control);
            return input;
        }
    }

    /// <summary>
    /// Lights up the row under the mouse and shows its description at the bottom of the menu.
    /// </summary>
    public class XUIHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public static System.Action<string> Show;

        public Image Background;
        public string Description;

        public void OnPointerEnter(PointerEventData e)
        {
            Background.color = XUIStyle.RowHover;
            if (Show != null) Show(Description);
        }

        public void OnPointerExit(PointerEventData e) => Leave();

        private void OnDisable() => Leave();

        private void Leave()
        {
            if (Background == null) return;
            Background.color = XUIStyle.Row;
            if (Show != null) Show(null);
        }
    }
}
