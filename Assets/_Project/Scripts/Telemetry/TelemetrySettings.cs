using UnityEngine;

namespace FfhfTelemetry
{
    /// <summary>
    /// Satu-satunya sumber ambang untuk seluruh game (kontrak §4.7).
    ///
    /// Aturan: TIDAK ADA skrip lain yang boleh menulis angka ambang di kode.
    /// Bila <c>thresholds.json</c> berubah, aset ini harus diubah pada waktu yang sama
    /// dan nilainya dicatat di docs/telemetry-contract.md.
    ///
    /// Lokasi aset: Assets/_Project/Settings/Resources/TelemetrySettings.asset
    /// (di dalam folder Resources supaya bisa dimuat build tanpa referensi adegan).
    /// </summary>
    [CreateAssetMenu(fileName = "TelemetrySettings", menuName = "FFHF/Telemetry Settings")]
    public class TelemetrySettings : ScriptableObject
    {
        public const string ResourceName = "TelemetrySettings";

        [Header("Identitas versi kontrak")]
        public string thresholdsVersion = "1.0.0";

        [Header("Sampling dan jendela analisis")]
        [Tooltip("Interval sampel dalam detik (10 Hz).")]
        public float sampleInterval = 0.1f;
        [Tooltip("W: jendela pasca-kontak (detik).")]
        public float windowW = 10f;
        [Tooltip("A: jendela antisipasi (detik) sebelum onset.")]
        public float anticipationA = 10f;

        [Header("Onset dan ancaman")]
        [Tooltip("radius onset (meter).")]
        public float onsetRadius = 15f;
        [Tooltip("Sudut pandang efektif untuk 'terlihat'.")]
        public float threatFovDegrees = 70f;
        [Tooltip("Waktu minimum ancaman mencapai pemain setelah onset (detik).")]
        public float minTimeToCatch = 4f;

        [Header("Freeze (dipakai juga oleh pipeline)")]
        public float freezeMinDuration = 1.5f;
        public float freezeMoveDeadzone = 0.2f;
        public float freezeRotDeadzone = 30f;
        [Tooltip("Freeze mikro (detik), hanya informatif.")]
        public float microFreezeMin = 0.3f;

        [Header("Integritas")]
        public float maxGapSeconds = 2f;
        public float awayEps = 0.05f;

        [Header("Kamera dan tampilan")]
        public int targetFrameRate = 60;
        public int vSyncCount = 1;
        public float mouseSensitivityDefault = 1.0f;
        public float mouseSensitivityMin = 0.3f;
        public float mouseSensitivityMax = 3.0f;
        public float pitchLimit = 89f;

        [Header("Pemain (nilai desain §7.3)")]
        public float walkSpeed = 2.8f;
        public float runSpeed = 4.2f;
        public float interactRange = 2.5f;

        [Header("Ancaman (nilai desain §7.4)")]
        public float patrolSpeed = 1.1f;
        public float chaseSpeed = 3.4f;
        public float catchDistance = 1.2f;
        public float catchDwell = 0.6f;

        [Header("Item pertahanan")]
        public int totalItemChargesPerSession = 2;

        static TelemetrySettings _active;
        static bool _warned;

        /// <summary>Aset aktif. Jatuh ke nilai default kode bila aset tidak ditemukan.</summary>
        public static TelemetrySettings Active
        {
            get
            {
                if (_active != null) return _active;
                _active = Resources.Load<TelemetrySettings>(ResourceName);
                if (_active == null)
                {
                    if (!_warned)
                    {
                        _warned = true;
                        UnityEngine.Debug.LogWarning(
                            "[Telemetry] TelemetrySettings tidak ditemukan di Resources; memakai nilai default kode.");
                    }
                    _active = CreateInstance<TelemetrySettings>();
                }
                return _active;
            }
            set { _active = value; }
        }
    }
}
