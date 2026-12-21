using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace P06X
{
    // A small sign of the mod: now and then, in the main menu, a Mephiles badge slides in at a corner of the screen and away again.
    public class XMephEgg : MonoBehaviour
    {
        static XMephEgg instance;
        RawImage image; RectTransform rect; float next;

        public static void Create()
        {
            if (instance) return;
            instance = new GameObject("P06X Mephiles").AddComponent<XMephEgg>();
            DontDestroyOnLoad(instance.gameObject);
        }

        void Awake()
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            using (var s = typeof(XMephEgg).Assembly.GetManifestResourceStream("P06X.meph_icon.png"))
            {
                if (s == null) { enabled = false; return; }
                var bytes = new byte[s.Length]; s.Read(bytes, 0, bytes.Length);
                tex.LoadImage(bytes);
            }
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30000;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1;
            var g = new GameObject("icon"); g.transform.SetParent(transform, false);
            image = g.AddComponent<RawImage>(); image.texture = tex; image.raycastTarget = false; image.color = new Color(1, 1, 1, 0);
            rect = image.rectTransform; rect.sizeDelta = new Vector2(128, 128);
            next = Time.unscaledTime + Random.Range(25f, 50f);
        }

        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + Random.Range(60f, 150f);
            if (!XDebug.Instance.Other_MephEgg.Value || SceneManager.GetActiveScene().name != "MainMenu") return;
            if (Random.value < .5f) StartCoroutine(Peek());
        }

        // corners where the main menu has nothing: top left above the header, top right, bottom left under the panel
        IEnumerator Peek()
        {
            int corner = Random.Range(0, 3);
            Vector2 anchor = corner == 0 ? new Vector2(0, 1) : corner == 1 ? new Vector2(1, 1) : new Vector2(0, 0);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            float side = anchor.x == 0 ? 1 : -1, up = anchor.y == 0 ? 1 : -1;
            var hidden = new Vector2(side * -150, up * 0); var shown = new Vector2(side * 22, up * 10);
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .45f) { float e = 1 - (1 - t) * (1 - t) * (1 - t); rect.anchoredPosition = Vector2.LerpUnclamped(hidden, shown, e); image.color = new Color(1, 1, 1, Mathf.Min(1, t * 3)); yield return null; }
            float stay = Time.unscaledTime + Random.Range(1.6f, 2.6f);
            rect.anchoredPosition = shown;
            while (Time.unscaledTime < stay) yield return null;
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime / .35f) { image.color = new Color(1, 1, 1, 1 - t * t); rect.anchoredPosition = Vector2.Lerp(shown, hidden, t * t); yield return null; }
            image.color = new Color(1, 1, 1, 0);
        }

        public static void PeekNow() { if (instance && instance.image) instance.StartCoroutine(instance.Peek()); }
    }
}
