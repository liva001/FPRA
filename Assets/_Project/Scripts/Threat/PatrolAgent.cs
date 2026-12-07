using FfhfTelemetry;
using UnityEngine;

namespace FfhfGame.Threat
{
    /// <summary>
    /// Patroli waypoint tetap (bukan NavMesh acak, bukan Random) sesuai §7.4.
    /// Kecepatan dan waktu berhenti konstan supaya posisi ancaman pada detik ke-t
    /// sama untuk semua partisipan.
    /// </summary>
    public class PatrolAgent : MonoBehaviour
    {
        [Header("Rute (posisi world, diisi generator level)")]
        public Vector3[] waypoints = new Vector3[0];
        public float speed = 1.1f;
        public float waitAtWaypoint = 1.0f;
        public bool loop = true;

        [Header("Status")]
        public string patrolState = "patrol";

        public ThreatWatcher watcher;
        public int CurrentIndex { get; private set; }
        public bool Paused { get; private set; }

        int _direction = 1;
        float _waitTimer;
        bool _movingEnabled = true;

        void Awake()
        {
            if (watcher == null) watcher = GetComponent<ThreatWatcher>();
            if (watcher == null) watcher = GetComponentInChildren<ThreatWatcher>();
            speed = TelemetrySettings.Active.patrolSpeed;
            if (waypoints != null && waypoints.Length > 0) transform.position = waypoints[0];
        }

        public void ResetPatrol()
        {
            CurrentIndex = 0;
            _direction = 1;
            _waitTimer = 0f;
            Paused = false;
            if (waypoints != null && waypoints.Length > 0)
            {
                transform.position = waypoints[0];
                // Langsung menuju titik berikutnya: kalau tetap di indeks 0, Update
                // akan menganggap sudah sampai, memicu jeda 1,2 s, dan mengubah status
                // ke "idle" tepat setelah "patrol" — dua THREAT_STATE dalam < 50 ms
                // yang dibaca pipeline sebagai duplikasi event.
                if (waypoints.Length > 1) CurrentIndex = 1;
            }
            SetWatcherState(patrolState);
        }

        public void SetMovementEnabled(bool value)
        {
            _movingEnabled = value;
        }

        public void SetWatcherState(string state)
        {
            if (watcher != null && watcher.state != state) watcher.state = state;
        }

        void Update()
        {
            if (!_movingEnabled) return;
            if (waypoints == null || waypoints.Length < 2) return;

            if (_waitTimer > 0f)
            {
                _waitTimer -= Time.deltaTime;
                SetWatcherState("idle");
                return;
            }

            Vector3 target = waypoints[CurrentIndex];
            Vector3 flatSelf = new Vector3(transform.position.x, 0f, transform.position.z);
            Vector3 flatTarget = new Vector3(target.x, 0f, target.z);
            Vector3 delta = flatTarget - flatSelf;

            if (delta.magnitude <= 0.08f)
            {
                transform.position = new Vector3(target.x, transform.position.y, target.z);
                Advance();
                return;
            }

            Vector3 dir = delta.normalized;
            Vector3 next = flatSelf + dir * (speed * Time.deltaTime);
            transform.position = new Vector3(next.x, transform.position.y, next.z);
            FaceDirection(dir);
            SetWatcherState(patrolState);
        }

        void Advance()
        {
            _waitTimer = waitAtWaypoint;
            if (_direction > 0)
            {
                if (CurrentIndex >= waypoints.Length - 1) { _direction = -1; CurrentIndex--; }
                else CurrentIndex++;
            }
            else
            {
                if (CurrentIndex <= 0) { _direction = 1; CurrentIndex++; }
                else CurrentIndex--;
            }
        }

        void FaceDirection(Vector3 dir)
        {
            if (dir.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        }
    }
}
