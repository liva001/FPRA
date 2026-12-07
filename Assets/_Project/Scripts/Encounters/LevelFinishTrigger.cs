using UnityEngine;

namespace FfhfGame.Encounters
{
    /// <summary>Gerbang akhir level: hanya satu yang aktif, sesuai kondisi urutan.</summary>
    [RequireComponent(typeof(Collider))]
    public class LevelFinishTrigger : MonoBehaviour
    {
        public LevelFlow level;
        bool _fired;

        void Reset()
        {
            var col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
        }

        void OnTriggerEnter(Collider other)
        {
            if (_fired || !other.CompareTag("Player")) return;
            _fired = true;
            if (level == null) level = GetComponentInParent<LevelFlow>();
            if (level != null) level.NotifyLevelComplete();
        }
    }
}
