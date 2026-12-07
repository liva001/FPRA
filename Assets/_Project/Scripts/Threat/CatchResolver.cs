using FfhfTelemetry;
using FfhfGame.Core;
using FfhfGame.Encounters;
using UnityEngine;

namespace FfhfGame.Threat
{
    /// <summary>
    /// Tangkapan pemain (§7.4): jarak &lt; 1,2 m selama 0,6 s → PLAYER_CAUGHT,
    /// layar hitam singkat, lalu RESPAWN di checkpoint. Tidak ada objek yang
    /// di-Destroy (§4.8): ancaman hanya direset dan di-stun.
    ///
    /// Encounter TIDAK diulang dari awal: satu encounter tetap menghasilkan satu
    /// ENCOUNTER_START/END dan satu ONSET. Kalau encounter diulang, log akan punya
    /// dua jendela dengan eid sama dan pipeline akan menghitung onset dua kali.
    /// </summary>
    public class CatchResolver : MonoBehaviour
    {
        [Header("Referensi")]
        public ThreatWatcher watcher;
        public PatrolAgent patrol;
        public ChaseAgent chase;
        public EncounterZone zone;

        [Header("Ambang")]
        public float catchDistance = 1.2f;
        public float catchDwell = 0.6f;
        public float hitDistance = 1.8f;
        public float respawnStunSeconds = 4f;

        float _dwell;
        bool _hitLogged;
        public int CatchCount { get; private set; }

        void Awake()
        {
            if (watcher == null) watcher = GetComponent<ThreatWatcher>();
            if (patrol == null) patrol = GetComponent<PatrolAgent>();
            if (chase == null) chase = GetComponent<ChaseAgent>();
            var th = TelemetrySettings.Active;
            catchDistance = th.catchDistance;
            catchDwell = th.catchDwell;
        }

        public void ResetCatchState()
        {
            _dwell = 0f;
            _hitLogged = false;
        }

        void Update()
        {
            if (watcher == null || !watcher.isActiveAndEnabled) return;
            if (TelemetryState.Hiding)
            {
                _dwell = 0f;
                return;
            }

            float d = watcher.Distance;
            if (float.IsNaN(d) || float.IsInfinity(d))
            {
                _dwell = 0f;
                return;
            }

            if (d < hitDistance && !_hitLogged)
            {
                _hitLogged = true;
                CombatReporter.PlayerHit(watcher.threatId);
            }

            if (d < catchDistance)
            {
                _dwell += Time.deltaTime;
                if (_dwell >= catchDwell) Catch();
            }
            else
            {
                _dwell = 0f;
            }
        }

        void Catch()
        {
            _dwell = 0f;
            _hitLogged = false;
            CatchCount++;

            CombatReporter.PlayerCaught(watcher.threatId);

            var hud = FfhfGame.UI.HudUI.Instance;
            if (hud != null) hud.FlashBlack(0.8f);

            if (GameManager.Instance != null && GameManager.Instance.RespawnPlayer())
                Telemetry.Event("RESPAWN", TelemetryState.CurrentEncounter);

            if (zone != null) zone.NotifyPlayerCaught();

            // Jangan biarkan tertangkap berulang kali tanpa jeda.
            if (chase != null) chase.Stun(respawnStunSeconds);
            if (patrol != null)
            {
                patrol.ResetPatrol();
                patrol.SetMovementEnabled(true);
            }
        }
    }
}
