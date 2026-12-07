using FfhfTelemetry;
using UnityEngine;

namespace FfhfGame.Player
{
    /// <summary>
    /// Inventaris item pertahanan: total 2 muatan per sesi, tidak diisi ulang,
    /// dan hanya tersedia di E3/E5/E6 (§2.2). Item boleh diambil di salah satu
    /// encounter itu; begitu sesi sudah memberi muatan, item lain tidak memberi
    /// tambahan (mencegah "fight" menjadi gratis dan tak terbatas).
    ///
    /// Serangan tanpa item tetap mungkin (dorongan), tetapi efeknya jauh lebih
    /// pendek daripada memakai item — jalur fight ada, biayanya tetap terasa.
    /// </summary>
    public class CarryingItem : MonoBehaviour
    {
        [Header("Referensi")]
        public Camera cameraTransform;
        public KeyCode useKey = KeyCode.F;
        public KeyCode attackKey = KeyCode.Mouse0;

        [Header("Tempur")]
        public float meleeRange = 2.5f;
        public float stunSeconds = 1.5f;
        public float itemStunSeconds = 4.0f;
        public LayerMask attackMask = ~0;

        public DefenseItem HeldItem { get; private set; }
        public int Charges => HeldItem != null ? HeldItem.Charges : 0;

        bool _everGranted;

        void Awake()
        {
            if (cameraTransform == null) cameraTransform = GetComponentInChildren<Camera>(true);
        }

        void Update()
        {
            bool use = false, attack = false;
#if ENABLE_LEGACY_INPUT_MANAGER
            use = Input.GetKeyDown(useKey);
            attack = Input.GetKeyDown(attackKey);
#endif
            if (use) UseItem();
            if (attack) Attack();
        }

        public bool CanPickUp(DefenseItem item)
        {
            return item != null && !_everGranted && item.Charges > 0;
        }

        public void PickUp(DefenseItem item)
        {
            if (!CanPickUp(item)) return;

            HeldItem = item;
            _everGranted = true;
            item.PickUp();

            // Item lain di dunia tidak lagi bisa diambil (tidak ada isi ulang).
            foreach (var other in FindObjectsOfType<DefenseItem>())
            {
                if (other != null && other != item) other.gameObject.SetActive(false);
            }
        }

        /// <summary>Dipanggil tombol F atau AutoPilot.</summary>
        public bool UseItem()
        {
            if (HeldItem == null || HeldItem.Charges <= 0) return false;
            if (!HeldItem.Use()) return false;

            StunThreats(itemStunSeconds);
            if (FfhfGame.UI.HudUI.Instance != null) FfhfGame.UI.HudUI.Instance.FlashBlack(0.25f);
            return true;
        }

        /// <summary>Serangan jarak dekat (klik kiri). Catat ATTACK apa pun hasilnya.</summary>
        public bool Attack()
        {
            string threatId = "";
            bool hit = false;

            if (cameraTransform != null)
            {
                Ray ray = new Ray(cameraTransform.transform.position, cameraTransform.transform.forward);
                if (Physics.Raycast(ray, out RaycastHit info, meleeRange, attackMask, QueryTriggerInteraction.Ignore))
                {
                    var watcher = info.collider.GetComponentInParent<ThreatWatcher>();
                    if (watcher != null)
                    {
                        threatId = watcher.threatId;
                        hit = true;
                        var chase = watcher.GetComponent<FfhfGame.Threat.ChaseAgent>();
                        if (chase != null) chase.Stun(stunSeconds);
                    }
                }
            }

            if (string.IsNullOrEmpty(threatId))
            {
                var active = FindObjectOfType<ThreatWatcher>();
                if (active != null) threatId = active.threatId;
            }

            CombatReporter.Attack(threatId, hit);
            return hit;
        }

        void StunThreats(float seconds)
        {
            foreach (var chase in FindObjectsOfType<FfhfGame.Threat.ChaseAgent>())
                if (chase != null) chase.Stun(seconds);
        }
    }
}
