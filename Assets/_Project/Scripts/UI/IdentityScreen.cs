using FfhfGame.Core;
using UnityEngine;
using UnityEngine.UI;

namespace FfhfGame.UI
{
    /// <summary>
    /// Layar identitas di 00_Boot: kode partisipan P001–P099 dan kondisi urutan A/B.
    /// Tidak ada instrumen psikologis di dalam game (§2.3).
    /// </summary>
    public class IdentityScreen : MonoBehaviour
    {
        Canvas _canvas;
        InputField _pid;
        Text _orderLabel;
        Text _error;
        Button _orderA;
        Button _orderB;
        string _order = "A";

        void Start()
        {
            if (SessionConfig.AutopilotEnabled)
            {
                gameObject.SetActive(false);
                return;
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            _canvas = UiKit.EnsureCanvas("Canvas_Boot");
            Build();
        }

        void Build()
        {
            var root = _canvas.transform;

            var bg = UiKit.Panel(root, "Background", new Color(0.03f, 0.035f, 0.045f, 1f));
            bg.raycastTarget = false;

            UiKit.Label(root, "Title", "STUDI RESILIENSI — PROTOKOL SESI",
                44, TextAnchor.MiddleCenter, new Color(0.88f, 0.90f, 0.94f),
                new Vector2(1400f, 80f), new Vector2(0f, 330f));

            UiKit.Label(root, "Subtitle",
                "Game horor orang pertama untuk pemodelan respon fight–flight–freeze.\n" +
                "Anonim: gunakan kode partisipan, jangan nama atau NIM.",
                22, TextAnchor.MiddleCenter, new Color(0.62f, 0.66f, 0.72f),
                new Vector2(1200f, 90f), new Vector2(0f, 250f));

            UiKit.Label(root, "PidLabel", "Kode partisipan (P001–P099)",
                24, TextAnchor.MiddleCenter, Color.white,
                new Vector2(700f, 36f), new Vector2(0f, 130f));

            _pid = UiKit.Input(root, "PidField", PlayerPrefs.GetString("ffhf.pid", "P001"),
                new Vector2(320f, 64f), new Vector2(0f, 76f));
            _pid.characterLimit = 4;

            UiKit.Label(root, "OrderLabel", "Kondisi urutan encounter",
                24, TextAnchor.MiddleCenter, Color.white,
                new Vector2(700f, 36f), new Vector2(0f, 10f));

            _orderA = UiKit.Button(root, "OrderA", "A  (E1 → E6)", new Vector2(220f, 56f),
                new Vector2(-125f, -46f), () => SetOrder("A"));
            _orderB = UiKit.Button(root, "OrderB", "B  (E6 → E1)", new Vector2(220f, 56f),
                new Vector2(125f, -46f), () => SetOrder("B"));
            _orderLabel = UiKit.Label(root, "OrderValue", "", 18, TextAnchor.MiddleCenter,
                new Color(0.55f, 0.60f, 0.66f), new Vector2(600f, 28f), new Vector2(0f, -88f));

            UiKit.Button(root, "StartButton", "MULAI", new Vector2(320f, 72f),
                new Vector2(0f, -190f), StartSession);

            _error = UiKit.Label(root, "Error", "", 22, TextAnchor.MiddleCenter,
                new Color(0.95f, 0.45f, 0.40f), new Vector2(900f, 34f), new Vector2(0f, -250f));

            UiKit.Label(root, "Footer",
                "Operator wajib mengisi BFI-44/BSSS-8 SEBELUM bermain. " +
                "Data yang tidak valid lebih buruk daripada fitur game yang tidak jadi.",
                16, TextAnchor.MiddleCenter, new Color(0.42f, 0.45f, 0.50f),
                new Vector2(1400f, 60f), new Vector2(0f, -430f));

            SetOrder(PlayerPrefs.GetString("ffhf.order", "A") == "B" ? "B" : "A");
        }

        void SetOrder(string value)
        {
            _order = value == "B" ? "B" : "A";
            if (_orderLabel != null) _orderLabel.text = "Terpilih: " + _order;
            if (_orderA != null) _orderA.image.color = _order == "A"
                ? new Color(0.22f, 0.42f, 0.30f, 0.98f)
                : new Color(0.16f, 0.17f, 0.20f, 0.95f);
            if (_orderB != null) _orderB.image.color = _order == "B"
                ? new Color(0.22f, 0.42f, 0.30f, 0.98f)
                : new Color(0.16f, 0.17f, 0.20f, 0.95f);
        }

        void StartSession()
        {
            string raw = _pid != null ? _pid.text : "";
            string pid = SessionConfig.SanitizePid(raw);
            if (pid == SessionConfig.DefaultPid)
            {
                if (_error != null) _error.text = "Kode partisipan tidak valid. Gunakan format P001 sampai P099.";
                return;
            }
            if (_error != null) _error.text = "";

            if (SessionFlow.Instance == null)
            {
                if (_error != null) _error.text = "SessionFlow tidak ditemukan di adegan.";
                return;
            }
            SessionFlow.Instance.BeginFromIdentity(pid, _order);
        }
    }
}
