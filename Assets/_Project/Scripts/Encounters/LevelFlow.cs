using FfhfGame.Core;
using FfhfGame.Player;
using UnityEngine;

namespace FfhfGame.Encounters
{
    /// <summary>
    /// Pengatur level 10_Level01: titik spawn sesuai kondisi urutan, checkpoint,
    /// pencapaian akhir level, dan data rute untuk AutoPilot.
    ///
    /// Dua titik spawn hanya membalik URUTAN zona yang dilalui (§7.5 butir 5):
    /// isi encounter tidak berubah antara kondisi A dan B.
    /// </summary>
    public class LevelFlow : MonoBehaviour
    {
        [Header("Spawn (kondisi urutan)")]
        public Transform spawnA;
        public Transform spawnB;

        [Header("Gerbang akhir")]
        public LevelFinishTrigger finishA;
        public LevelFinishTrigger finishB;

        [Header("Batas akhir level (z dunia) — dipakai bila gerbang trigger terlewat")]
        public float finishZNorth = 0f;
        public float finishZSouth = -11f;

        [Header("Rute utama (world, urut dari spawn A ke ujung)")]
        public Vector3[] pathA = new Vector3[0];

        [Header("Zona")]
        public EncounterZone[] zones = new EncounterZone[0];

        public bool SpawnApplied { get; private set; }

        Transform _player;
        PlayerMotor _motor;
        PlayerLook _look;

        void Awake()
        {
            if (GameManager.Instance != null) GameManager.Instance.RegisterLevel(this);
        }

        void Start()
        {
            _player = FindPlayer();
            if (_player != null)
            {
                _motor = _player.GetComponent<PlayerMotor>();
                _look = _player.GetComponentInChildren<PlayerLook>(true);
                if (GameManager.Instance != null) GameManager.Instance.RegisterPlayer(_player);
            }

            ApplySpawn();
            SetupFinishGates();

            if (SessionConfig.AutopilotEnabled && !string.IsNullOrEmpty(SessionConfig.StartEncounter))
                JumpToEncounter(SessionConfig.StartEncounter);
        }

        Transform FindPlayer()
        {
            var go = GameObject.FindWithTag("Player");
            return go != null ? go.transform : null;
        }

        public void ApplySpawn()
        {
            if (_player == null) return;
            bool orderB = SessionConfig.OrderCondition == "B";
            Transform spawn = orderB ? spawnB : spawnA;
            if (spawn == null) spawn = spawnA != null ? spawnA : spawnB;
            if (spawn == null) return;

            PlacePlayer(spawn.position, spawn.eulerAngles.y);
            SpawnApplied = true;
        }

        void SetupFinishGates()
        {
            bool orderB = SessionConfig.OrderCondition == "B";
            if (finishA != null) finishA.gameObject.SetActive(!orderB);
            if (finishB != null) finishB.gameObject.SetActive(orderB);
        }

        void PlacePlayer(Vector3 position, float yaw)
        {
            var rb = _player.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.position = position;
                rb.velocity = Vector3.zero;
                rb.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
            _player.position = position;
            _player.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (_look != null) _look.SetYawPitch(yaw, 0f);
            if (_motor != null) _motor.ResetMotionState();
            GameManager.NotifyTeleport();
        }

        /// <summary>Debug: mulai dari encounter tertentu (sesi hasilnya tidak lengkap).</summary>
        public void JumpToEncounter(string eid)
        {
            if (zones == null) return;
            foreach (var zone in zones)
            {
                if (zone == null || zone.encounterId != eid) continue;
                PlacePlayer(zone.checkpointPoint, zone.checkpointYaw);
                zone.ForceBegin();
                Debug.Log("[LevelFlow] debug mulai dari " + eid);
                return;
            }
            Debug.LogWarning("[LevelFlow] encounter " + eid + " tidak ditemukan untuk -start-encounter");
        }

        public Vector3[] PathForOrder()
        {
            if (pathA == null || pathA.Length == 0) return new Vector3[0];
            if (SessionConfig.OrderCondition != "B") return pathA;

            var reversed = new Vector3[pathA.Length];
            for (int i = 0; i < pathA.Length; i++)
                reversed[i] = pathA[pathA.Length - 1 - i];
            return reversed;
        }

        public void NotifyLevelComplete()
        {
            // Jangan menutup level saat encounter masih berjalan: gerbang akhir
            // bisa tersentuh dari dalam zona (mis. E6) dan membuat ENCOUNTER_END
            // tidak pernah tercatat.
            if (FfhfTelemetry.TelemetryState.CurrentEncounter != null) return;
            if (_levelCompleted) return;
            _levelCompleted = true;
            if (SessionFlow.Instance != null) SessionFlow.Instance.NotifyLevelFinished();
        }

        void Update()
        {
            // Jaring pengaman: pemain tidak boleh hilang ke ruang kosong. Kalau
            // jatuh jauh di bawah lantai (mis. keluar dari ujung koridor), kembalikan
            // ke checkpoint tanpa menghancurkan objek apa pun.
            if (_player == null) return;
            if (_player.position.y <= -1f)
            {
                Debug.LogWarning("[LevelFlow] pemain jatuh ke ruang kosong; dikembalikan ke checkpoint");
                if (GameManager.Instance != null && GameManager.Instance.RespawnPlayer()) return;
                PlacePlayer(new Vector3(2f, 0.05f, -14f), 0f);
                return;
            }

            // Penyelesaian level yang tidak bergantung pada satu collider trigger:
            // setelah tidak ada encounter aktif dan pemain melewati batas z akhir,
            // level dianggap selesai. Ini mencegah sesi berakhir "quit" hanya karena
            // pemain berhenti beberapa sentimeter sebelum kotak trigger.
            if (_levelCompleted) return;
            if (FfhfTelemetry.TelemetryState.CurrentEncounter != null) return;

            bool north = SessionConfig.OrderCondition != "B" && _player.position.z >= finishZNorth;
            bool south = SessionConfig.OrderCondition == "B" && _player.position.z <= finishZSouth;
            if (north || south) NotifyLevelComplete();
        }

        bool _levelCompleted;
    }
}
