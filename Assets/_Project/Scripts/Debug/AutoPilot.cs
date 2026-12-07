using System.Collections.Generic;
using FfhfGame.Core;
using FfhfGame.Encounters;
using FfhfGame.Player;
using FfhfTelemetry;
using UnityEngine;

namespace FfhfGame.DebugTools
{
    /// <summary>
    /// Pengemudi perilaku tetap untuk QA (profil flee/hide/freeze/approach).
    /// Dipilih lewat argumen command line: -autopilot hide -autopilot-encounters E4
    ///
    /// Alur setiap encounter (penting agar kategori terdeteksi, bukan hanya "lewat"):
    ///   masuk zona → berjalan ke sudut onset (Approach) → ONSET →
    ///   aksi sesuai profil → keluar zona.
    ///
    /// AutoPilot HANYA menggerakkan pemain; tidak mengubah ancaman, ambang, atau
    /// telemetri. Semua yang dicatat adalah akibat dari gerakan itu.
    /// </summary>
    public class AutoPilot : MonoBehaviour
    {
        public LevelFlow level;
        public PlayerMotor motor;
        public PlayerLook look;
        public CarryingItem carrying;

        public float arriveDistance = 1.6f;
        public float maxTurnRate = 220f;
        public float hideSeconds = 5f;
        public float freezeSeconds = 8f;
        public float approachSeconds = 9f;
        public float escapeSeconds = 25f;

        enum Mode { Travel, ZoneApproach, Flee, HideRun, HideWait, FreezeWait, Fight, Exit, Stop }

        string _profile;
        Mode _mode = Mode.Travel;
        EncounterZone _zone;
        bool _onsetSeen;

        readonly List<Vector3> _goals = new List<Vector3>();
        int _goalIndex;
        Vector3[] _path;
        int _pathIndex;
        float _timer;
        float _stuckTimer;
        float _attackTimer;
        int _attackCount;
        bool _itemUsed;
        float _lastLogAt;
        int _teleportVersion;
        Vector3 _lastPlayerPosition = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        float _qaPauseAt = -1f;
        float _qaPauseUntil = -1f;
        bool _qaPausedThisZone;

        Vector3 PlayerPosition => motor != null ? motor.transform.position : transform.position;

        // ------------------------------------------------------------------
        void Start()
        {
            _profile = SessionConfig.AutopilotProfile;
            if (level == null) level = FindObjectOfType<LevelFlow>();
            if (motor == null)
            {
                var player = GameObject.FindWithTag("Player");
                if (player != null)
                {
                    motor = player.GetComponent<PlayerMotor>();
                    look = player.GetComponentInChildren<PlayerLook>(true);
                    carrying = player.GetComponent<CarryingItem>();
                }
            }
            if (look != null) look.allowMouseInput = false;
            if (motor != null) motor.externalInputEnabled = true;
            if (level != null) _path = level.PathForOrder();
            _pathIndex = 0;
            _lastPlayerPosition = PlayerPosition;
            _teleportVersion = GameManager.TeleportVersion;

            Debug.Log("[AutoPilot] profil=" + _profile + " encounterFilter=" + SessionConfig.AutopilotEncounters +
                      " pathPoints=" + (_path != null ? _path.Length : 0) +
                      " motor=" + (motor != null) + " look=" + (look != null));
        }

        void Update()
        {
            if (motor == null || look == null) return;
            if (SessionFlow.Instance == null || SessionFlow.Instance.SessionEnded) return;

            HandleTeleport();
            TrackZone();
            HandleQaPause();

            switch (_mode)
            {
                case Mode.Travel:
                case Mode.ZoneApproach:
                case Mode.Flee:
                case Mode.HideRun:
                case Mode.Exit:
                    TickNavigation();
                    break;

                case Mode.HideWait:
                case Mode.FreezeWait:
                    _timer -= Time.deltaTime;
                    motor.SetExternalInput(Vector2.zero, false);
                    if (_timer <= 0f) BeginExit();
                    break;

                case Mode.Fight:
                    TickFight();
                    break;

                case Mode.Stop:
                    motor.SetExternalInput(Vector2.zero, false);
                    break;
            }

            LogThrottled();
        }

