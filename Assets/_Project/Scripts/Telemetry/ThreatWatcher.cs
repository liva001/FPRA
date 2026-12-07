using UnityEngine;

namespace FfhfTelemetry
{
    /// <summary>
    /// Pengawas satu ancaman: jarak, keterlihatan, status, dan ONSET.
    ///
    /// ONSET (docs/02 §Notasi) adalah titik nol seluruh fitur pasca-kontak:
    ///   t0 = min(pertama terlihat, jarak masuk radius onset)
    /// Karena itu perhitungannya dilakukan di dalam game dan dicatat sebagai event,
    /// lalu pipeline menghitung ulang sebagai pemeriksaan silang (onset_diagnostics.csv).
    ///
    /// Pemasangan: taruh di GameObject ancaman, isi Target = kamera pemain,
    /// set Occlusion Mask = layer dinding/prop (JANGAN sertakan layer ancaman),
    /// lalu panggil SetActive(true/false) dari EncounterDirector.
    /// </summary>
    public class ThreatWatcher : MonoBehaviour
    {
        [Header("Identitas")]
        public string threatId = "T1";

        [Header("Referensi")]
        [Tooltip("Transform kamera pemain.")]
        public Transform target;

        [Header("Deteksi")]
        [Tooltip("Radius onset dalam meter (dikunci 15 m sesuai proposal §3.5).")]
        public float onsetRadius = 15f;
        [Tooltip("Sudut pandang efektif untuk dianggap 'terlihat'.")]
        public float fovDegrees = 70f;
        [Tooltip("Layer dinding/prop untuk uji halangan. Jangan sertakan layer ancaman.")]
        public LayerMask occlusionMask;
        [Tooltip("Tinggi titik acuan pada ancaman (mata/kepala), relatif terhadap transform.")]
        public float headOffset = 1.2f;

        [Header("Status")]
        [Tooltip("patrol / chase / idle. Perubahan status dicatat sebagai event.")]
        public string state = "patrol";
        public bool activeOnStart = false;

        public float Distance { get; private set; } = float.NaN;
        public bool Visible { get; private set; }

        bool _wasVisible;
        bool _onsetFired;
        string _lastState = "";
        bool _active;
        float _visibleLatchUntil;

        void Awake()
        {
            if (target == null && Camera.main != null) target = Camera.main.transform;
            _active = activeOnStart;
        }

        /// <summary>Aktifkan/matikan ancaman. Dipanggil oleh EncounterDirector.</summary>
        public void SetActive(bool value)
        {
            _active = value;
            if (!value)
            {
                Visible = false;
                Distance = float.NaN;
                _visibleLatchUntil = 0f;
            }
        }

        /// <summary>Kembalikan status onset supaya encounter berikutnya dihitung ulang.</summary>
        public void ResetOnset()
        {
            _onsetFired = false;
            _wasVisible = false;
            _lastState = "";
        }

        void Update()
        {
            if (!_active || target == null) return;

            Vector3 eye = target.position;
            Vector3 point = transform.position + Vector3.up * headOffset;
            Vector3 flat = point - eye;
            flat.y = 0f;
            Distance = flat.magnitude;

            // terlihat = di dalam FOV, tidak terhalang, dan belum terlalu dekat
            Vector3 toThreat = point - eye;
            float angle = Vector3.Angle(target.forward, toThreat);
            bool inFov = angle <= fovDegrees * 0.5f;
            bool blocked = Physics.Linecast(eye, point, occlusionMask, QueryTriggerInteraction.Ignore);
            Visible = inFov && !blocked;

            string eid = TelemetryState.CurrentEncounter;

            // Latch 150 ms: satu frame "terlihat" (mis. saat pemain menoleh cepat)
            // harus tetap muncul pada sampel 10 Hz berikutnya. Tanpa latch, ONSET
            // bisa tercatat di event tetapi `thr_vis` seluruh sampel 0, sehingga
            // pipeline menghitung ulang onset jauh lebih lambat (mismatch > 500 ms).
            if (Visible) _visibleLatchUntil = Time.time + 0.15f;
            bool reportedVisible = Visible || Time.time < _visibleLatchUntil;

            TelemetryState.CurrentThreatId = threatId;
            TelemetryState.CurrentThreatDistance = Distance;
            TelemetryState.CurrentThreatVisible = reportedVisible ? 1 : 0;
            TelemetryState.CurrentThreatState = state;

            if (Visible != _wasVisible)
            {
                Telemetry.Event(
                    Visible ? "THREAT_VISIBLE_BEGIN" : "THREAT_VISIBLE_END",
                    eid,
                    new JD().S("threat_id", threatId).N("dist_m", Distance));
                _wasVisible = Visible;
            }

            if (state != _lastState)
            {
                _lastState = state;
                Telemetry.Event("THREAT_STATE", eid, new JD().S("threat_id", threatId).S("state", state));
            }

            if (!_onsetFired && (Visible || Distance <= onsetRadius))
            {
                _onsetFired = true;
                // aturan yang lebih dulu terpenuhi; bila bersamaan, "visible" yang dipakai
                string rule = (!Visible && Distance <= onsetRadius) ? "radius" : "visible";
                Telemetry.Event("ONSET", eid, new JD().S("rule", rule).N("dist_m", Distance));
            }
        }
    }
}
