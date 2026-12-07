#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FfhfGame.EditorTools
{
    /// <summary>
    /// Penjalan sesi otomatis dari batch mode (QA):
    ///
    ///   Unity.exe -batchmode -projectPath &lt;proyek&gt;
    ///            -executeMethod FfhfGame.EditorTools.AutoRun.Level
    ///            -pid P001 -order A -autopilot flee -headless -quit-after-session
    ///
    /// Editor masuk Play Mode, menunggu sesi selesai (SessionFlow menulis
    /// session_done.txt lalu menghentikan Play Mode), lalu keluar dengan kode 0.
    /// JANGAN memakai -quit: editor harus tetap hidup selama sesi.
    /// </summary>
    public static class AutoRun
    {
        static bool _sawPlay;
        static double _startedAt;
        static System.DateTime _startedWallClock;
        static string _scenePath = "Assets/_Project/Scenes/10_Level01.unity";

        [MenuItem("FFHF/Run Autopilot Session (Level01)")]
        public static void Level()
        {
            StartPlay(_scenePath);
        }

        [MenuItem("FFHF/Run Autopilot Session (Tutorial)")]
        public static void Tutorial()
        {
            StartPlay("Assets/_Project/Scenes/02_Tutorial.unity");
        }

        /// <summary>Mulai dari Boot supaya alur sesi lengkap (identitas → menu → tutorial → level).</summary>
        [MenuItem("FFHF/Run Autopilot Session (Boot)")]
        public static void Boot()
        {
            StartPlay("Assets/_Project/Scenes/00_Boot.unity");
        }

        static void StartPlay(string scenePath)
        {
            _sawPlay = false;
            _startedAt = EditorApplication.timeSinceStartup;
            _startedWallClock = System.DateTime.UtcNow;
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
            Debug.Log("[AutoRun] masuk Play Mode: " + scenePath);
        }

        static void Tick()
        {
            // Keberhasilan sesi dinilai dari penanda yang ditulis SessionFlow, bukan
            // dari status Play Mode: di batch mode menghentikan Play Mode tidak selalu
            // langsung kembali ke editor.
            string marker = System.IO.Path.Combine(UnityEngine.Application.persistentDataPath, "session_done.txt");
            try
            {
                if (System.IO.File.Exists(marker))
                {
                    var written = System.IO.File.GetLastWriteTimeUtc(marker);
                    if (written >= _startedWallClock.AddSeconds(-2))
                    {
                        Debug.Log("[AutoRun] penanda sesi ditemukan: " + System.IO.File.ReadAllText(marker));
                        Finish(0);
                        return;
                    }
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[AutoRun] gagal membaca penanda: " + e.Message);
            }

            if (EditorApplication.isPlaying)
            {
                _sawPlay = true;
                if (EditorApplication.timeSinceStartup - _startedAt > 4 * 60 * 60)
                {
                    Debug.LogError("[AutoRun] batas waktu 4 jam terlampaui");
                    Finish(3);
                }
            }
        }

        static void Finish(int code)
        {
            EditorApplication.update -= Tick;
            EditorApplication.Exit(code);
        }
    }
}
#endif
