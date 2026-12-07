using FfhfTelemetry;
using UnityEngine;

namespace FfhfGame.Threat
{
    /// <summary>
    /// Pengejaran setelah ancaman terpicu (§7.4).
    ///
    /// Batasan desain yang dijaga:
    ///  - kecepatan 3,4 m/s < lari pemain 4,2 m/s, jadi "flight" selalu mungkin;
    ///  - pengejaran berhenti bila pemain bersembunyi (hiding = 1);
    ///  - jangan pernah menembus dinding: bila jalur lurus terhalang, ancaman
    ///    berhenti; ia tidak "menebak" jalan memutar (determinisme lebih penting
    ///    daripada AI yang pintar).
    /// </summary>
    public class ChaseAgent : MonoBehaviour
    {
        [Header("Referensi")]
        public ThreatWatcher watcher;
        public PatrolAgent patrol;
        public Transform target;

        [Header("Kejar")]
        public float chaseSpeed = 3.4f;
        public float chaseRadius = 18f;
        public float wallCheckDistance = 0.8f;
        public LayerMask occlusionMask;

        [Header("Berhenti mengejar")]
        public float hidingGiveUpSeconds = 0.6f;

        public bool Armed { get; private set; }
        public bool Chasing { get; private set; }

        float _stunTimer;
        float _hidingTimer;

        void Awake()
        {
            if (watcher == null) watcher = GetComponent<ThreatWatcher>();
            if (patrol == null) patrol = GetComponent<PatrolAgent>();
            chaseSpeed = TelemetrySettings.Active.chaseSpeed;
            if (target == null)
            {
                var player = GameObject.FindWithTag("Player");
                if (player != null) target = player.transform;
            }
        }

        public void Arm(bool armed)
        {
            Armed = armed;
            if (!armed)
            {
                Chasing = false;
                _hidingTimer = 0f;
                StopPatrolState(false);
            }
        }

        public void ResetChase()
        {
            Chasing = false;
            _stunTimer = 0f;
            _hidingTimer = 0f;
            StopPatrolState(false);
        }

        public void Stun(float seconds)
        {
            _stunTimer = Mathf.Max(_stunTimer, seconds);
            Chasing = false;
            if (patrol != null) patrol.SetWatcherState("idle");
        }

        void Update()
        {
            if (target == null) return;

            if (_stunTimer > 0f)
            {
                _stunTimer -= Time.deltaTime;
                if (patrol != null) patrol.SetWatcherState("idle");
                return;
            }

            if (!Armed || watcher == null)
            {
                if (Chasing) StopChase();
                return;
            }

            bool hiding = TelemetryState.Hiding;

            if (hiding)
            {
                _hidingTimer += Time.deltaTime;
                if (_hidingTimer >= hidingGiveUpSeconds && Chasing)
                {
                    // pemain bersembunyi: pengejaran berhenti, tidak ada tangkapan
                    StopChase();
                    if (patrol != null) patrol.SetWatcherState("idle");
                }
                return;
            }
            _hidingTimer = 0f;

            float distance = watcher.Distance;
            bool usable = !float.IsNaN(distance) && !float.IsInfinity(distance);
            bool canStart = watcher.Visible || (usable && distance <= chaseRadius);

            if (!Chasing && canStart)
            {
                Chasing = true;
                if (patrol != null) patrol.SetMovementEnabled(false);
            }

            if (!Chasing) return;

            Vector3 self = new Vector3(transform.position.x, 0f, transform.position.z);
            Vector3 dst = new Vector3(target.position.x, 0f, target.position.z);
            Vector3 delta = dst - self;
            float flatDistance = delta.magnitude;
            if (flatDistance < 0.05f) return;

            Vector3 dir = delta / flatDistance;

            // Jangan menembus dinding: cek halangan tepat di depan badan.
            if (Physics.Raycast(transform.position + Vector3.up * 1.0f, dir,
                    wallCheckDistance + 0.45f, occlusionMask, QueryTriggerInteraction.Ignore))
            {
                if (patrol != null) patrol.SetWatcherState("chase");
                return;
            }

            Vector3 next = self + dir * (chaseSpeed * Time.deltaTime);
            transform.position = new Vector3(next.x, transform.position.y, next.z);
            if (dir.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

            if (patrol != null) patrol.SetWatcherState("chase");
        }

        void StopChase()
        {
            Chasing = false;
            StopPatrolState(true);
        }

        void StopPatrolState(bool resume)
        {
            if (patrol == null) return;
            if (resume)
            {
                patrol.SetMovementEnabled(true);
                patrol.SetWatcherState("patrol");
            }
            else
            {
                patrol.SetMovementEnabled(true);
            }
        }
    }
}