        // ------------------------------------------------------------------
        // transisi
        // ------------------------------------------------------------------
        void HandleTeleport()
        {
            if (GameManager.TeleportVersion == _teleportVersion) return;
            _teleportVersion = GameManager.TeleportVersion;

            _goals.Clear();
            _goalIndex = 0;

            // Setelah ONSET, pemain yang di-respawn TIDAK mengulang pendekatan:
            // encounter-nya masih berjalan dan ONSET hanya boleh terjadi sekali.
            // Langsung menuju ujung jalur kabur (keluar zona) supaya tidak terjebak
            // dalam lingkaran tangkap → respawn → tangkap.
            if (_zone != null && _onsetSeen)
            {
                var escape = EscapeRoute(_zone);
                if (escape.Length > 0) _goals.Add(escape[escape.Length - 1]);
                _mode = Mode.Flee;
                _timer = escapeSeconds;
                return;
            }

            if (_zone != null) BeginZoneApproach(_zone);
            else { _mode = Mode.Travel; SyncPathIndex(); }
        }

        void TrackZone()
        {
            var current = CurrentZone();
            if (current == _zone) return;

            _zone = current;
            _goals.Clear();
            _goalIndex = 0;
            _onsetSeen = false;
            _attackCount = 0;
            _itemUsed = false;
            _qaPausedThisZone = false;
            _qaPauseAt = -1f;

            if (_zone != null) BeginZoneApproach(_zone);
            else { _mode = Mode.Travel; SyncPathIndex(); }
        }

        bool AcceptsZone(EncounterZone zone)
        {
            string filter = SessionConfig.AutopilotEncounters;
            if (string.IsNullOrEmpty(filter)) return true;
            foreach (string part in filter.Split(','))
                if (part.Trim() == zone.encounterId) return true;
            return false;
        }

        void BeginZoneApproach(EncounterZone zone)
        {
            if (!AcceptsZone(zone))
            {
                BeginExit();
                return;
            }

            AddRange(IsOrderB() ? zone.routeInB : zone.routeIn);
            _mode = Mode.ZoneApproach;
        }

        void BeginExit()
        {
            _goals.Clear();
            _goalIndex = 0;
            if (_zone != null) AddRange(OutRoute(_zone));
            _mode = Mode.Exit;
        }

        void OnOnset()
        {
            _onsetSeen = true;
            _goals.Clear();
            _goalIndex = 0;
            if (SessionConfig.AutopilotPauseSeconds > 0f)
                _qaPauseAt = Time.unscaledTime + 1f;

            switch (_profile)
            {
                case "flee":
                    AddRange(EscapeRoute(_zone));
                    _timer = escapeSeconds;
                    _mode = Mode.Flee;
                    break;

                case "hide":
                    var spot = _zone != null ? _zone.NearestHideSpot(PlayerPosition) : null;
                    if (spot != null) _goals.Add(spot.transform.position);
                    _mode = Mode.HideRun;
                    break;

                case "approach":
                    _timer = approachSeconds;
                    _mode = Mode.Fight;
                    break;

                default: // freeze
                    _timer = freezeSeconds;
                    _mode = Mode.FreezeWait;
                    break;
            }
        }

        // ------------------------------------------------------------------
        // navigasi
        // ------------------------------------------------------------------
        void TickNavigation()
        {
            if (IsOnsetNow() && !_onsetSeen) OnOnset();

            // Profil hide: begitu pemain benar-benar berada di dalam HideSpot,
            // berhenti dan tetap di sana selama durasi tetap.
            if (_mode == Mode.HideRun && TelemetryState.Hiding)
            {
                _mode = Mode.HideWait;
                _timer = hideSeconds;
                motor.SetExternalInput(Vector2.zero, false);
                return;
            }
            if (_mode == Mode.HideRun)
            {
                _timer += Time.deltaTime;
                if (_timer > 6f) BeginExit(); // closet tidak tercapai; jangan macet
            }

            if (_profile == "flee" && _mode == Mode.Flee)
            {
                _timer -= Time.deltaTime;
                if (_timer <= 0f) { BeginExit(); return; }
            }

            // Rute selesai → kembali ke rute utama (jangan berdiri di dalam zona
            // sampai timeout; itu membuat encounter "timeout" padahal pemain lolos).
            if ((_mode == Mode.Flee || _mode == Mode.Exit) && _goalIndex >= _goals.Count)
            {
                _mode = Mode.Travel;
                SyncPathIndex();
            }

            Vector3? goal = NextGoal();
            if (!goal.HasValue)
            {
                motor.SetExternalInput(Vector2.zero, false);
                return;
            }

            bool run = _mode == Mode.Flee;
            // Saat melarikan diri jangan pernah memperlambat: perlambatan di dekat
            // waypoint memberi ancaman waktu untuk mengejar (dan itu bukan bug desain,
            // melainkan artefak AutoPilot).
            Steer(goal.Value, run, _mode == Mode.Travel);
        }

