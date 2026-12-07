using System.Collections;
using FfhfGame.Core;
using FfhfGame.Player;
using UnityEngine;
using UnityEngine.UI;

namespace FfhfGame.UI
{
    /// <summary>HUD minimal (§7.2 butir 6): crosshair, prompt interaksi, indikator item. Tanpa minimap.</summary>
    public class HudUI : MonoBehaviour
    {
        public static HudUI Instance { get; private set; }

        Text _prompt;
        Text _item;
        Text _hint;
        Text _toast;
        Image _fade;
        Interaction _interaction;
        CarryingItem _carrying;
        Coroutine _toastRoutine;

        /// <summary>Pesan singkat di tengah layar (mis. isi catatan).</summary>
        public static void ShowToast(string message, float seconds = 5f)
        {
            if (Instance != null) Instance.Toast(message, seconds);
        }

        void Toast(string message, float seconds)
        {
            if (_toast == null) return;
            _toast.text = message;
            if (_toastRoutine != null) StopCoroutine(_toastRoutine);
            _toastRoutine = StartCoroutine(ToastRoutine(seconds));
        }

        IEnumerator ToastRoutine(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            if (_toast != null) _toast.text = "";
            _toastRoutine = null;
        }

        void Awake()
        {
            Instance = this;
        }

        void Start()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            var canvas = UiKit.EnsureCanvas("Canvas_HUD", 10);
            var root = canvas.transform;

            UiKit.Crosshair(root);

            _prompt = UiKit.Label(root, "Prompt", "", 22, TextAnchor.MiddleCenter,
                new Color(0.92f, 0.92f, 0.88f), new Vector2(900f, 40f), new Vector2(0f, -60f));

            _item = UiKit.Label(root, "ItemStatus", "", 20, TextAnchor.LowerLeft,
                new Color(0.85f, 0.87f, 0.90f), new Vector2(460f, 34f), Vector2.zero,
                new Vector2(0f, 0f), new Vector2(0f, 0f));
            // anchor kiri-bawah
            var itemRt = _item.rectTransform;
            itemRt.anchorMin = new Vector2(0f, 0f);
            itemRt.anchorMax = new Vector2(0f, 0f);
            itemRt.pivot = new Vector2(0f, 0f);
            itemRt.anchoredPosition = new Vector2(32f, 28f);

            _hint = UiKit.Label(root, "Hint", "Esc: jeda (di luar encounter)   E: interaksi   F: pakai item   Klik kiri: serang",
                16, TextAnchor.LowerRight, new Color(0.55f, 0.58f, 0.62f),
                new Vector2(900f, 28f), Vector2.zero);
            var hintRt = _hint.rectTransform;
            hintRt.anchorMin = new Vector2(1f, 0f);
            hintRt.anchorMax = new Vector2(1f, 0f);
            hintRt.pivot = new Vector2(1f, 0f);
            hintRt.anchoredPosition = new Vector2(-32f, 28f);

            _toast = UiKit.Label(root, "Toast", "", 26, TextAnchor.MiddleCenter,
                new Color(0.95f, 0.92f, 0.80f), new Vector2(1100f, 220f), new Vector2(0f, 190f));

            _fade = UiKit.Panel(root, "Fade", new Color(0f, 0f, 0f, 0f));
            _fade.raycastTarget = false;

            _interaction = FindObjectOfType<Interaction>();
            _carrying = FindObjectOfType<CarryingItem>();
        }

        void Update()
        {
            if (_interaction == null) _interaction = FindObjectOfType<Interaction>();
            if (_carrying == null) _carrying = FindObjectOfType<CarryingItem>();

            if (_prompt != null)
                _prompt.text = _interaction != null ? _interaction.CurrentPrompt : "";

            if (_item != null && _carrying != null)
                _item.text = "Item pertahanan: " + _carrying.Charges + " muatan";
        }

        /// <summary>Fade gelap singkat (dipakai CatchResolver / ScareTrigger).</summary>
        public void FlashBlack(float seconds)
        {
            if (_fade == null) return;
            StopAllCoroutines();
            StartCoroutine(FadeRoutine(seconds));
        }

        IEnumerator FadeRoutine(float seconds)
        {
            float half = Mathf.Max(0.05f, seconds * 0.5f);
            yield return FadeTo(0.95f, half);
            yield return new WaitForSecondsRealtime(half * 0.2f);
            yield return FadeTo(0f, half);
        }

        IEnumerator FadeTo(float target, float duration)
        {
            if (_fade == null) yield break;
            Color c = _fade.color;
            float start = c.a;
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                c.a = Mathf.Lerp(start, target, Mathf.Clamp01(t / duration));
                _fade.color = c;
                yield return null;
            }
            c.a = target;
            _fade.color = c;
        }
    }
}
