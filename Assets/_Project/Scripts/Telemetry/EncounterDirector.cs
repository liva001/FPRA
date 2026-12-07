using UnityEngine;

namespace FfhfTelemetry
{
    /// <summary>
    /// Mengelola satu encounter (E1–E6): menandai awal/akhir jendela encounter,
    /// mengaktifkan ancaman, dan mengosongkan status setelah selesai.
    ///
    /// Pemasangan: GameObject dengan Collider (isTrigger) yang mencakup area encounter.
    /// Urutan A/B cukup diatur dengan mengurutkan posisi pemain (spawn), bukan
    /// mengubah skrip ini — supaya build identik untuk kedua kondisi.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class EncounterDirector : MonoBehaviour
    {
        [Header("Identitas")]
        public string encounterId = "E1";
        [Tooltip("Tandai true hanya untuk area tutorial.")]
        public bool isTutorial = false;

        [Header("Ancaman di encounter ini")]
        public ThreatWatcher[] threats;

        [Header("Pemicu")]
        public bool autoStartOnTrigger = true;
        public bool endOnExit = true;

        bool _running;
        double _startMs;

        void Reset()
        {
            var col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
        }

        public void Begin()
        {
            if (_running) return;
            _running = true;

            var log = TelemetryLogger.Instance;
            _startMs = log != null ? log.NowMs : 0.0;

            TelemetryState.CurrentEncounter = encounterId;

            if (threats != null)
            {
                for (int i = 0; i < threats.Length; i++)
                {
                    if (threats[i] == null) continue;
                    threats[i].ResetOnset();
                    threats[i].SetActive(true);
                }
            }

            Telemetry.Event("ENCOUNTER_START", encounterId);
        }

        public void End(string outcome = "survived")
        {
            if (!_running) return;
            _running = false;

            var log = TelemetryLogger.Instance;
            double dur = log != null ? (log.NowMs - _startMs) / 1000.0 : 0.0;

            Telemetry.Event("ENCOUNTER_END", encounterId, new JD().S("outcome", outcome).N("dur_s", dur));

            if (!isTutorial && !TelemetryState.CompletedEncounters.Contains(encounterId))
            {
                TelemetryState.CompletedEncounters.Add(encounterId);
            }

            if (threats != null)
            {
                for (int i = 0; i < threats.Length; i++)
                {
                    if (threats[i] != null) threats[i].SetActive(false);
                }
            }

            TelemetryState.CurrentEncounter = null;
            TelemetryState.CurrentThreatId = null;
            TelemetryState.CurrentThreatDistance = float.NaN;
            TelemetryState.CurrentThreatVisible = 0;
            TelemetryState.CurrentThreatState = null;
        }

        void OnTriggerEnter(Collider other)
        {
            if (!autoStartOnTrigger) return;
            if (other.CompareTag("Player")) Begin();
        }

        void OnTriggerExit(Collider other)
        {
            if (!endOnExit) return;
            if (other.CompareTag("Player")) End();
        }
    }
}
