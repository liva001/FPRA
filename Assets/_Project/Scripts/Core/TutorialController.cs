using FfhfGame.Player;
using FfhfGame.UI;
using FfhfTelemetry;
using UnityEngine;
using UnityEngine.UI;

namespace FfhfGame.Core
{
    /// <summary>
    /// Tutorial 02_Tutorial: 4 sub-tugas tanpa ancaman (gerak, lihat, ambil item,
    /// sembunyi) → proksi keterampilan bermain. Tidak ada ancaman sama sekali di sini
    /// supaya yang terukur adalah penguasaan kontrol, bukan keberanian.
    /// </summary>
    public class TutorialController : MonoBehaviour
    {
        [Header("Referensi")]
        public TutorialTracker tracker;
        public Transform exitGate;
        public DefenseItem practiceItem;
        public float autoTimeLimit = 600f;

        [Header("Syarat langkah")]
        public float moveDistance = 8f;
        public float lookDegrees = 150f;

        Transform _player;
        PlayerMotor _motor;
        PlayerLook _look;
        CarryingItem _carrying;

        Text _stageLabel;
        Text _progressLabel;

        Vector3 _lastPos;
        float _lastYaw;
        float _traveled;
        float _yawAccum;
        float _elapsed;
        int _step;
        bool _finished;
        bool _autopilot;
        float _lastStepAt = -10f;

        void Start()
        {
            _player = GameObject.FindWithTag("Player") != null
                ? GameObject.FindWithTag("Player").transform : null;
            if (_player != null)
            {
                _motor = _player.GetComponent<PlayerMotor>();
                _look = _player.GetComponentInChildren<PlayerLook>(true);
                _carrying = _player.GetComponent<CarryingItem>();
            }

            if (tracker == null) tracker = FindObjectOfType<TutorialTracker>();
            if (tracker != null) tracker.Begin();

            if (_player != null)
            {
                _lastPos = _player.position;
                _lastYaw = _look != null ? _look.Yaw : 0f;
            }

            BuildUi();

            _autopilot = SessionConfig.AutopilotEnabled;
            Debug.Log("[Tutorial] item=" + (practiceItem != null) + " carrying=" + (_carrying != null) +
                      " player=" + (_player != null) + " look=" + (_look != null) +
                      " gate=" + (exitGate != null));
            if (_autopilot)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = false;
                if (_look != null) _look.allowMouseInput = false;
            }
        }

        void BuildUi()
        {
            var canvas = UiKit.EnsureCanvas("Canvas_Tutorial", 5);
            var root = canvas.transform;

            UiKit.Label(root, "Title", "PEMBAYANGAN", 40, TextAnchor.MiddleCenter,
                new Color(0.90f, 0.92f, 0.95f), new Vector2(900f, 70f), new Vector2(0f, 400f));

            _stageLabel = UiKit.Label(root, "Stage",
                "1/4  Berjalan ke depan (W A S D)",
                26, TextAnchor.MiddleCenter, new Color(0.92f, 0.90f, 0.80f),
                new Vector2(1200f, 50f), new Vector2(0f, 330f));

            _progressLabel = UiKit.Label(root, "Progress", "", 20, TextAnchor.MiddleCenter,
                new Color(0.60f, 0.64f, 0.70f), new Vector2(1200f, 40f), new Vector2(0f, 285f));

            UiKit.Label(root, "Help",
                "W A S D gerak  •  Mouse lihat  •  E interaksi  •  Shift lari\n" +
                "Tidak ada ancaman di pembayangan. Selesaikan empat langkah lalu keluar.",
                17, TextAnchor.MiddleCenter, new Color(0.50f, 0.54f, 0.60f),
                new Vector2(1100f, 70f), new Vector2(0f, -380f));
        }

