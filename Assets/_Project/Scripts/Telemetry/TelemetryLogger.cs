using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace FfhfTelemetry
{
    /// <summary>
    /// Penulis log telemetri satu sesi (kontrak: docs/01_kontrak_data.md).
    ///
    /// Aturan yang tidak boleh dilanggar:
    ///  - append-only JSONL, satu objek per baris;
    ///  - waktu = Time.realtimeSinceStartupAsDouble (monotonik), bukan Time.time;
    ///  - Flush() berkala supaya sesi yang crash tetap menghasilkan data terbaca;
    ///  - tidak pernah menimpa berkas sesi lain.
    ///
    /// Pemasangan: satu GameObject kosong bernama "Telemetry" di scene pertama,
    /// tambahkan komponen ini, isi Participant Id sebelum bermain.
    /// </summary>
    public class TelemetryLogger : MonoBehaviour
    {
        public static TelemetryLogger Instance { get; private set; }

        [Header("Identitas sesi (WAJIB diisi sebelum sesi)")]
        [Tooltip("Kode anonim partisipan, mis. P007. Jangan pernah nama/NIM.")]
        public string participantId = "P000";
        public string sessionSuffix = "S01";
        [Tooltip("Kondisi urutan encounter: A atau B")]
        public string orderCondition = "A";
        public string gameVersion = "1.0.0";
        [Tooltip("Hash commit git dari build ini (7 karakter). Dicatat di meta untuk artefak.")]
        public string buildHash = "dev";
        public string operatorId = "OP1";

        [Header("Pengaturan logging")]
        [Tooltip("Simpan log di persistentDataPath (disarankan untuk build Windows).")]
        public bool usePersistentDataPath = true;
        [Tooltip("Flush setiap N baris (0 = flush tiap baris, paling aman namun lebih lambat).")]
        public int flushEvery = 20;
        public float fpsCap = 60f;
        public float mouseSensitivity = 1.0f;
        public bool invertY = false;

        public string SessionId { get; private set; }
        public string SessionFolder { get; private set; }
        public string BuildHashValue { get; private set; }

        StreamWriter _events;
        StreamWriter _samples;
        int _seq;
        int _pending;
        double _startRealtime;
        double _startUtcSeconds;
        readonly StringBuilder _sb = new StringBuilder(512);

        /// <summary>Milidetik sejak SESSION_START (monotonik).</summary>
        public double NowMs => (Time.realtimeSinceStartupAsDouble - _startRealtime) * 1000.0;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            SessionId = participantId + "-" + sessionSuffix;

            // Proyek skripsi: tandai hash build secara manual (commit git singkat)
            // supaya bisa dibuktikan semua data berasal dari versi game yang sama.
            BuildHashValue = string.IsNullOrEmpty(buildHash) ? "dev" : buildHash;

            string root = usePersistentDataPath ? Application.persistentDataPath : Application.dataPath;
            SessionFolder = Path.Combine(root, "Logs");
            Directory.CreateDirectory(SessionFolder);

            _stamp = DateTime.Now.ToString("yyyyMMddTHHmmss", CultureInfo.InvariantCulture);
            string stamp = _stamp;
            string evPath = Path.Combine(SessionFolder, SessionId + "_events_" + stamp + ".jsonl");
            string smPath = Path.Combine(SessionFolder, SessionId + "_samples_" + stamp + ".jsonl");
            string metaPath = Path.Combine(SessionFolder, SessionId + "_meta_" + stamp + ".json");

            _events = new StreamWriter(new FileStream(evPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read), new UTF8Encoding(false));
            _events.NewLine = "\n";
            _samples = new StreamWriter(new FileStream(smPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read), new UTF8Encoding(false));
            _samples.NewLine = "\n";

            _startRealtime = Time.realtimeSinceStartupAsDouble;
            _startUtcSeconds = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;

            WriteMeta(metaPath, "open", false);
            Event("SESSION_START");

            Debug.Log("[Telemetry] sesi " + SessionId + " -> " + SessionFolder);
        }

        void Update()
        {
            // flush terjadwal: jaring pengaman untuk sesi yang ditutup paksa
            if (flushEvery > 0 && _pending >= flushEvery)
            {
                Flush();
            }
        }

        void OnApplicationQuit()
        {
            Close("quit");
        }

        void OnApplicationPause(bool paused)
        {
            Event(paused ? "PAUSE" : "RESUME");
            Flush();
        }

        /// <summary>Catat satu peristiwa diskret.</summary>
        public void Event(string type, string eid = null, JD payload = null)
        {
            if (_events == null) return;
            _seq++;
            _sb.Clear();
            _sb.Append("{\"seq\":").Append(_seq)
               .Append(",\"t_ms\":").Append(((long)NowMs).ToString(CultureInfo.InvariantCulture))
               .Append(",\"e\":\"").Append(type).Append('"')
               .Append(",\"eid\":");
            if (string.IsNullOrEmpty(eid)) _sb.Append("null");
            else _sb.Append('"').Append(eid).Append('"');
            _sb.Append(",\"d\":").Append(payload == null ? "{}" : payload.ToString()).Append('}');
            _events.WriteLine(_sb.ToString());
            _pending++;
        }

        /// <summary>Catat satu sampel 10 Hz. Dipanggil oleh TelemetrySampler.</summary>
        public void Sample(
            string eid, float x, float y, float z, float yaw, float pitch,
            float move, float rot, string threatId, float threatDist, int threatVisible,
            string threatState, int hiding, float fps)
        {
            if (_samples == null) return;
            var inv = CultureInfo.InvariantCulture;
            _sb.Clear();
            _sb.Append("{\"t_ms\":").Append(((long)NowMs).ToString(inv))
               .Append(",\"eid\":");
            if (string.IsNullOrEmpty(eid)) _sb.Append("null"); else _sb.Append('"').Append(eid).Append('"');
            _sb.Append(",\"x\":").Append(x.ToString("F3", inv))
               .Append(",\"y\":").Append(y.ToString("F3", inv))
               .Append(",\"z\":").Append(z.ToString("F3", inv))
               .Append(",\"yaw\":").Append(Mathf.Repeat(yaw, 360f).ToString("F2", inv))
               .Append(",\"pitch\":").Append(pitch.ToString("F2", inv))
               .Append(",\"move\":").Append(move.ToString("F3", inv))
               .Append(",\"rot\":").Append(rot.ToString("F2", inv))
               .Append(",\"thr_id\":");
            if (string.IsNullOrEmpty(threatId)) _sb.Append("null"); else _sb.Append('"').Append(threatId).Append('"');
            _sb.Append(",\"thr_dist\":");
            if (float.IsNaN(threatDist) || float.IsInfinity(threatDist)) _sb.Append("null");
            else _sb.Append(threatDist.ToString("F3", inv));
            _sb.Append(",\"thr_vis\":").Append(threatVisible)
               .Append(",\"thr_state\":");
            if (string.IsNullOrEmpty(threatState)) _sb.Append("null"); else _sb.Append('"').Append(threatState).Append('"');
            _sb.Append(",\"hiding\":").Append(hiding)
               .Append(",\"fps\":").Append(fps.ToString("F1", inv))
               .Append('}');
            _samples.WriteLine(_sb.ToString());
            _pending++;
        }

        public void Flush()
        {
            _events?.Flush();
            _samples?.Flush();
            _pending = 0;
        }

        /// <summary>Tutup sesi dengan rapi (tulis SESSION_END lalu status meta).</summary>
        public void Close(string reason)
        {
            if (_events == null) return;
            Event("SESSION_END", null, new JD().S("reason", reason));
            Flush();
            _events.Dispose(); _events = null;
            _samples.Dispose(); _samples = null;

            string metaPath = Path.Combine(SessionFolder, SessionId + "_meta_" + _stamp + ".json");
            WriteMeta(metaPath, "closed", true);
        }

        string _stamp;

        void WriteMeta(string path, string status, bool closed)
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.Append("{\n");
            sb.Append("  \"sid\": \"").Append(SessionId).Append("\",\n");
            sb.Append("  \"pid\": \"").Append(participantId).Append("\",\n");
            sb.Append("  \"status\": \"").Append(status).Append("\",\n");
            sb.Append("  \"order\": \"").Append(orderCondition).Append("\",\n");
            sb.Append("  \"session_index\": 1,\n");
            sb.Append("  \"game_version\": \"").Append(gameVersion).Append("\",\n");
            sb.Append("  \"build_hash\": \"").Append(BuildHashValue).Append("\",\n");
            sb.Append("  \"unity_version\": \"").Append(Application.unityVersion).Append("\",\n");
            sb.Append("  \"started_utc\": \"").Append(DateTimeOffset.FromUnixTimeMilliseconds((long)(_startUtcSeconds * 1000)).UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", inv)).Append("\",\n");
            if (closed)
            {
                sb.Append("  \"ended_utc\": \"").Append(DateTimeOffset.UtcNow.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", inv)).Append("\",\n");
                sb.Append("  \"duration_s\": ").Append(((long)NowMs / 1000.0).ToString("F1", inv)).Append(",\n");
            }
            sb.Append("  \"monitor\": \"").Append(Screen.width).Append('x').Append(Screen.height).Append("\",\n");
            sb.Append("  \"fps_cap\": ").Append(fpsCap.ToString("F0", inv)).Append(",\n");
            sb.Append("  \"mouse_sensitivity\": ").Append(mouseSensitivity.ToString("F2", inv)).Append(",\n");
            sb.Append("  \"invert_y\": ").Append(invertY ? "true" : "false").Append(",\n");
            sb.Append("  \"language\": \"id\",\n");
            sb.Append("  \"operator\": \"").Append(operatorId).Append("\",\n");
            sb.Append("  \"encounters_completed\": [");
            if (TelemetryState.CompletedEncounters.Count > 0)
            {
                for (int i = 0; i < TelemetryState.CompletedEncounters.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    sb.Append('"').Append(TelemetryState.CompletedEncounters[i]).Append('"');
                }
            }
            sb.Append("],\n");
            sb.Append("  \"notes\": \"\"\n");
            sb.Append("}\n");
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }
    }

    /// <summary>Status sesi yang dibaca komponen lain (encounter aktif, ancaman, bersembunyi).</summary>
    public static class TelemetryState
    {
        public static string CurrentEncounter = null;
        public static string CurrentThreatId = null;
        public static float CurrentThreatDistance = float.NaN;
        public static int CurrentThreatVisible = 0;
        public static string CurrentThreatState = null;
        public static bool Hiding = false;
        /// <summary>
        /// True selama menu jeda terbuka. Dipakai sampler untuk menulis move/rot = 0
        /// (pemain tidak sedang berperilaku) dan EncounterZone untuk tidak menghitung
        /// timeout encounter selama jeda.
        /// </summary>
        public static bool Paused = false;
        public static bool TutorialDone = false;
        public static readonly System.Collections.Generic.List<string> CompletedEncounters = new System.Collections.Generic.List<string>();

        public static void Reset()
        {
            CurrentEncounter = null;
            CurrentThreatId = null;
            CurrentThreatDistance = float.NaN;
            CurrentThreatVisible = 0;
            CurrentThreatState = null;
            Hiding = false;
            Paused = false;
            CompletedEncounters.Clear();
        }
    }

    /// <summary>Pembangun objek JSON kecil untuk payload event.</summary>
    public sealed class JD
    {
        readonly StringBuilder _sb = new StringBuilder("{");
        bool _first = true;

        void Sep() { if (!_first) _sb.Append(','); _first = false; }

        public JD S(string key, string value)
        {
            Sep();
            _sb.Append('"').Append(key).Append("\":\"");
            if (value != null) _sb.Append(value.Replace("\\", "\\\\").Replace("\"", "\\\""));
            _sb.Append('"');
            return this;
        }

        public JD N(string key, double value)
        {
            Sep();
            _sb.Append('"').Append(key).Append("\":")
               .Append(value.ToString("R", CultureInfo.InvariantCulture));
            return this;
        }

        public JD I(string key, int value) => N(key, value);

        public JD B(string key, bool value)
        {
            Sep();
            _sb.Append('"').Append(key).Append("\":").Append(value ? "true" : "false");
            return this;
        }

        /// <summary>Sisipkan JSON yang sudah jadi (mis. array).</summary>
        public JD Raw(string key, string json)
        {
            Sep();
            _sb.Append('"').Append(key).Append("\":").Append(json);
            return this;
        }

        public override string ToString() => _sb.ToString() + "}";
    }

    /// <summary>Pintasan pemanggilan event supaya call-site tetap pendek.</summary>
    public static class Telemetry
    {
        public static void Event(string type, string eid = null, JD payload = null)
        {
            TelemetryLogger.Instance?.Event(type, eid, payload);
        }
    }
}