        /// <summary>QA: buka menu jeda sekali per encounter setelah ONSET.</summary>
        void HandleQaPause()
        {
            if (SessionConfig.AutopilotPauseSeconds <= 0f) return;
            var pauseMenu = FindObjectOfType<PauseMenu>();
            if (pauseMenu == null) return;

            if (_qaPauseAt > 0f && !_qaPausedThisZone && Time.unscaledTime >= _qaPauseAt)
            {
                pauseMenu.Pause();
                _qaPausedThisZone = true;
                _qaPauseAt = -1f;
                _qaPauseUntil = Time.unscaledTime + SessionConfig.AutopilotPauseSeconds;
                return;
            }
            if (_qaPauseUntil > 0f && Time.unscaledTime >= _qaPauseUntil)
            {
                pauseMenu.Resume();
                _qaPauseUntil = -1f;
            }
        }

        bool IsOnsetNow()
        {
            if (_zone == null || _zone.threat == null) return false;
            float d = _zone.threat.Distance;
            bool usable = !float.IsNaN(d) && !float.IsInfinity(d);
            return _zone.threat.Visible || (usable && d <= TelemetrySettings.Active.onsetRadius);
        }

        Vector3? NextGoal()
        {
            for (int guard = 0; guard < 200; guard++)
            {
                if (_goalIndex < _goals.Count)
                {
                    Vector3 goal = _goals[_goalIndex];
                    float distance = Flat(goal - PlayerPosition).magnitude;
                    if (distance <= arriveDistance)
                    {
                        _goalIndex++;
                        continue;
                    }

                    // Jangan kembali ke waypoint yang sudah terlewati: kalau waypoint
                    // berikutnya lebih dekat, pindah ke sana.
                    if (_goalIndex + 1 < _goals.Count &&
                        Flat(_goals[_goalIndex + 1] - PlayerPosition).magnitude < distance)
                    {
                        _goalIndex++;
                        continue;
                    }
                    return goal;
                }

                if (_path == null || _path.Length == 0) return null;
                if (_pathIndex >= _path.Length) return null;

                Vector3 p = _path[_pathIndex];
                float pathDistance = Flat(p - PlayerPosition).magnitude;
                if (pathDistance <= arriveDistance)
                {
                    _pathIndex++;
                    continue;
                }
                if (_pathIndex + 1 < _path.Length &&
                    Flat(_path[_pathIndex + 1] - PlayerPosition).magnitude < pathDistance)
                {
                    _pathIndex++;
                    continue;
                }
                return p;
            }
            return null;
        }

        void Steer(Vector3 goal, bool run, bool allowSlowDown)
        {
            Vector3 to = Flat(goal - PlayerPosition);
            float distance = to.magnitude;
            if (distance < 0.001f)
            {
                motor.SetExternalInput(Vector2.zero, false);
                return;
            }

            // Berputar di tempat dulu bila arah belum sejalan. Ini menghilangkan
            // masalah "mengorbit waypoint" (radius putar > toleransi tiba) yang
            // membuat AutoPilot berputar-putar dan sesi QA tidak pernah maju.
            float targetYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float delta = Mathf.DeltaAngle(look.Yaw, targetYaw);
            float step = Mathf.Clamp(delta, -maxTurnRate * Time.deltaTime, maxTurnRate * Time.deltaTime);
            if (Mathf.Abs(step) > 0.01f) look.AddLook(step, 0f);

            if (Mathf.Abs(delta) > 30f)
            {
                motor.SetExternalInput(Vector2.zero, false);
                return;
            }

            // Deteksi tersangkut: kalau posisi tidak berubah selama 2,5 s, lewati goal.
            if (distance > 1.2f)
            {
                var rb = motor.GetComponent<Rigidbody>();
                if (rb != null && rb.velocity.magnitude < 0.12f) _stuckTimer += Time.deltaTime;
                else _stuckTimer = 0f;

                if (_stuckTimer > 2.5f)
                {
                    _stuckTimer = 0f;
                    Debug.LogWarning("[AutoPilot] tersangkut di " + PlayerPosition.ToString("F2") +
                                     " menuju " + goal.ToString("F2") + " (mode " + _mode + ")");
                    if (_goalIndex < _goals.Count) _goalIndex++;
                    else _pathIndex++;
                    return;
                }
            }

            float inputScale = 1f;
            if (allowSlowDown && distance < 4f) inputScale = Mathf.Clamp01(distance / 4f + 0.25f);

            motor.SetExternalInput(new Vector2(0f, inputScale), run && distance > 3f);
        }

