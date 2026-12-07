using FfhfGame.Core;
using FfhfTelemetry;
using UnityEngine;
using UnityEngine.UI;

namespace FfhfGame.UI
{
    /// <summary>
    /// Layar debrief di akhir level: ringkasan sesi lalu "Akhiri sesi".
    /// Sesi hanya ditutup normal (status closed + SESSION_END complete) dari sini
    /// atau dari tombol operator di menu jeda.
    /// </summary>
    public class DebriefUI : MonoBehaviour
    {
        Canvas _canvas;
        GameObject _root;
        Text _summary;
        bool _shown;
        float _shownAt;
        bool _ending;

        void Start()
        {
            if (!SessionConfig.AutopilotEnabled) return;
            var flow = SessionFlow.Instance;
            if (flow != null && flow.LevelFinished && !_shown) Show();
        }

        void Update()
        {
            var flow = SessionFlow.Instance;
            if (flow == null) return;
            if (!_shown && flow.LevelFinished) Show();
            // Jangan memakai Invoke: Time.timeScale = 0 membuat Invoke tidak pernah
            // berjalan, sehingga sesi QA tidak pernah menutup debrief.
            if (_shown && !_ending && SessionConfig.AutopilotEnabled &&
                Time.unscaledTime - _shownAt > 1f)
                EndSession();
        }

        void Show()
        {
            _shown = true;
            _shownAt = Time.unscaledTime;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 0f;

            _canvas = UiKit.EnsureCanvas("Canvas_Debrief", 50);
            var root = _canvas.transform;

            _root = UiKit.Panel(root, "DebriefPanel", new Color(0.02f, 0.025f, 0.03f, 0.97f)).gameObject;

            UiKit.Label(_root.transform, "Title", "SESI SELESAI", 52, TextAnchor.MiddleCenter,
                new Color(0.90f, 0.92f, 0.95f), new Vector2(1000f, 80f), new Vector2(0f, 300f));

            var flow = SessionFlow.Instance;
            string body =
                "Terima kasih. Enam encounter telah selesai.\n\n" +
                "Kode partisipan : " + SessionConfig.ParticipantId + "\n" +
                "Kondisi urutan  : " + SessionConfig.OrderCondition + "\n" +
                "Encounter selesai: " + string.Join(", ", TelemetryState.CompletedEncounters) + "\n\n" +
                "Operator sekarang mengisi kuesioner rasa takut per encounter (di luar game).\n" +
                "Tekan tombol di bawah setelah kuesioner selesai.";

            _summary = UiKit.Label(_root.transform, "Summary", body, 24, TextAnchor.UpperLeft,
                new Color(0.82f, 0.85f, 0.89f), new Vector2(1000f, 300f), new Vector2(0f, 60f));

            UiKit.Button(_root.transform, "EndButton", "AKHIRI SESI", new Vector2(360f, 70f),
                new Vector2(0f, -300f), EndSession);
        }

        void EndSession()
        {
            if (_ending) return;
            _ending = true;
            CancelInvoke();
            Time.timeScale = 1f;
            if (SessionFlow.Instance != null)
                SessionFlow.Instance.EndSession("complete");
        }
    }
}
