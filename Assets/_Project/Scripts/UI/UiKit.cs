using FfhfTelemetry;
using UnityEngine;
using UnityEngine.UI;

namespace FfhfGame.UI
{
    /// <summary>Pembangun UI runtime (tanpa aset adegan, supaya adegan mudah di-generate).</summary>
    public static class UiKit
    {
        static Font _font;

        public static Font BuiltinFont
        {
            get
            {
                if (_font == null)
                {
                    _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                }
                return _font;
            }
        }

        public static Canvas EnsureCanvas(string name = "Canvas", int sortingOrder = 0)
        {
            var existing = Object.FindObjectOfType<Canvas>();
            if (existing != null) return existing;

            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            EnsureEventSystem();
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            if (Object.FindObjectOfType<UnityEngine.EventSystems.EventSystem>() != null) return;
            var go = new GameObject("EventSystem",
                typeof(UnityEngine.EventSystems.EventSystem),
                typeof(UnityEngine.EventSystems.StandaloneInputModule));
            Object.DontDestroyOnLoad(go);
        }

        public static RectTransform Rect(Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image Panel(Transform parent, string name, Color color)
        {
            var rt = Rect(parent, name, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Text Label(Transform parent, string name, string content, int fontSize,
            TextAnchor anchor, Color color, Vector2 size, Vector2 anchoredPos,
            Vector2? anchorMin = null, Vector2? anchorMax = null)
        {
            var rt = Rect(parent, name,
                anchorMin ?? new Vector2(0.5f, 0.5f), anchorMax ?? new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), anchoredPos, size);
            var text = rt.gameObject.AddComponent<Text>();
            text.font = BuiltinFont;
            text.text = content;
            text.fontSize = fontSize;
            text.alignment = anchor;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        public static Button Button(Transform parent, string name, string label, Vector2 size, Vector2 anchoredPos,
            UnityEngine.Events.UnityAction onClick, int fontSize = 26)
        {
            var rt = Rect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), anchoredPos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = new Color(0.16f, 0.17f, 0.20f, 0.95f);

            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            if (onClick != null) button.onClick.AddListener(onClick);

            var textRt = Rect(rt, "Label", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var text = textRt.gameObject.AddComponent<Text>();
            text.font = BuiltinFont;
            text.text = label;
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(0.92f, 0.93f, 0.95f);
            text.raycastTarget = false;
            return button;
        }

        public static InputField Input(Transform parent, string name, string initial, Vector2 size, Vector2 anchoredPos)
        {
            var rt = Rect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), anchoredPos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = new Color(0.10f, 0.11f, 0.13f, 0.98f);

            var textRt = Rect(rt, "Text", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(0f, 0f), new Vector2(-24f, -8f));
            var text = textRt.gameObject.AddComponent<Text>();
            text.font = BuiltinFont;
            text.fontSize = 28;
            text.alignment = TextAnchor.MiddleLeft;
            text.color = Color.white;
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;

            var field = rt.gameObject.AddComponent<InputField>();
            field.textComponent = text;
            field.targetGraphic = img;
            field.characterLimit = 12;
            field.text = initial;
            return field;
        }

        public static Image Crosshair(Transform parent)
        {
            var rt = Rect(parent, "Crosshair", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f));
            var img = rt.gameObject.AddComponent<Image>();
            img.color = new Color(1f, 1f, 1f, 0.55f);
            img.raycastTarget = false;
            return img;
        }

        public static void SetActive(Transform root, bool active)
        {
            if (root != null) root.gameObject.SetActive(active);
        }
    }
}
