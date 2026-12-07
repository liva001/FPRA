using FfhfGame.Player;
using UnityEngine;

namespace FfhfGame.Encounters
{
    /// <summary>Pintu penghubung antar-encounter. Dibuka dengan E; tidak mencatat event sendiri.</summary>
    public class DoorInteractable : MonoBehaviour, IInteractable
    {
        public Transform pivot;
        public float openAngle = 95f;
        public float openSpeed = 220f;
        public bool locked = false;

        public string PromptText => locked ? "Terkunci" : "Buka pintu (E)";

        bool _open;
        float _current;
        float _target;

        void Awake()
        {
            if (pivot == null) pivot = transform;
        }

        public void Interact(Interaction source)
        {
            if (locked) return;
            _open = !_open;
            _target = _open ? openAngle : 0f;
        }

        void Update()
        {
            if (pivot == null) return;
            _current = Mathf.MoveTowards(_current, _target, openSpeed * Time.deltaTime);
            pivot.localRotation = Quaternion.Euler(0f, _current, 0f);
        }
    }
}
