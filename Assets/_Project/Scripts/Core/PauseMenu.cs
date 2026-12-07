using System.Collections.Generic;
using FfhfGame.UI;
using FfhfTelemetry;
using UnityEngine;
using UnityEngine.UI;

namespace FfhfGame.Core
{
    /// <summary>
    /// Menu jeda. Aturan yang dijaga:
    ///  - Time.timeScale = 0 dan PAUSE/RESUME dicatat;
    ///  - pemain tidak bisa kembali tanpa menutup menu;
    ///  - JEDA TIDAK TERSEDIA selama encounter aktif. Alasannya teknis dan
    ///    ilmiah: sampler berhenti menulis saat jeda, sehingga jeda di tengah
    ///    encounter pasti meninggalkan celah &gt; 2 s pada log — dan parameter
    ///    pipeline max_gap_s = 2 s akan menandai sesi itu tidak valid.
    ///    Di luar encounter (tidak ada sampling) jeda aman dan tidak berlubang.
    /// </summary>
    public class PauseMenu : MonoBehaviour
    {
        static PauseMenu _instance;

        GameObject _panel;
        bool _paused;
        Text _sensitivityLabel;
        Text _invertLabel;

        void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(this);
                return;
            }
            _instance = this;
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        void Update()
        {
            if (SessionFlow.Instance == null || SessionFlow.Instance.SessionEnded) return;

            bool toggle = false;
#if ENABLE_LEGACY_INPUT_MANAGER
            toggle = Input.GetKeyDown(KeyCode.Escape);
#endif
            if (!toggle) return;

            if (_paused) Resume();
            else TryPause();
        }

        void TryPause()
        {
            if (TelemetryState.CurrentEncounter != null)
            {
                HudUI.ShowToast("Jeda tidak tersedia selama encounter.\n" +
                                "Data perilaku harus utuh dari awal sampai akhir encounter.", 3f);
                return;
            }
            Pause();
        }

        public void Pause()
        {
            if (_paused) return;
            _paused = true;
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Telemetry.Event("PAUSE");
            BuildPanel();
        }

        public void Resume()
        {
            if (!_paused) return;
            _paused = false;
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            Telemetry.Event("RESUME");
            if (_panel != null) _panel.SetActive(false);
        }

        void BuildPanel()
        {
            var canvas = UiKit.EnsureCanvas("Canvas_Pause", 40);
            if (_panel != null)
            {
                _panel.SetActive(true);
                Refresh();
                return;
            }

            _panel = UiKit.Panel(canvas.transform, "PausePanel",
                new Color(0.02f, 0.025f, 0.035f, 0.96f)).gameObject;

            UiKit.Label(_panel.transform, "Title", "JEDA", 46, TextAnchor.MiddleCenter,
                new Color(0.90f, 0.92f, 0.95f), new Vector2(600f, 70f), new Vector2(0f, 250f));

            _sensitivityLabel = UiKit.Label(_panel.transform, "Sens", "", 24,
                TextAnchor.MiddleCenter, Color.white, new Vector2(800f, 40f), new Vector2(0f, 120f));
            UiKit.Button(_panel.transform, "SensDown", "−", new Vector2(64f, 52f),
                new Vector2(-160f, 70f), () => ChangeSensitivity(-0.1f));
            UiKit.Button(_panel.transform, "SensUp", "+", new Vector2(64f, 52f),
                new Vector2(160f, 70f), () => ChangeSensitivity(0.1f));

            _invertLabel = UiKit.Label(_panel.transform, "Invert", "", 22,
                TextAnchor.MiddleCenter, new Color(0.82f, 0.84f, 0.88f),
                new Vector2(800f, 40f), new Vector2(0f, 10f));
            UiKit.Button(_panel.transform, "InvertToggle", "Ubah sumbu Y", new Vector2(220f, 52f),
                new Vector2(0f, -40f), ToggleInvert);

            UiKit.Button(_panel.transform, "Resume", "LANJUT", new Vector2(320f, 64f),
                new Vector2(0f, -160f), Resume);
            UiKit.Button(_panel.transform, "EndSession", "AKHIRI SESI", new Vector2(320f, 56f),
                new Vector2(0f, -240f), EndSession);

            Refresh();
        }

        void Refresh()
        {
            if (_sensitivityLabel != null)
                _sensitivityLabel.text = "Sensitivitas mouse: " +
                    SessionConfig.MouseSensitivity.ToString("F1",
                        System.Globalization.CultureInfo.InvariantCulture);
            if (_invertLabel != null)
                _invertLabel.text = "Sumbu Y terbalik: " + (SessionConfig.InvertY ? "ya" : "tidak");
        }

        void ChangeSensitivity(float delta)
        {
            if (SessionFlow.Instance != null)
                SessionFlow.Instance.SetSensitivity(SessionConfig.MouseSensitivity + delta);
            Refresh();
            ApplyToPlayer();
        }

        void ToggleInvert()
        {
            SessionConfig.PersistInvertY(!SessionConfig.InvertY);
            Refresh();
            ApplyToPlayer();
        }

        void ApplyToPlayer()
        {
            var look = FindObjectOfType<FfhfGame.Player.PlayerLook>();
            if (look != null)
            {
                look.SetSensitivity(SessionConfig.MouseSensitivity);
                look.SetInvertY(SessionConfig.InvertY);
            }
        }

        void EndSession()
        {
            Time.timeScale = 1f;
            if (SessionFlow.Instance != null) SessionFlow.Instance.EndSession("quit");
        }
    }
}
