using UnityEngine;

namespace FfhfTelemetry
{
    /// <summary>
    /// Proksi keterampilan bermain: jumlah langkah tutorial yang selesai dan
    /// waktu totalnya (proposal §3.3). Tutorial sengaja TANPA ancaman, sehingga
    /// hasilnya mengukur penguasaan kontrol, bukan keberanian.
    ///
    /// Pemakaian dari skrip tutorial Anda:
    ///   tracker.Begin();        // saat tutorial dimulai
    ///   tracker.StepDone(1);    // setiap sub-tugas (gerak, lihat, ambil, sembunyi)
    ///   tracker.End();          // saat selesai
    /// </summary>
    public class TutorialTracker : MonoBehaviour
    {
        public string tutorialEncounterId = "TUT";
        public int totalSteps = 4;

        bool _running;
        int _lastStep;
        double _startMs;

        public void Begin()
        {
            if (_running) return;
            _running = true;
            _lastStep = 0;

            var log = TelemetryLogger.Instance;
            _startMs = log != null ? log.NowMs : 0.0;

            TelemetryState.CurrentEncounter = tutorialEncounterId;
            Telemetry.Event("TUTORIAL_START", tutorialEncounterId);
        }

        public void StepDone(int stepIndex)
        {
            if (!_running) return;
            if (stepIndex <= _lastStep) return;
            _lastStep = stepIndex;

            var log = TelemetryLogger.Instance;
            double tStep = log != null ? log.NowMs - _startMs : 0.0;

            Telemetry.Event("TUTORIAL_STEP", tutorialEncounterId,
                new JD().I("step", stepIndex).N("t_step_ms", tStep));
        }

        public void End()
        {
            if (!_running) return;
            _running = false;

            var log = TelemetryLogger.Instance;
            double dur = log != null ? (log.NowMs - _startMs) / 1000.0 : 0.0;

            Telemetry.Event("TUTORIAL_END", tutorialEncounterId, new JD().N("dur_s", dur));
            TelemetryState.TutorialDone = _lastStep >= totalSteps;
            TelemetryState.CurrentEncounter = null;
        }
    }
}
