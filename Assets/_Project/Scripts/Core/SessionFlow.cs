using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using FfhfTelemetry;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FfhfGame.Core
{
    /// <summary>
    /// Nyawa satu sesi penelitian: menyiapkan logger, menulis meta.json,
    /// mengatur perpindahan boot → tutorial → level → debrief, dan menutup sesi.
    ///
    /// Aturan penting yang dijaga di sini:
    ///  - SESSION_START hanya sekali per sesi (logger diaktifkan sekali, setelah
    ///    identitas partisipan diketahui — jadi tidak ada log dengan pid salah);
    ///  - meta.json lengkap sesuai §4.4 (termasuk tutorial_completed/aborted/notes);
    ///  - Alt+F4 / tutup paksa TIDAK dianggap keluar normal: meta ditulis ulang
    ///    dengan status "open" dan aborted = true, sehingga pipeline menandainya
    ///    sebagai sesi terpotong (§4.4, §1 definisi selesai);
    ///  - keluar normal dari debrief menulis status "closed" + SESSION_END complete.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class SessionFlow : MonoBehaviour
    {
        public static SessionFlow Instance { get; private set; }

        [Tooltip("Bila true, UI boot/menu dilewati dan sesi langsung berjalan (mode QA).")]
        public bool allowAutopilot = true;

        public bool SessionActive { get; private set; }
        public bool SessionEnded { get; private set; }
        public bool TutorialCompleted { get; private set; }
        public bool LevelFinished { get; private set; }
        public string Notes = "";
        public DateTime StartUtc { get; private set; }
        public string MetaPath { get; private set; }

        TelemetryLogger _logger;
        string _startedIso = "";
        bool _quitHandled;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                // Komponen saja yang dibuang; objek GameSystems tetap hidup
                // supaya PauseMenu/UI di adegan baru tidak ikut hilang.
                Destroy(this);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            SessionConfig.Parse();
            TelemetryState.Reset();
            ApplyDisplaySettings();
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // SceneRouter menyetel timeScale = 1 saat berpindah adegan; untuk mode
            // QA, percepatan waktu harus dipasang kembali setelah adegan selesai dimuat.
            if (SessionConfig.AutopilotEnabled && SessionConfig.TimeScale > 1.001f)
                Time.timeScale = SessionConfig.TimeScale;
        }

        void ApplyDisplaySettings()
        {
            var th = TelemetrySettings.Active;
            QualitySettings.vSyncCount = th.vSyncCount;
            Application.targetFrameRate = th.targetFrameRate;
            Application.runInBackground = true;

            // Percepatan waktu hanya untuk uji cepat QA. Sesi dengan timescale != 1
            // TIDAK boleh dipakai sebagai data penelitian (kecepatan fitur berubah).
            if (SessionConfig.AutopilotEnabled && SessionConfig.TimeScale > 1.001f)
            {
                Time.timeScale = SessionConfig.TimeScale;
                Debug.LogWarning("[SessionFlow] timescale QA = " + SessionConfig.TimeScale +
                                 " (bukan data utama)");
            }

            // Resolusi dikunci 1920×1080 (windowed) sesuai §3, kecuali di batch/QA
            // yang tidak punya jendela nyata.
            if (!Application.isBatchMode && (Screen.width != 1920 || Screen.height != 1080))
            {
                try
                {
                    Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
                }
                catch (Exception)
                {
                    // abaikan bila platform menolak
                }
            }
        }

        void Start()
        {
            string scene = SceneManager.GetActiveScene().name;

            if (SessionConfig.AutopilotEnabled && allowAutopilot)
            {
                StartSession();
                BeginTutorialOrLevel();
                return;
            }

            if (scene == SceneRouter.Boot)
            {
                // IdentityScreen (di 00_Boot) memanggil BeginFromIdentity().
                return;
            }

            // Adegan dimainkan langsung (mis. level dibuka dari Editor):
            // mulai sesi supaya telemetri tetap jalan.
            StartSession();
        }

        // ------------------------------------------------------------------
        // awal sesi
        // ------------------------------------------------------------------
        public bool StartSession()
        {
            if (SessionActive) return true;
            if (SessionEnded) return false;

            _logger = FindOrCreateLogger();
            if (_logger == null)
            {
                Debug.LogError("[SessionFlow] TelemetryLogger tidak tersedia; sesi dibatalkan.");
                return false;
            }

            _logger.participantId = SessionConfig.ParticipantId;
            _logger.sessionSuffix = SessionConfig.SessionSuffix;
            _logger.orderCondition = SessionConfig.OrderCondition;
            _logger.gameVersion = SessionConfig.GameVersion;
            _logger.buildHash = SessionConfig.BuildHash;
            _logger.operatorId = SessionConfig.OperatorId;
            _logger.mouseSensitivity = SessionConfig.MouseSensitivity;
            _logger.invertY = SessionConfig.InvertY;
            _logger.fpsCap = TelemetrySettings.Active.targetFrameRate;
            _logger.usePersistentDataPath = true;
            _logger.flushEvery = 20;

            // GameObject logger diaktifkan di sini supaya Awake-nya berjalan
            // SETELAH identitas diisi (tidak ada meta dengan pid salah).
            _logger.gameObject.SetActive(true);

            StartUtc = DateTimeOffset.UtcNow.UtcDateTime;
            _startedIso = StartUtc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
            SessionActive = true;

            MetaPath = MetaWriter.FindMetaPath(_logger.SessionFolder, _logger.SessionId);
            WriteMeta("open", false, null);

            Debug.Log("[SessionFlow] sesi " + SessionConfig.SessionId + " order=" + SessionConfig.OrderCondition +
                      " autopilot=" + SessionConfig.AutopilotEnabled + " -> " + _logger.SessionFolder);
            return true;
        }

        TelemetryLogger FindOrCreateLogger()
        {
            if (TelemetryLogger.Instance != null) return TelemetryLogger.Instance;

            TelemetryLogger found = FindObjectOfType<TelemetryLogger>(true);
            if (found != null) return found;

            var go = new GameObject("Telemetry");
            go.SetActive(false);
            var logger = go.AddComponent<TelemetryLogger>();
            logger.usePersistentDataPath = true;
            return logger;
        }

        // ------------------------------------------------------------------
        // alur
        // ------------------------------------------------------------------
        /// <summary>Dipanggil layar identitas setelah operator mengisi pid + kondisi.</summary>
        public void BeginFromIdentity(string pid, string order)
        {
            if (SessionEnded) return;
            SessionConfig.ParticipantId = SessionConfig.SanitizePid(pid);
            SessionConfig.OrderCondition = order == "B" ? "B" : "A";
            SessionConfig.RememberOperatorInput();
            if (!StartSession()) return;
            _logger.participantId = SessionConfig.ParticipantId;
            _logger.orderCondition = SessionConfig.OrderCondition;
            WriteMeta("open", false, null);
            SceneRouter.LoadMenu();
        }

        /// <summary>Menu "Mulai": tutorial bila belum, langsung level bila sudah.</summary>
        public void BeginTutorialOrLevel()
        {
            if (SessionEnded) return;
            if (!SessionActive && !StartSession()) return;

            if (SessionConfig.SkipTutorial || TutorialCompleted || TelemetryState.TutorialDone)
            {
                TutorialCompleted = true;
                WriteMeta("open", false, null);
                SceneRouter.LoadLevel();
                return;
            }
            SceneRouter.LoadTutorial();
        }

        public void NotifyTutorialCompleted()
        {
            if (SessionEnded) return;
            TutorialCompleted = true;
            TelemetryState.TutorialDone = true;
            WriteMeta("open", false, null);
            SceneRouter.LoadLevel();
        }

        public void NotifyTutorialAborted()
        {
            if (SessionEnded) return;
            TutorialCompleted = false;
            WriteMeta("open", false, null);
            SceneRouter.LoadMenu();
        }

        public void NotifyLevelFinished()
        {
            if (SessionEnded || LevelFinished) return;
            LevelFinished = true;
            WriteMeta("open", false, null);
        }

        public void SetNotes(string notes)
        {
            Notes = notes ?? "";
        }

        public void SetSensitivity(float value)
        {
            SessionConfig.PersistSensitivity(value);
            if (_logger != null) _logger.mouseSensitivity = SessionConfig.MouseSensitivity;
            if (SessionActive) WriteMeta(SessionEnded ? "closed" : "open", false, null);
        }

        // ------------------------------------------------------------------
        // akhir sesi
        // ------------------------------------------------------------------
        /// <summary>Keluar normal (debrief). reason: complete | quit | error.</summary>
        public void EndSession(string reason)
        {
            if (SessionEnded) return;
            if (!SessionActive)
            {
                SessionEnded = true;
                if (SessionConfig.QuitAfterSession) RequestQuit();
                return;
            }
            SessionEnded = true;
            SessionActive = false;

            ApplyAutoNotes();

            if (_logger != null)
            {
                _logger.Close(reason);
                _logger.enabled = false;
            }

            WriteMeta("closed", false, reason == "complete" ? null : reason);
            WriteDoneMarker("closed");
            Debug.Log("[SessionFlow] sesi selesai (" + reason + ")");

            if (SessionConfig.QuitAfterSession) RequestQuit();
        }

        void ApplyAutoNotes()
        {
            var selfCheck = FindObjectOfType<FfhfGame.DebugTools.LogSelfCheck>(true);
            if (selfCheck == null) return;
            try
            {
                string summary = selfCheck.BuildSummary();
                if (!string.IsNullOrEmpty(summary))
                    Notes = string.IsNullOrEmpty(Notes) ? summary : Notes + " | " + summary;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SessionFlow] LogSelfCheck gagal: " + e.Message);
            }
        }

        void OnApplicationQuit()
        {
            if (_quitHandled) return;
            _quitHandled = true;

            if (!SessionEnded)
            {
                // Tutup berkas supaya utuh, lalu tandai sesi sebagai terpotong.
                if (_logger != null)
                {
                    _logger.Close("quit");
                    // Cegah OnApplicationQuit milik logger menimpa meta lagi.
                    _logger.enabled = false;
                }
                WriteMeta("open", true, "quit_without_debrief");
                WriteDoneMarker("open");
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            // Batas waktu khusus uji cepat. Hanya dipakai QA; tidak pernah aktif
            // pada sesi normal karena AutoSessionSeconds bawaannya 0.
            if (!SessionActive || SessionEnded) return;
            if (SessionConfig.AutoSessionSeconds <= 0f) return;
            if (_logger == null) return;

            if (_logger.NowMs / 1000.0 > SessionConfig.AutoSessionSeconds)
            {
                SetNotes("debug_time_limit_s=" + SessionConfig.AutoSessionSeconds);
                EndSession("quit");
            }
        }

        // ------------------------------------------------------------------
        // meta
        // ------------------------------------------------------------------
        public void WriteMeta(string status, bool aborted, string abortReason)
        {
            if (_logger == null) return;
            if (string.IsNullOrEmpty(MetaPath))
                MetaPath = MetaWriter.FindMetaPath(_logger.SessionFolder, _logger.SessionId);
            if (string.IsNullOrEmpty(MetaPath)) return;

            var meta = new MetaWriter.Meta
            {
                Sid = _logger.SessionId,
                Pid = SessionConfig.ParticipantId,
                Status = status,
                Order = SessionConfig.OrderCondition,
                SessionIndex = SessionConfig.SessionIndex,
                GameVersion = SessionConfig.GameVersion,
                BuildHash = _logger.BuildHashValue,
                UnityVersion = Application.unityVersion,
                StartedUtc = _startedIso,
                EndedUtc = status == "closed"
                    ? DateTimeOffset.UtcNow.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)
                    : "",
                DurationS = _logger.NowMs / 1000.0,
                Monitor = Screen.width + "x" + Screen.height,
                FpsCap = Mathf.RoundToInt(_logger.fpsCap),
                MouseSensitivity = SessionConfig.MouseSensitivity,
                InvertY = SessionConfig.InvertY,
                TutorialCompleted = TutorialCompleted,
                EncountersCompleted = new List<string>(TelemetryState.CompletedEncounters),
                Aborted = aborted,
                AbortReason = abortReason,
                Operator = SessionConfig.OperatorId,
                Notes = Notes ?? ""
            };

            if (TutorialCompleted && !meta.EncountersCompleted.Contains("TUT"))
                meta.EncountersCompleted.Insert(0, "TUT");

            try
            {
                MetaWriter.Write(meta, MetaPath);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SessionFlow] gagal menulis meta: " + e.Message);
            }
        }

        void WriteDoneMarker(string status)
        {
            try
            {
                string path = Path.Combine(Application.persistentDataPath, "session_done.txt");
                File.WriteAllText(path,
                    SessionConfig.SessionId + "|" + status + "|" + MetaPath + "|" + DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                    new System.Text.UTF8Encoding(false));
            }
            catch (Exception)
            {
                // penanda hanya dipakai QA; kegagalan tidak boleh menghentikan sesi
            }
        }

        public void RequestQuit()
        {
#if UNITY_EDITOR
            // Batch QA: keluar dari proses editor supaya skrip penerimaan tahu sesi selesai.
            if (SessionConfig.QuitAfterSession)
            {
                UnityEditor.EditorApplication.Exit(0);
                return;
            }
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ------------------------------------------------------------------
        // aksesori
        // ------------------------------------------------------------------
        public TelemetryLogger Logger => _logger;
        public bool ShouldAutopilot => SessionConfig.AutopilotEnabled && allowAutopilot;
    }
}
