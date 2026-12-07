using System;
using UnityEngine;

namespace FfhfTelemetry
{
    /// <summary>
    /// Pengambil sampel 10 Hz (kontrak: docs/01_kontrak_data.md §4).
    ///
    /// `rot` dihitung dari PERUBAHAN rotasi kamera, bukan dari input mentah.
    /// Alasannya: cara ini bekerja dengan input system apa pun (lama maupun baru)
    /// dan mengukur hal yang sebenarnya dipakai pipeline, yaitu laju pandang
    /// (derajat/detik). `move` memakai input mentah bila tersedia, dan jatuh ke
    /// kecepatan gerak bila tidak — beri tahu di naskah mana yang dipakai.
    ///
    /// Pemasangan: taruh di GameObject pemain, isi Player + Camera Transform.
    /// </summary>
    public class TelemetrySampler : MonoBehaviour
    {
        [Header("Referensi")]
        public Transform player;
        public Transform cameraTransform;

        [Header("Sampling")]
        [Tooltip("Interval sampel (detik). 0.1 = 10 Hz sesuai proposal.")]
        public float interval = 0.1f;

        [Header("Input")]
        [Tooltip("Pakai Input.GetAxisRaw('Horizontal'/'Vertical') bila Input Manager lama aktif.")]
        public bool useLegacyInputAxis = true;
        [Tooltip("Kecepatan acuan untuk menormalkan move saat fallback memakai kecepatan (m/s).")]
        public float referenceSpeed = 3.0f;

        [Header("FPS")]
        public float fpsUpdateWindow = 1.0f;

        double _nextMs;
        double _lastSampleMs;
        Vector3 _lastPos;
        float _lastYaw;
        float _lastPitch;
        string _lastEncounter;
        float _fpsAcc;
        int _fpsCount;
        float _fps = 60f;
        bool _ready;

        void Start()
        {
            if (player == null) player = transform;
            var cam = cameraTransform != null ? cameraTransform : (Camera.main != null ? Camera.main.transform : null);
            cameraTransform = cam;

            _lastPos = player.position;
            _lastYaw = cam != null ? cam.eulerAngles.y : 0f;
            _lastPitch = NormalizePitch(cam != null ? cam.eulerAngles.x : 0f);
            _fps = 1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime);
            _ready = true;

            if (TelemetryLogger.Instance != null)
            {
                _nextMs = TelemetryLogger.Instance.NowMs + interval * 1000.0;
                _lastSampleMs = TelemetryLogger.Instance.NowMs;
            }
        }

        void Update()
        {
            var log = TelemetryLogger.Instance;
            if (!_ready || log == null) return;

            // pengukur FPS (dipakai pemeriksaan integritas)
            _fpsAcc += Time.unscaledDeltaTime;
            _fpsCount++;
            if (_fpsAcc >= fpsUpdateWindow)
            {
                _fps = _fpsCount / _fpsAcc;
                _fpsAcc = 0f;
                _fpsCount = 0;
            }

            double now = log.NowMs;
            string eid = TelemetryState.CurrentEncounter;

            // Di luar encounter tidak ada sampel (kontrak §4), tetapi baseline
            // posisi/rotasi tetap diperbarui supaya sampel pertama tidak melonjak.
            if (string.IsNullOrEmpty(eid))
            {
                CaptureBaseline(now);
                _nextMs = now + interval * 1000.0;
                return;
            }

            if (eid != _lastEncounter)
            {
                // encounter baru: mulai dari baseline segar
                _lastEncounter = eid;
                CaptureBaseline(now);
                _nextMs = now + interval * 1000.0;
                return;
            }

            if (now < _nextMs) return;

            // jangan menyusul banyak sampel sekaligus bila frame tersendat
            _nextMs += interval * 1000.0;
            if (_nextMs < now) _nextMs = now + interval * 1000.0;

            Emit(log, now);
            CaptureBaseline(now);
        }

        void Emit(TelemetryLogger log, double now)
        {
            double dtMs = now - _lastSampleMs;
            float dt = Mathf.Max(0.001f, (float)(dtMs / 1000.0));

            Vector3 pos = player.position;
            Vector3 delta = pos - _lastPos;
            delta.y = 0f;
            float speed = delta.magnitude / dt;

            float move = 0f;
#if ENABLE_LEGACY_INPUT_MANAGER
            if (useLegacyInputAxis)
            {
                float h = Input.GetAxisRaw("Horizontal");
                float v = Input.GetAxisRaw("Vertical");
                move = Mathf.Clamp01(new Vector2(h, v).magnitude);
            }
#endif
            if (move <= 0.001f)
            {
                // fallback: energikah gerakan sebenarnya?
                move = Mathf.Clamp01(speed / Mathf.Max(0.001f, referenceSpeed));
            }

            float yaw = 0f, pitch = 0f, rot = 0f;
            if (cameraTransform != null)
            {
                yaw = cameraTransform.eulerAngles.y;
                pitch = NormalizePitch(cameraTransform.eulerAngles.x);
                float dyaw = Mathf.DeltaAngle(_lastYaw, yaw);
                float dpitch = pitch - _lastPitch;
                rot = Mathf.Sqrt(dyaw * dyaw + dpitch * dpitch) / dt;
            }

            // Selama menu jeda terbuka pemain tidak berperilaku: gerak dan pandang
            // ditulis 0 supaya jeda tidak terbaca sebagai freeze. Durasi jeda tetap
            // terekam lewat event PAUSE/RESUME (lihat docs/02_kamus_fitur.md §jeda).
            if (TelemetryState.Paused)
            {
                move = 0f;
                rot = 0f;
            }

            log.Sample(
                TelemetryState.CurrentEncounter,
                pos.x, pos.y, pos.z, yaw, pitch,
                move, rot,
                TelemetryState.CurrentThreatId,
                TelemetryState.CurrentThreatDistance,
                TelemetryState.CurrentThreatVisible,
                TelemetryState.CurrentThreatState,
                TelemetryState.Hiding ? 1 : 0,
                _fps);
        }

        void CaptureBaseline(double now)
        {
            _lastPos = player.position;
            if (cameraTransform != null)
            {
                _lastYaw = cameraTransform.eulerAngles.y;
                _lastPitch = NormalizePitch(cameraTransform.eulerAngles.x);
            }
            _lastSampleMs = now;
        }

        static float NormalizePitch(float x)
        {
            if (x > 180f) x -= 360f;
            return x;
        }
    }
}
