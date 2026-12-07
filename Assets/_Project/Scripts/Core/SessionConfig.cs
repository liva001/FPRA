using System;
using System.Globalization;
using FfhfTelemetry;
using UnityEngine;

namespace FfhfGame.Core
{
    /// <summary>
    /// Konfigurasi sesi: identitas partisipan, kondisi urutan, dan mode otomatis.
    ///
    /// Sumber (urutan prioritas):
    ///   1. argumen command line  (-pid P001 -order A -autopilot hide ...)
    ///   2. layar identitas di 00_Boot (menyimpan ke PlayerPrefs untuk kenyamanan operator)
    ///   3. nilai bawaan yang aman
    ///
    /// JANGAN menulis nama/NIM ke variabel apa pun di sini: hanya kode P001–P099.
    /// </summary>
    public static class SessionConfig
    {
        public const string DefaultPid = "P000";

        // ---- identitas sesi ----
        public static string ParticipantId = DefaultPid;
        public static string OrderCondition = "A";
        public static string SessionSuffix = "S01";
        public static int SessionIndex = 1;
        public static string OperatorId = "OP1";
        public static string GameVersion = "1.0.0";
        public static string BuildHash = "dev";
        public static float MouseSensitivity = 1f;
        public static bool InvertY = false;

        // ---- mode otomatis (QA) ----
        public static bool AutopilotEnabled = false;
        /// <summary>flee | hide | freeze | approach</summary>
        public static string AutopilotProfile = "flee";
        /// <summary>Filter encounter untuk AutoPilot; kosong = semua.</summary>
        public static string AutopilotEncounters = "";
        public static bool QuitAfterSession = false;
        public static bool SkipTutorial = false;
        /// <summary>Mulai dari zona encounter tertentu (debug; menghasilkan sesi tidak lengkap).</summary>
        public static string StartEncounter = "";
        public static bool Headless = false;
        public static bool Verbose = false;
        /// <summary>Durasi minimal satu sesi otomatis (detik) sebelum diakhiri.</summary>
        public static float AutoSessionSeconds = 0f;
        /// <summary>Percepatan waktu untuk uji cepat (hanya QA; sesi hasilnya bukan data utama).</summary>
        public static float TimeScale = 1f;
        /// <summary>QA: berapa detik AutoPilot menjeda setelah ONSET (0 = tidak menjeda).</summary>
        public static float AutopilotPauseSeconds = 0f;

        static bool _parsed;

        public static void Parse()
        {
            if (_parsed) return;
            _parsed = true;

            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                string Next() => i + 1 < args.Length ? args[i + 1] : null;

                switch (a)
                {
                    case "-pid":
                    case "--pid":
                        ParticipantId = Next() ?? ParticipantId; i++;
                        break;
                    case "-order":
                    case "--order":
                        OrderCondition = (Next() ?? "A").ToUpperInvariant(); i++;
                        break;
                    case "-sid-suffix":
                        SessionSuffix = Next() ?? SessionSuffix; i++;
                        break;
                    case "-operator":
                        OperatorId = Next() ?? OperatorId; i++;
                        break;
                    case "-build-hash":
                        BuildHash = Next() ?? BuildHash; i++;
                        break;
                    case "-autopilot":
                    case "--autopilot":
                        AutopilotEnabled = true;
                        AutopilotProfile = (Next() ?? "flee").ToLowerInvariant(); i++;
                        break;
                    case "-autopilot-encounters":
                    case "--autopilot-encounters":
                        AutopilotEncounters = Next() ?? ""; i++;
                        break;
                    case "-start-encounter":
                        StartEncounter = Next() ?? ""; i++;
                        break;
                    case "-quit-after-session":
                        QuitAfterSession = true;
                        break;
                    case "-skip-tutorial":
                        SkipTutorial = true;
                        break;
                    case "-headless":
                        Headless = true;
                        break;
                    case "-verbose":
                        Verbose = true;
                        break;
                    case "-session-seconds":
                        if (float.TryParse(Next(), NumberStyles.Float, CultureInfo.InvariantCulture, out float s))
                            AutoSessionSeconds = s;
                        i++;
                        break;
                    case "-timescale":
                        if (float.TryParse(Next(), NumberStyles.Float, CultureInfo.InvariantCulture, out float ts))
                            TimeScale = Mathf.Clamp(ts, 0.5f, 8f);
                        i++;
                        break;
                    case "-autopilot-pauses":
                        if (float.TryParse(Next(), NumberStyles.Float, CultureInfo.InvariantCulture, out float pz))
                            AutopilotPauseSeconds = Mathf.Clamp(pz, 0f, 60f);
                        i++;
                        break;
                }
            }

            // PlayerPrefs = nilai terakhir yang diketik operator (hanya kenyamanan).
            if (!HasCommandLinePid())
            {
                string stored = PlayerPrefs.GetString("ffhf.pid", "");
                if (!string.IsNullOrEmpty(stored)) ParticipantId = SanitizePid(stored);
                string storedOrder = PlayerPrefs.GetString("ffhf.order", "");
                if (!string.IsNullOrEmpty(storedOrder)) OrderCondition = storedOrder.ToUpperInvariant();
            }

            ParticipantId = SanitizePid(ParticipantId);
            if (OrderCondition != "B") OrderCondition = "A";
            SessionIndex = ParseSessionIndex(SessionSuffix);

            MouseSensitivity = PlayerPrefs.GetFloat("ffhf.sensitivity", 1f);
            InvertY = PlayerPrefs.GetInt("ffhf.invertY", 0) == 1;
        }

        static bool HasCommandLinePid()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-pid" || args[i] == "--pid") return true;
            return false;
        }

        /// <summary>Hanya menerima format P001…P099. Selain itu jatuh ke P000.</summary>
        public static string SanitizePid(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return DefaultPid;
            string s = raw.Trim().ToUpperInvariant();
            if (s.Length != 4) return DefaultPid;
            if (s[0] != 'P') return DefaultPid;
            for (int i = 1; i < 4; i++)
                if (s[i] < '0' || s[i] > '9') return DefaultPid;
            int n;
            if (!int.TryParse(s.Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out n))
                return DefaultPid;
            if (n < 1 || n > 99) return DefaultPid;
            return s;
        }

        static int ParseSessionIndex(string suffix)
        {
            if (!string.IsNullOrEmpty(suffix) && suffix[0] == 'S')
            {
                int n;
                if (int.TryParse(suffix.Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out n))
                    return Mathf.Max(1, n);
            }
            return 1;
        }

        public static string SessionId => ParticipantId + "-" + SessionSuffix;

        public static void RememberOperatorInput()
        {
            PlayerPrefs.SetString("ffhf.pid", ParticipantId);
            PlayerPrefs.SetString("ffhf.order", OrderCondition);
            PlayerPrefs.Save();
        }

        public static void PersistSensitivity(float value)
        {
            MouseSensitivity = Mathf.Clamp(value,
                TelemetrySettings.Active.mouseSensitivityMin,
                TelemetrySettings.Active.mouseSensitivityMax);
            PlayerPrefs.SetFloat("ffhf.sensitivity", MouseSensitivity);
            PlayerPrefs.Save();
        }

        public static void PersistInvertY(bool value)
        {
            InvertY = value;
            PlayerPrefs.SetInt("ffhf.invertY", value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
