using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using FfhfGame.Core;
using FfhfTelemetry;
using UnityEngine;

namespace FfhfGame.DebugTools
{
    /// <summary>
    /// Ringkasan mandiri di akhir sesi, ditulis ke `notes` meta.json (§7.6 butir 2):
    /// jumlah event, jumlah sampel, jumlah celah, dan FPS median.
    ///
    /// Dibaca dari berkas yang sudah ditulis (bukan dari memori) supaya angka yang
    /// dilaporkan adalah angka yang benar-benar ada di disk.
    /// </summary>
    public class LogSelfCheck : MonoBehaviour
    {
        public string BuildSummary()
        {
            var logger = TelemetryLogger.Instance;
            if (logger == null) return "";

            // pastikan baris terakhir sudah sampai ke disk
            logger.Flush();

            string folder = logger.SessionFolder;
            string sid = logger.SessionId;
            if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(sid)) return "";

            string eventsPath = Newest(folder, sid + "_events_*.jsonl");
            string samplesPath = Newest(folder, sid + "_samples_*.jsonl");

            int eventLines = CountLines(eventsPath);
            var sampleTimes = new List<double>();
            var fpsValues = new List<float>();
            ReadSamples(samplesPath, sampleTimes, fpsValues);

            CountGaps(samplesPath, out int gaps, out double maxGap);

            float medianFps = Median(fpsValues);
            var sb = new StringBuilder();
            sb.Append("selftest events=").Append(eventLines.ToString(CultureInfo.InvariantCulture));
            sb.Append(" samples=").Append(sampleTimes.Count.ToString(CultureInfo.InvariantCulture));
            sb.Append(" gaps=").Append(gaps.ToString(CultureInfo.InvariantCulture));
            sb.Append(" max_gap_ms=").Append(maxGap.ToString("F0", CultureInfo.InvariantCulture));
            sb.Append(" fps_med=").Append(medianFps.ToString("F1", CultureInfo.InvariantCulture));
            sb.Append(" pauses=").Append(PauseMenu.TotalPauses.ToString(CultureInfo.InvariantCulture));
            sb.Append(" pause_s=").Append(PauseMenu.TotalPausedSeconds.ToString("F1", CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        static string Newest(string folder, string pattern)
        {
            if (!Directory.Exists(folder)) return null;
            string[] files = Directory.GetFiles(folder, pattern);
            if (files.Length == 0) return null;
            System.Array.Sort(files, System.StringComparer.Ordinal);
            return files[files.Length - 1];
        }

        static int CountLines(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return 0;
            int n = 0;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var reader = new StreamReader(stream))
            {
                while (reader.ReadLine() != null) n++;
            }
            return n;
        }

        static void ReadSamples(string path, List<double> times, List<float> fps)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var reader = new StreamReader(stream))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.Length < 20) continue;
                    double t;
                    if (TryReadNumber(line, "\"t_ms\":", out t)) times.Add(t);
                    double f;
                    int idx = line.IndexOf("\"fps\":", System.StringComparison.Ordinal);
                    if (idx > 0 && TryReadNumber(line, "\"fps\":", out f)) fps.Add((float)f);
                }
            }
        }

        /// <summary>
        /// Celah dihitung PER `eid` seperti pipeline (`integrity._gap_stats`).
        /// Kalau dihitung pada seluruh berkas, jeda antar-encounter (memang tidak ada
        /// sampel) akan tampak sebagai celah 100 s dan angka di `notes` menyesatkan.
        /// </summary>
        static void CountGaps(string path, out int gaps, out double maxGapMs)
        {
            gaps = 0;
            maxGapMs = 0.0;
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;

            var perEncounter = new Dictionary<string, List<double>>();
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var reader = new StreamReader(stream))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    double t;
                    if (!TryReadNumber(line, "\"t_ms\":", out t)) continue;
                    string eid = ReadString(line, "\"eid\":");
                    if (string.IsNullOrEmpty(eid)) continue;
                    if (!perEncounter.TryGetValue(eid, out var list))
                    {
                        list = new List<double>();
                        perEncounter[eid] = list;
                    }
                    list.Add(t);
                }
            }

            foreach (var pair in perEncounter)
            {
                var list = pair.Value;
                list.Sort();
                for (int i = 1; i < list.Count; i++)
                {
                    double dt = list[i] - list[i - 1];
                    if (dt > 300.0)
                    {
                        gaps++;
                        if (dt > maxGapMs) maxGapMs = dt;
                    }
                }
            }
        }

        static string ReadString(string line, string key)
        {
            int i = line.IndexOf(key, System.StringComparison.Ordinal);
            if (i < 0) return null;
            i += key.Length;
            while (i < line.Length && line[i] == ' ') i++;
            if (i >= line.Length || line[i] != '"') return null;
            int end = line.IndexOf('"', i + 1);
            if (end < 0) return null;
            return line.Substring(i + 1, end - i - 1);
        }

        static bool TryReadNumber(string line, string key, out double value)
        {
            value = 0.0;
            int i = line.IndexOf(key, System.StringComparison.Ordinal);
            if (i < 0) return false;
            i += key.Length;
            int end = i;
            while (end < line.Length && (char.IsDigit(line[end]) || line[end] == '-' || line[end] == '.' ||
                                         line[end] == 'e' || line[end] == 'E' || line[end] == '+'))
                end++;
            string token = line.Substring(i, end - i);
            return double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        static float Median(List<float> values)
        {
            if (values.Count == 0) return 0f;
            values.Sort();
            return values[values.Count / 2];
        }
    }
}