        void Update()
        {
            if (_finished) return;
            _elapsed += Time.deltaTime;

            TrackMovement();
            TrackLook();

            // Satu langkah per waktu, dengan jeda minimum 0,3 s antar-langkah.
            // Tanpa jeda ini, langkah 1 dan 2 bisa selesai pada frame yang sama dan
            // dua TUTORIAL_STEP tercatat < 50 ms sehingga dibaca pipeline sebagai
            // duplikasi event (dan sesi ditandai tidak valid).
            if (Time.unscaledTime - _lastStepAt > 0.3f)
            {
                if (_step < 1 && _traveled >= moveDistance) StepDone(1);
                else if (_step >= 1 && _step < 2 && _yawAccum >= lookDegrees) StepDone(2);
                else if (_step >= 2 && _step < 3 && _carrying != null && _carrying.Charges > 0) StepDone(3);
                else if (_step >= 3 && _step < 4 && TelemetryState.Hiding) StepDone(4);
            }

            if (_autopilot) DriveAutopilot();

            bool atExit = exitGate != null && _player != null &&
                          Vector3.Distance(Flat(_player.position), Flat(exitGate.position)) < 2.5f;

            if ((atExit && _step >= 4) || _elapsed >= autoTimeLimit)
                Finish();
        }

        void TrackMovement()
        {
            if (_player == null) return;
            Vector3 p = Flat(_player.position);
            Vector3 d = p - Flat(_lastPos);
            _traveled += d.magnitude;
            _lastPos = _player.position;
        }

        void TrackLook()
        {
            if (_look == null) return;
            float delta = Mathf.Abs(Mathf.DeltaAngle(_lastYaw, _look.Yaw));
            _yawAccum += delta;
            _lastYaw = _look.Yaw;
        }

        void StepDone(int step)
        {
            _step = step;
            _lastStepAt = Time.unscaledTime;
            if (tracker != null) tracker.StepDone(step);
            UpdateUi();
        }

        void UpdateUi()
        {
            if (_stageLabel == null) return;
            switch (Mathf.Clamp(_step + 1, 1, 4))
            {
                case 1: _stageLabel.text = "1/4  Berjalan ke depan (W A S D)"; break;
                case 2: _stageLabel.text = "2/4  Menoleh: putar pandangan (Mouse)"; break;
                case 3: _stageLabel.text = "3/4  Ambil item latihan (E)"; break;
                case 4: _stageLabel.text = "4/4  Masuk ke lemari sampai tertutup, lalu keluar"; break;
            }
            if (_progressLabel != null)
                _progressLabel.text = "Langkah selesai: " + _step + "/4" +
                    "   •   jarak " + _traveled.ToString("F0") + " m" +
                    "   •   putaran " + _yawAccum.ToString("F0") + "°";
        }

        void Finish()
        {
            if (_finished) return;
            _finished = true;
            if (tracker != null) tracker.End();
            if (_motor != null) _motor.SetExternalInput(Vector2.zero, false);
            if (SessionFlow.Instance != null)
                SessionFlow.Instance.NotifyTutorialCompleted();
        }

        // ------------------------------------------------------------------
        // driver QA
        // ------------------------------------------------------------------
        void DriveAutopilot()
        {
            if (_player == null || _motor == null) return;

            if (practiceItem != null && _carrying != null && _carrying.Charges == 0)
            {
                float d = Vector3.Distance(Flat(_player.position), Flat(practiceItem.transform.position));
                if (d < 1.8f)
                {
                    _carrying.PickUp(practiceItem);
                    StepDone(Mathf.Max(_step, 3));
                }
            }

            // Menoleh sedikit sambil berjalan supaya syarat "lihat" terpenuhi.
            if (_look != null && _traveled > 4f && _traveled < 14f)
                _look.AddLook(45f * Time.deltaTime, 0f);

            // Menoleh terus sampai syarat "lihat" terpenuhi (koridor lurus, aman).
            if (_look != null && _step < 2)
            {
                _look.AddLook(85f * Time.deltaTime, 0f);
                _motor.SetExternalInput(new Vector2(0f, 1f), false);
                return;
            }

            // Sebelum langkah 3 selesai, tuju item latihan (bukan pintu keluar):
            // pemain harus benar-benar mendekat supaya ambil item tidak bergantung
            // pada kebetulan posisi.
            Vector3 target = exitGate != null ? Flat(exitGate.position) : new Vector3(0f, 0f, 38f);
            if (_step < 3 && practiceItem != null)
                target = Flat(practiceItem.transform.position);

            Vector3 to = target - Flat(_player.position);
            if (to.sqrMagnitude > 0.01f)
            {
                float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                float delta = Mathf.DeltaAngle(_look != null ? _look.Yaw : 0f, yaw);
                if (_look != null)
                    _look.AddLook(Mathf.Clamp(delta, -180f * Time.deltaTime, 180f * Time.deltaTime), 0f);
            }

            _motor.SetExternalInput(new Vector2(0f, 1f), false);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
