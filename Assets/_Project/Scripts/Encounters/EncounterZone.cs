using FfhfTelemetry;
using FfhfGame.Core;
using FfhfGame.Threat;
using UnityEngine;

namespace FfhfGame.Encounters
{
    /// <summary>
    /// Satu zona encounter E1–E6.
    ///
    /// Tanggung jawab (L):
    ///  - memulai/mengakhiri encounter lewat EncounterDirector (milik T);
    ///  - menetapkan checkpoint dan mencatat CHECKPOINT;
    ///  - menjadwalkan TEPAT satu SCARE pada offset waktu tetap;
    ///  - mengakhiri encounter dengan outcome yang benar
    ///    (survived / caught / skipped / timeout);
    ///  - menyediakan jalur untuk AutoPilot (debug) tanpa mengubah isi encounter.
    ///
    /// Yang TIDAK dilakukan: mengubah ambang, menambah event, atau menghitung fitur.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class EncounterZone : MonoBehaviour
    {
        public static readonly System.Collections.Generic.List<EncounterZone> All =
            new System.Collections.Generic.List<EncounterZone>();

        [Header("Identitas")]
        public string encounterId = "E1";
        public int sequence = 1;

        [Header("Komponen")]
        public EncounterDirector director;
        public ThreatWatcher threat;
        public PatrolAgent patrol;
        public ChaseAgent chase;
        public ChaseAgent[] extraChaseAgents;
        public ScareTrigger scare;
        public HideSpot hideSpot;

        [Header("Rute AutoPilot (debug)")]
        public Vector3[] routeIn = new Vector3[0];
        public Vector3[] routeOut = new Vector3[0];
        public Vector3[] routeEscape = new Vector3[0];
        public Vector3[] routeInB = new Vector3[0];
        public Vector3[] routeOutB = new Vector3[0];
        public Vector3[] routeEscapeB = new Vector3[0];
        public Vector3 hideApproach;

        [Header("Tempat sembunyi (dua, simetris)")]
        public HideSpot[] hideSpots = new HideSpot[0];

        [Header("Checkpoint")]
        public Vector3 checkpointPoint;
        public float checkpointYaw;

        [Header("Aturan encounter")]
        public bool armChaseAtStart = true;
        public float scareOffsetSeconds = 12f;
        public float timeoutSeconds = 150f;

        public bool Running { get; private set; }
        public bool Completed { get; private set; }
        public bool WasCaught { get; private set; }
        public bool ScareFired { get; private set; }
        public double StartMs { get; private set; }
        public int Index => sequence;

        double _scareAtMs;
        bool _checkpointLogged;

        void Reset()
        {
            var col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
        }

        void Awake()
        {
            if (director == null) director = GetComponent<EncounterDirector>();
            if (director != null)
            {
                director.autoStartOnTrigger = false; // trigger dikelola EncounterZone
                director.endOnExit = false;
                director.encounterId = encounterId;
            }
            if (hideSpot == null) hideSpot = GetComponentInChildren<HideSpot>();
            if (threat == null && patrol != null) threat = patrol.watcher;
            if (chase == null && patrol != null) chase = patrol.GetComponent<ChaseAgent>();

            // Jaring pengaman: EncounterDirector yang menyalakan ancaman lewat
            // daftar `threats`. Kalau skrip zona lupa mengisinya, ancaman tidak
            // pernah aktif dan ONSET tidak akan pernah tercatat.
            if (director != null && threat != null &&
                (director.threats == null || director.threats.Length == 0))
                director.threats = new[] { threat };
            var col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
            All.Add(this);
        }

        void OnDestroy()
        {
            All.Remove(this);
        }

        void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag("Player")) return;
            if (Running || Completed) return;
            var log = TelemetryLogger.Instance;
            if (log == null) return;
            Begin();
        }

        void OnTriggerExit(Collider other)
        {
            if (!other.CompareTag("Player")) return;
            if (!Running) return;
            End(WasCaught ? "caught" : "survived");
        }

        public void Begin()
        {
            if (Running || Completed) return;
            var log = TelemetryLogger.Instance;
            Running = true;
            WasCaught = false;
            StartMs = log != null ? log.NowMs : 0.0;
            _scareAtMs = StartMs + scareOffsetSeconds * 1000.0;
            ScareFired = false;

            if (director == null) director = GetComponent<EncounterDirector>();
            if (director != null) director.Begin();

            if (GameManager.Instance != null)
            {
                GameManager.Instance.SetCheckpoint(checkpointPoint, checkpointYaw);
                if (!_checkpointLogged)
                {
                    _checkpointLogged = true;
                    Telemetry.Event("CHECKPOINT", encounterId);
                }
            }

            if (chase != null) chase.Arm(armChaseAtStart);
            if (extraChaseAgents != null)
                for (int i = 0; i < extraChaseAgents.Length; i++)
                    if (extraChaseAgents[i] != null) extraChaseAgents[i].Arm(armChaseAtStart);
            if (patrol != null) patrol.ResetPatrol();
            if (scare != null) scare.ResetForEncounter();
        }

        void Update()
        {
            if (!Running) return;
            // Saat jeda, simulasi berhenti: jangan jadwalkan SCARE dan jangan
            // menghitung timeout memakai waktu nyata. Jam telemetri tetap berjalan;
            // durasi jeda tercatat lewat PAUSE/RESUME dan fitur pz_*.
            if (TelemetryState.Paused) return;

            var log = TelemetryLogger.Instance;
            double now = log != null ? log.NowMs : 0.0;

            if (!ScareFired && scare != null && now >= _scareAtMs)
            {
                ScareFired = true;
                scare.FireOnce();
            }

            if (now - StartMs > timeoutSeconds * 1000.0)
                End("timeout");
        }

        public void End(string outcome)
        {
            if (!Running) return;
            Running = false;
            Completed = true;

            if (director != null) director.End(outcome);

            // Segarkan meta supaya sesi yang terpotong setelah encounter ini tetap
            // mencatat encounter yang sudah selesai (bukan hanya ["TUT"]).
            if (SessionFlow.Instance != null)
                SessionFlow.Instance.WriteMeta("open", false, null);

            if (chase != null) chase.Arm(false);
            if (extraChaseAgents != null)
                for (int i = 0; i < extraChaseAgents.Length; i++)
                    if (extraChaseAgents[i] != null) extraChaseAgents[i].Arm(false);
            if (patrol != null) patrol.SetMovementEnabled(true);
        }

        public void NotifyPlayerCaught()
        {
            WasCaught = true;
        }

        /// <summary>Tempat sembunyi terdekat dari posisi tertentu (dipakai AutoPilot).</summary>
        public HideSpot NearestHideSpot(Vector3 from)
        {
            HideSpot best = null;
            float bestDistance = float.MaxValue;
            if (hideSpots != null)
            {
                for (int i = 0; i < hideSpots.Length; i++)
                {
                    var spot = hideSpots[i];
                    if (spot == null) continue;
                    float d = Vector3.Distance(
                        new Vector3(from.x, 0f, from.z),
                        new Vector3(spot.transform.position.x, 0f, spot.transform.position.z));
                    if (d < bestDistance) { bestDistance = d; best = spot; }
                }
            }
            if (best == null) best = hideSpot;
            return best;
        }

        /// <summary>Dipakai AutoPilot saat mulai dari encounter tertentu (debug).</summary>
        public void ForceBegin()
        {
            Completed = false;
            Begin();
        }
    }
}
