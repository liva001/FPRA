using UnityEngine;

namespace FfhfGame.Core
{
    /// <summary>
    /// Registry runtime untuk sesi: pemain, level, dan titik checkpoint.
    /// Dipakai CatchResolver (minta respawn) dan LevelFlow (daftar diri).
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        /// <summary>
        /// Bertambah setiap kali pemain dipindahkan secara paksa (respawn/teleport).
        /// AutoPilot memakai ini untuk menyelaraskan rute setelah lompatan posisi,
        /// tanpa salah mengira frame tersendat sebagai teleport.
        /// </summary>
        public static int TeleportVersion { get; private set; }

        public static void NotifyTeleport()
        {
            TeleportVersion++;
        }

        public Transform Player { get; private set; }
        public FfhfGame.Encounters.LevelFlow Level { get; private set; }

        public Vector3 CheckpointPosition { get; private set; }
        public float CheckpointYaw { get; private set; }
        public bool HasCheckpoint { get; private set; }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void RegisterPlayer(Transform player)
        {
            Player = player;
            if (!HasCheckpoint && player != null)
                SetCheckpoint(player.position, player.eulerAngles.y);
        }

        public void RegisterLevel(FfhfGame.Encounters.LevelFlow level)
        {
            Level = level;
        }

        public void SetCheckpoint(Vector3 position, float yaw)
        {
            CheckpointPosition = position;
            CheckpointYaw = yaw;
            HasCheckpoint = true;
        }

        /// <summary>Kembalikan pemain ke checkpoint tanpa menghancurkan apa pun (§4.8).</summary>
        public bool RespawnPlayer()
        {
            if (Player == null || !HasCheckpoint) return false;

            var rb = Player.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.position = CheckpointPosition;
                rb.rotation = Quaternion.Euler(0f, CheckpointYaw, 0f);
            }
            else
            {
                Player.position = CheckpointPosition;
            }
            Player.rotation = Quaternion.Euler(0f, CheckpointYaw, 0f);
            NotifyTeleport();

            var look = Player.GetComponentInChildren<FfhfGame.Player.PlayerLook>(true);
            if (look != null) look.SetYawPitch(CheckpointYaw, 0f);

            var motor = Player.GetComponent<FfhfGame.Player.PlayerMotor>();
            if (motor != null) motor.ResetMotionState();

            return true;
        }
    }
}
