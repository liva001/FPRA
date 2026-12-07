using UnityEngine;

namespace FfhfTelemetry
{
    public enum RouteKind
    {
        escape,
        dark,
        lit,
        approach
    }

    /// <summary>
    /// Portal bercabang yang menandai PILIHAN rute pemain.
    ///
    /// Dua fitur bergantung padanya:
    ///   - flight: `fl_route_escape` (portal kind = escape di jendela pasca-kontak)
    ///   - antisipasi: `an_dark` (rute gelap dipilih di jendela 10 detik sebelum onset)
    ///
    /// Tanpa portal bertanda, rute hanya bisa ditebak dari posisi, dan
    /// "memilih jalan gelap" tidak bisa dibedakan dari "kebetulan lewat situ".
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class RoutePortal : MonoBehaviour
    {
        public string portalId = "P1";
        public RouteKind kind = RouteKind.lit;

        string _reportedFor = "\u0000";

        void Reset()
        {
            var col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
        }

        void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag("Player")) return;

            string eid = TelemetryState.CurrentEncounter;
            if (_reportedFor == eid) return; // satu laporan per encounter per portal

            _reportedFor = eid;
            Telemetry.Event("ROUTE_CHOICE", eid,
                new JD().S("portal_id", portalId).S("kind", kind.ToString()));
        }
    }
}
