using UnityEngine;

namespace FfhfTelemetry
{
    /// <summary>
    /// Tempat sembunyi (lemari, kolong meja, ruang aman).
    ///
    /// Kenapa dicatat sebagai event, bukan disimpulkan dari posisi: hide adalah
    /// KATEGORI keempat dalam proposal, dan indikatornya adalah masuk/keluar
    /// ruang aman beserta latensi dan durasi (docs/02 §2). Menyimpulkannya dari
    /// posisi tidak bisa membedakan "berhenti di tempat aman" dari "berhenti
    /// karena membeku".
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class HideSpot : MonoBehaviour
    {
        public string spotId = "L1";

        bool _inside;
        double _enteredMs;

        void Reset()
        {
            var col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
        }

        void OnTriggerEnter(Collider other)
        {
            if (_inside || !other.CompareTag("Player")) return;
            _inside = true;
            TelemetryState.Hiding = true;

            var log = TelemetryLogger.Instance;
            _enteredMs = log != null ? log.NowMs : 0.0;

            Telemetry.Event("HIDE_ENTER", TelemetryState.CurrentEncounter, new JD().S("spot_id", spotId));
        }

        void OnTriggerExit(Collider other)
        {
            if (!_inside || !other.CompareTag("Player")) return;
            _inside = false;
            TelemetryState.Hiding = false;

            var log = TelemetryLogger.Instance;
            double dur = log != null ? (log.NowMs - _enteredMs) / 1000.0 : 0.0;

            Telemetry.Event("HIDE_EXIT", TelemetryState.CurrentEncounter,
                new JD().S("spot_id", spotId).N("dur_s", dur));
        }
    }
}