        void FaceDirection(Vector3 dir)
        {
            if (dir.sqrMagnitude < 0.0001f) return;
            float targetYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float delta = Mathf.DeltaAngle(look.Yaw, targetYaw);
            float step = Mathf.Clamp(delta, -maxTurnRate * Time.deltaTime, maxTurnRate * Time.deltaTime);
            if (Mathf.Abs(step) > 0.01f) look.AddLook(step, 0f);
        }

        // ------------------------------------------------------------------
        // profil fight
        // ------------------------------------------------------------------
        void TickFight()
        {
            _timer -= Time.deltaTime;

            if (carrying != null && carrying.Charges == 0)
            {
                foreach (var item in FindObjectsOfType<DefenseItem>())
                {
                    if (item == null || !item.gameObject.activeInHierarchy) continue;
                    if (Flat(item.transform.position - PlayerPosition).magnitude < 2.2f &&
                        carrying.CanPickUp(item))
                    {
                        carrying.PickUp(item);
                        break;
                    }
                }
            }

            if (_zone == null || _zone.threat == null)
            {
                BeginExit();
                return;
            }

            Vector3 threatPos = _zone.threat.transform.position;
            float d = Flat(threatPos - PlayerPosition).magnitude;

            if (!_itemUsed && carrying != null && carrying.Charges > 0 && d < 6f)
            {
                carrying.UseItem();
                _itemUsed = true;
            }

            if (d < 2.4f)
            {
                FaceDirection(Flat(threatPos - PlayerPosition));
                motor.SetExternalInput(Vector2.zero, false);
                _attackTimer -= Time.deltaTime;
                if (_attackTimer <= 0f && _attackCount < 8)
                {
                    _attackTimer = 0.5f;
                    _attackCount++;
                    carrying?.Attack();
                }
            }
            else
            {
                Steer(threatPos, false, true);
            }

            if (_timer <= 0f) BeginExit();
        }

        // ------------------------------------------------------------------
        // aksesori
        // ------------------------------------------------------------------
        void SyncPathIndex()
        {
            if (_path == null || _path.Length == 0) return;
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < _path.Length; i++)
            {
                float d = Flat(_path[i] - PlayerPosition).magnitude;
                if (d < bestDistance) { bestDistance = d; best = i; }
            }
            _pathIndex = best;
        }

        void AddRange(Vector3[] points)
        {
            if (points == null) return;
            for (int i = 0; i < points.Length; i++) _goals.Add(points[i]);
        }

        Vector3[] OutRoute(EncounterZone zone)
        {
            if (zone == null) return new Vector3[0];
            if (!IsOrderB()) return zone.routeOut;
            if (zone.routeOutB != null && zone.routeOutB.Length > 0) return zone.routeOutB;
            return Reverse(zone.routeIn);
        }

        Vector3[] EscapeRoute(EncounterZone zone)
        {
            if (zone == null) return new Vector3[0];
            if (!IsOrderB()) return zone.routeEscape ?? new Vector3[0];
            if (zone.routeEscapeB != null && zone.routeEscapeB.Length > 0) return zone.routeEscapeB;
            return Reverse(zone.routeEscape);
        }

        static bool IsOrderB() => SessionConfig.OrderCondition == "B";

        static Vector3[] Reverse(Vector3[] source)
        {
            if (source == null) return new Vector3[0];
            var result = new Vector3[source.Length];
            for (int i = 0; i < source.Length; i++) result[i] = source[source.Length - 1 - i];
            return result;
        }

        static EncounterZone CurrentZone()
        {
            foreach (var zone in EncounterZone.All)
                if (zone != null && zone.Running) return zone;
            return null;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        void LogThrottled()
        {
            if (Time.unscaledTime - _lastLogAt < 5f) return;
            _lastLogAt = Time.unscaledTime;
            Debug.Log("[AutoPilot] mode=" + _mode +
                      " pos=" + PlayerPosition.ToString("F1") +
                      " goal=" + (_goalIndex < _goals.Count ? _goals[_goalIndex].ToString("F0") : "path") +
                      " pathIdx=" + _pathIndex +
                      " zone=" + (_zone != null ? _zone.encounterId : "-") +
                      " onset=" + _onsetSeen);
        }
    }
}
