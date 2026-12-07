using UnityEngine;

namespace FfhfTelemetry
{
    /// <summary>
    /// Item pertahanan terbatas. Opsi fight harus ADA tetapi tidak gratis —
    /// kalau fight selalu tersedia tanpa biaya, jalur respons menjadi tidak
    /// seimbang dan korelasi dengan kepribadian bisa menjadi artefak desain
    /// (dibahas di docs/04 §6.4).
    ///
    /// Pasang di prefab item, atur maxCharges, lalu panggil Use() dari skrip
    /// interaksi pemain dan ReportAttack() dari skrip serangan.
    /// </summary>
    public class DefenseItem : MonoBehaviour
    {
        public string itemId = "flares";
        [Min(0)] public int maxCharges = 2;

        public int Charges { get; private set; }

        void Awake()
        {
            Charges = maxCharges;
        }

        /// <summary>Dipanggil saat pemain mengambil item.</summary>
        public void PickUp()
        {
            Telemetry.Event("ITEM_PICKUP", TelemetryState.CurrentEncounter,
                new JD().S("item_id", itemId).I("charges", Charges));
        }

        /// <summary>Pemakaian item. Mengembalikan false bila tidak ada sisa.</summary>
        public bool Use()
        {
            if (Charges <= 0) return false;
            Charges--;
            Telemetry.Event("ITEM_USE", TelemetryState.CurrentEncounter,
                new JD().S("item_id", itemId).I("charges_left", Charges));
            return true;
        }
    }

    /// <summary>Pelaporan tempur: serangan pemain dan serangan yang diterima.</summary>
    public static class CombatReporter
    {
        public static void Attack(string threatId, bool hit)
        {
            Telemetry.Event("ATTACK", TelemetryState.CurrentEncounter,
                new JD().S("threat_id", threatId).B("hit", hit));
        }

        public static void PlayerHit(string threatId)
        {
            Telemetry.Event("PLAYER_HIT", TelemetryState.CurrentEncounter, new JD().S("threat_id", threatId));
        }

        public static void PlayerCaught(string threatId)
        {
            Telemetry.Event("PLAYER_CAUGHT", TelemetryState.CurrentEncounter, new JD().S("threat_id", threatId));
        }
    }
}
