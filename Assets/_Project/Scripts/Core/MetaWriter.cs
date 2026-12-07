using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace FfhfGame.Core
{
    /// <summary>
    /// Penulis meta.json lengkap sesuai kontrak §4.4.
    ///
    /// Kenapa ada di lapisan sesi, bukan di TelemetryLogger: logger bawaan hanya
    /// menulis `status`, `order`, `encounters_completed` dasar. Kontrak §4.4 juga
    /// mewajibkan `tutorial_completed`, `aborted`, `abort_reason`, dan `notes` —
    /// field yang hanya diketahui SessionFlow/LogSelfCheck. Semua nilai tetap
    /// memakai CultureInfo.InvariantCulture (desimal titik).
    /// </summary>
    public static class MetaWriter
    {
        public sealed class Meta
        {
            public string Sid = "P000-S01";
            public string Pid = "P000";
            public string Status = "open";
            public string Order = "A";
            public int SessionIndex = 1;
            public string GameVersion = "1.0.0";
            public string BuildHash = "dev";
            public string UnityVersion = "unknown";
            public string StartedUtc = "";
            public string EndedUtc = "";
            public double DurationS;
            public string Monitor = "1920x1080";
            public int FpsCap = 60;
            public float MouseSensitivity = 1f;
            public bool InvertY;
            public string Language = "id";
            public bool TutorialCompleted;
            public List<string> EncountersCompleted = new List<string>();
            public bool Aborted;
            public string AbortReason;
            public string Operator = "OP1";
            public string Notes = "";
        }

        public static string Write(Meta m, string path)
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder(1024);
            sb.Append("{\n");
            AppendStr(sb, "sid", m.Sid, true);
            AppendStr(sb, "pid", m.Pid, true);
            AppendStr(sb, "status", m.Status, true);
            AppendStr(sb, "order", m.Order, true);
            sb.Append("  \"session_index\": ").Append(m.SessionIndex.ToString(inv)).Append(",\n");
            AppendStr(sb, "game_version", m.GameVersion, true);
            AppendStr(sb, "build_hash", m.BuildHash, true);
            AppendStr(sb, "unity_version", m.UnityVersion, true);
            AppendStr(sb, "started_utc", m.StartedUtc, true);
            AppendStr(sb, "ended_utc", m.EndedUtc, true);
            sb.Append("  \"duration_s\": ").Append(m.DurationS.ToString("F1", inv)).Append(",\n");
            AppendStr(sb, "monitor", m.Monitor, true);
            sb.Append("  \"fps_cap\": ").Append(m.FpsCap.ToString(inv)).Append(",\n");
            sb.Append("  \"mouse_sensitivity\": ").Append(m.MouseSensitivity.ToString("F2", inv)).Append(",\n");
            sb.Append("  \"invert_y\": ").Append(m.InvertY ? "true" : "false").Append(",\n");
            AppendStr(sb, "language", m.Language, true);
            sb.Append("  \"tutorial_completed\": ").Append(m.TutorialCompleted ? "true" : "false").Append(",\n");
            sb.Append("  \"encounters_completed\": [");
            for (int i = 0; i < m.EncountersCompleted.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append('"').Append(Escape(m.EncountersCompleted[i])).Append('"');
            }
            sb.Append("],\n");
            sb.Append("  \"aborted\": ").Append(m.Aborted ? "true" : "false").Append(",\n");
            AppendStr(sb, "abort_reason", m.AbortReason, true);
            AppendStr(sb, "operator", m.Operator, true);
            AppendStr(sb, "notes", m.Notes, false);
            sb.Append("}\n");

            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
            return path;
        }

        static void AppendStr(StringBuilder sb, string key, string value, bool comma)
        {
            sb.Append("  \"").Append(key).Append("\": ");
            if (value == null) sb.Append("null");
            else sb.Append('"').Append(Escape(value)).Append('"');
            if (comma) sb.Append(',');
            sb.Append('\n');
        }

        static string Escape(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ").Replace("\r", " ");
        }

        /// <summary>Cari berkas meta milik sesi ini (stempel dibuat oleh TelemetryLogger).</summary>
        public static string FindMetaPath(string folder, string sid)
        {
            if (!Directory.Exists(folder)) return null;
            string[] files = Directory.GetFiles(folder, sid + "_meta_*.json");
            if (files.Length == 0) return null;
            Array.Sort(files, StringComparer.Ordinal);
            return files[files.Length - 1];
        }
    }
}
