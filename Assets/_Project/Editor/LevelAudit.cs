#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using FfhfGame.Encounters;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FfhfGame.EditorTools
{
    /// <summary>
    /// Audit geometri level: bukti angka untuk §2.2 (jarak sembunyi, koridor kabur)
    /// dan deteksi lubang lantai di sepanjang rute pemain.
    /// Dijalankan dari menu FFHF atau batch mode:
    ///   -executeMethod FfhfGame.EditorTools.LevelAudit.Run
    /// </summary>
    public static class LevelAudit
    {
        const string ScenePath = "Assets/_Project/Scenes/10_Level01.unity";

        public static void Run()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var flow = Object.FindObjectOfType<LevelFlow>();
            if (flow == null)
            {
                Debug.LogError("[Audit] LevelFlow tidak ditemukan");
                UnityEditor.EditorApplication.Exit(1);
                return;
            }

            var report = new StringBuilder();
            report.AppendLine("# Audit geometri 10_Level01");
            var holes = AuditFloor(flow.pathA, report);

            report.AppendLine("\n## Zona encounter");
            report.AppendLine("| eid | ancaman | x | z | jarak onset desain | jarak lemari terdekat | lubang lantai di rute |");
            report.AppendLine("| --- | --- | --- | --- | --- | --- | --- |");

            foreach (var zone in flow.zones)
            {
                if (zone == null) continue;
                float threatToCorner = float.NaN;
                if (zone.threat != null)
                {
                    var threatPos = zone.threat.transform.position;
                    // sudut dalam: titik rute kedua (masuk lorong melintang)
                    var corner = zone.routeIn != null && zone.routeIn.Length >= 2
                        ? zone.routeIn[zone.routeIn.Length - 1] : threatPos;
                    threatToCorner = Vector3.Distance(
                        new Vector3(threatPos.x, 0f, threatPos.z),
                        new Vector3(corner.x, 0f, corner.z));
                }

                float hideDistance = float.NaN;
                var spot = zone.NearestHideSpot(zone.threat != null ? zone.threat.transform.position : Vector3.zero);
                if (spot != null && zone.threat != null)
                    hideDistance = Vector3.Distance(
                        new Vector3(spot.transform.position.x, 0f, spot.transform.position.z),
                        new Vector3(zone.routeIn[^1].x, 0f, zone.routeIn[^1].z));

                report.AppendLine($"| {zone.encounterId} | {(zone.threat != null ? zone.threat.threatId : "-")} | " +
                                  $"{zone.transform.position.x:F1} | {zone.transform.position.z:F1} | " +
                                  $"{threatToCorner:F1} | {hideDistance:F1} | |");
            }

            report.AppendLine("\n## Lubang lantai");
            if (holes.Count == 0) report.AppendLine("Tidak ada lubang pada rute utama.");
            foreach (var hole in holes) report.AppendLine("- " + hole);

            string path = "docs/level-audit.md";
            System.IO.File.WriteAllText(path, report.ToString());
            Debug.Log("[Audit] laporan ditulis ke " + path);
            Debug.Log(report.ToString());
            UnityEditor.EditorApplication.Exit(0);
        }

        static List<string> AuditFloor(Vector3[] path, StringBuilder report)
        {
            var holes = new List<string>();
            if (path == null || path.Length < 2) return holes;

            int checkedPoints = 0;
            for (int i = 0; i < path.Length - 1; i++)
            {
                Vector3 a = path[i];
                Vector3 b = path[i + 1];
                float distance = Vector3.Distance(a, b);
                int steps = Mathf.CeilToInt(distance);
                for (int s = 0; s <= steps; s++)
                {
                    Vector3 p = Vector3.Lerp(a, b, (float)s / Mathf.Max(1, steps));
                    checkedPoints++;
                    var origin = new Vector3(p.x, 1.2f, p.z);
                    if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 3.5f,
                            ~0, QueryTriggerInteraction.Ignore))
                    {
                        holes.Add($"tidak ada lantai di ({p.x:F1}, {p.z:F1}) antara titik {i} dan {i + 1}");
                        continue;
                    }
                    // dinding samping (koridor harus selebar >= 2 m pada ketinggian 1 m)
                    bool left = Physics.Raycast(new Vector3(p.x, 1f, p.z), Vector3.left, 3.5f,
                        ~0, QueryTriggerInteraction.Ignore);
                    bool right = Physics.Raycast(new Vector3(p.x, 1f, p.z), Vector3.right, 3.5f,
                        ~0, QueryTriggerInteraction.Ignore);
                    if (!left || !right)
                        holes.Add($"koridor terbuka di ({p.x:F1}, {p.z:F1}): kiri={left} kanan={right}");
                }
            }
            report.AppendLine($"Titik diperiksa: {checkedPoints}");
            return holes;
        }
    }
}
#endif
