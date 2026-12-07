using FfhfTelemetry;
using UnityEngine;

namespace FfhfGame.Player
{
    /// <summary>Objek yang bisa dipakai lewat tombol interaksi (E).</summary>
    public interface IInteractable
    {
        string PromptText { get; }
        void Interact(Interaction source);
    }

    /// <summary>
    /// Interaksi berbasis raycast 2,5 m: menampilkan prompt dan meneruskan aksi ke
    /// item pertahanan, pintu, atau catatan. Tempat sembunyi sengaja TIDAK lewat
    /// tombol: pemain cukup berjalan masuk, supaya "hide" terukur dari perpindahan
    /// (dan tidak bergantung pada satu tombol yang bisa ditekan tanpa bermaksud).
    /// </summary>
    public class Interaction : MonoBehaviour
    {
        [Header("Referensi")]
        public Camera cameraTransform;

        [Header("Jangkauan")]
        public float range = 2.5f;
        public LayerMask interactMask = ~0;
        public KeyCode interactKey = KeyCode.E;

        public string CurrentPrompt { get; private set; } = "";
        public bool HasTarget => _target != null || _item != null;

        IInteractable _target;
        DefenseItem _item;

        void Awake()
        {
            if (cameraTransform == null) cameraTransform = GetComponentInChildren<Camera>(true);
            range = TelemetrySettings.Active.interactRange;
        }

        void Update()
        {
            Scan();

            bool pressed = false;
#if ENABLE_LEGACY_INPUT_MANAGER
            pressed = Input.GetKeyDown(interactKey);
#endif
            if (pressed) Interact();
        }

        void Scan()
        {
            _target = null;
            _item = null;
            CurrentPrompt = "";

            if (cameraTransform == null) return;

            Ray ray = new Ray(cameraTransform.transform.position, cameraTransform.transform.forward);
            if (!Physics.Raycast(ray, out RaycastHit hit, range, interactMask, QueryTriggerInteraction.Ignore))
                return;

            _target = hit.collider.GetComponentInParent<IInteractable>();
            if (_target != null)
            {
                CurrentPrompt = _target.PromptText;
                return;
            }

            _item = hit.collider.GetComponentInParent<DefenseItem>();
            if (_item != null)
            {
                var carrying = GetComponent<CarryingItem>();
                CurrentPrompt = carrying != null && carrying.CanPickUp(_item)
                    ? "Ambil item pertahanan (E)"
                    : "Item pertahanan (tidak bisa dibawa lagi)";
            }
        }

        public void Interact()
        {
            if (_target != null)
            {
                _target.Interact(this);
                return;
            }

            if (_item != null)
            {
                var carrying = GetComponent<CarryingItem>();
                if (carrying != null && carrying.CanPickUp(_item)) carrying.PickUp(_item);
                Scan();
            }
        }
    }
}
