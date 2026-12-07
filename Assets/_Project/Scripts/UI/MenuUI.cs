using FfhfGame.Core;
using FfhfTelemetry;
using UnityEngine;
using UnityEngine.UI;

namespace FfhfGame.UI
{
    /// <summary>
    /// Menu utama 01_Menu: mulai, sensitivitas mouse, kebalikan sumbu Y, keluar.
    /// Perubahan sensitivitas WAJIB sampai ke meta.json (§7.2 butir 5) — karena itu
    /// nilai disimpan lewat SessionFlow.SetSensitivity yang menulis ulang meta.
    /// </summary>
    public class MenuUI : MonoBehaviour
    {
        Text _sensitivityLabel;
        Text _invertLabel;

        void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            var canvas = UiKit.EnsureCanvas("Canvas_Menu");
            Build(canvas.transform);

            if (SessionConfig.AutopilotEnabled && SessionFlow.Instance != null)
            {
                // mode QA: langsung mulai
                Invoke(nameof(AutoStart), 0.2f);
            }
        }

        void AutoStart()
        {
            if (SessionFlow.Instance != null) SessionFlow.Instance.BeginTutorialOrLevel();
        }

        void Build(Transform root)
        {
            UiKit.Panel(root, "Background", new Color(0.03f, 0.035f, 0.045f, 1f));

            UiKit.Label(root, "Title", "FPRA", 64, TextAnchor.MiddleCenter,
                new Color(0.88f, 0.90f, 0.94f), new Vector2(800f, 80f), new Vector2(0f, 330f));
            UiKit.Label(root, "Subtitle", "Instrumen pemodelan respon ancaman", 24,
                TextAnchor.MiddleCenter, new Color(0.55f, 0.59f, 0.65f),
                new Vector2(900f, 40f), new Vector2(0f, 270f));

            UiKit.Button(root, "Start", "MULAI SESI", new Vector2(380f, 72f),
                new Vector2(0f, 140f), OnStart);
            UiKit.Button(root, "Quit", "KELUAR", new Vector2(380f, 60f),
                new Vector2(0f, -300f), OnQuit);

            _sensitivityLabel = UiKit.Label(root, "SensitivityLabel", "", 24,
                TextAnchor.MiddleCenter, Color.white, new Vector2(700f, 40f), new Vector2(0f, 30f));
            UiKit.Button(root, "SensDown", "−", new Vector2(64f, 56f), new Vector2(-150f, -20f),
                () => ChangeSensitivity(-0.1f));
            UiKit.Button(root, "SensUp", "+", new Vector2(64f, 56f), new Vector2(150f, -20f),
                () => ChangeSensitivity(0.1f));

            _invertLabel = UiKit.Label(root, "InvertLabel", "", 22, TextAnchor.MiddleCenter,
                new Color(0.80f, 0.82f, 0.86f), new Vector2(700f, 40f), new Vector2(0f, -110f));
            UiKit.Button(root, "Invert", "Ubah sumbu Y", new Vector2(220f, 52f),
                new Vector2(0f, -160f), ToggleInvert);

            UiKit.Label(root, "Hint",
                "Sesi memuat pembayangan 4 langkah tanpa ancaman, lalu enam encounter.\n" +
                "Jeda (Esc) tidak tersedia di dalam encounter agar data tidak berlubang.",
                17, TextAnchor.MiddleCenter, new Color(0.42f, 0.45f, 0.50f),
                new Vector2(1200f, 70f), new Vector2(0f, -440f));

            RefreshLabels();
        }

        void RefreshLabels()
        {
            if (_sensitivityLabel != null)
                _sensitivityLabel.text = "Sensitivitas mouse: " +
                    SessionConfig.MouseSensitivity.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
            if (_invertLabel != null)
                _invertLabel.text = "Sumbu Y terbalik: " + (SessionConfig.InvertY ? "ya" : "tidak");
        }

        void ChangeSensitivity(float delta)
        {
            float value = SessionConfig.MouseSensitivity + delta;
            if (SessionFlow.Instance != null) SessionFlow.Instance.SetSensitivity(value);
            else SessionConfig.PersistSensitivity(value);
            RefreshLabels();
        }

        void ToggleInvert()
        {
            SessionConfig.PersistInvertY(!SessionConfig.InvertY);
            RefreshLabels();
        }

        void OnStart()
        {
            if (SessionFlow.Instance == null) return;
            SessionFlow.Instance.BeginTutorialOrLevel();
        }

        void OnQuit()
        {
            if (SessionFlow.Instance != null)
            {
                SessionFlow.Instance.EndSession("quit");
                return;
            }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
