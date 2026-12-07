#if UNITY_EDITOR
using System.Collections.Generic;
using FfhfGame.Encounters;
using FfhfGame.Threat;
using FfhfTelemetry;
using UnityEngine;

namespace FfhfGame.EditorTools
{
    /// <summary>
    /// Generator level greybox (kubus primitif, tanpa aset berbayar).
    ///
    /// Bentuk tiap encounter adalah salib ("+"):
    ///   kaki selatan (masuk) → lorong melintang (ancaman) → kaki utara (keluar)
    /// Bentuk ini simetris terhadap rotasi 180°, sehingga kondisi urutan A dan B
    /// melewati encounter yang sama dari arah berlawanan dengan jarak onset sama.
    ///
    /// Sudut dalam lorong melintang yang menyembunyikan ancaman sampai jarak onset
    /// yang dirancang: E1 radius 11 m, E2 visible 23 m, E3 visible 16 m,
    /// E4 radius 12 m, E5 visible 22 m, E6 visible 21 m.
    /// </summary>
    public static class LevelGenerator
    {
        public class Mats
        {
            public Material wall;
            public Material floor;
            public Material ceiling;
            public Material threat;
            public Material item;
            public Material dark;
        }

        public class LevelData
        {
            public Vector3[] path = new Vector3[0];
            public Transform spawnA;
            public Transform spawnB;
            public LevelFinishTrigger finishA;   // aktif saat order A (selatan → utara)
            public LevelFinishTrigger finishB;   // aktif saat order B (utara → selatan)
            public EncounterZone[] zones = new EncounterZone[0];
            public float finishZNorth = 0f;
            public float finishZSouth = 0f;
        }

        public class TutorialData
        {
            public Transform exitGate;
            public DefenseItem item;
            public HideSpot hideSpot;
        }

        // L = panjang lorong melintang; ancaman di tengahnya.
        static readonly int[] CrossLength = { 28, 54, 31, 26, 51, 49 };
        static readonly float[] OnsetDistance = { 11f, 23f, 16f, 12f, 22f, 21f };
        static readonly string[] ThreatIds = { "T1", "T2", "T3", "T4", "T5", "T6" };
        static readonly bool[] HasItem = { false, false, true, false, true, true };
        static readonly float[] ScareOffset = { 7f, 9f, 6f, 8f, 7f, 8f };

        const float Height = 3.6f;
        const float Width = 4f;
        const float LegLength = 18f;
        const float CrossDepth = 8f;
        const float ConnectorLength = 200f;

        static Mats M;
        static int _occlusion;
        static int _threatLayer;
        static Transform _root;

        // ------------------------------------------------------------------
        public static LevelData BuildLevel(Transform root, Mats mats)
        {
            M = mats;
            _root = root;
            _occlusion = LayerMask.NameToLayer("Occlusion");
            _threatLayer = LayerMask.NameToLayer("Threat");

            var data = new LevelData();
            var zones = new List<EncounterZone>();
            var path = new List<Vector3>();

            float x = 0f;
            float z = 0f;

            Corridor(root, x, -24f, 0f, Width, "EntryCorridor");
            WallX(root, -24.15f, x, x + Width, "EntryEndWall");
            data.spawnA = Node(root, "Spawn_A", new Vector3(x + 2f, 0.05f, -14f), 0f);
            path.Add(new Vector3(x + 2f, 0f, -14f));
            path.Add(new Vector3(x + 2f, 0f, -4f));

            for (int k = 0; k < 6; k++)
            {
                int L = CrossLength[k];
                float z0 = z;
                float cz0 = z0 + LegLength;
                float cz1 = cz0 + CrossDepth;
                float nz0 = cz1;
                float nz1 = nz0 + LegLength;

                zones.Add(BuildHall(root, k, x, z0, L));

                path.Add(new Vector3(x + 2f, 0f, z0 + 12f));
                path.Add(new Vector3(x + 3f, 0f, cz0 + 2f));
                path.Add(new Vector3(x + L * 0.5f, 0f, cz0 + 4f));
                path.Add(new Vector3(x + L - 3f, 0f, cz1 - 2f));
                path.Add(new Vector3(x + L - 2f, 0f, nz0 + 6f));
                path.Add(new Vector3(x + L - 2f, 0f, nz1 - 2f));

                x = x + L - Width;
                z = nz1;

                if (k < 5)
                {
                    Corridor(root, x, z, z + ConnectorLength, Width, "Connector_" + (k + 1));
                    path.Add(new Vector3(x + 2f, 0f, z + ConnectorLength - 2f));
                    z += ConnectorLength;
                }
                else
                {
                    Corridor(root, x, z, z + 26f, Width, "ExitCorridor");
                    WallX(root, z + 26.15f, x, x + Width, "ExitEndWall");
                    z += 26f;
                }
            }

            data.finishA = FinishGate(root, "Finish_North", new Vector3(x + 2f, 1.5f, z - 10f));
            data.finishZNorth = z - 24f;
            data.finishZSouth = -11f;
            data.finishB = FinishGate(root, "Finish_South", new Vector3(2f, 1.5f, -12f));
            data.spawnB = Node(root, "Spawn_B", new Vector3(x + 2f, 0.05f, z - 10f), 180f);
            path.Add(new Vector3(x + 2f, 0f, z - 4f));

            var min = new Vector3(float.MaxValue, 0f, float.MaxValue);
            var max = new Vector3(float.MinValue, 0f, float.MinValue);
            foreach (var point in path)
            {
                min = Vector3.Min(min, point);
                max = Vector3.Max(max, point);
            }
            SafetyFloor(root, min, max);

            data.zones = zones.ToArray();
            data.path = path.ToArray();
            return data;
        }

        // ------------------------------------------------------------------
        // satu encounter
        // ------------------------------------------------------------------
        static EncounterZone BuildHall(Transform root, int index, float x0, float z0, int L)
        {
            int e = index + 1;
            string eid = "E" + e;
            var g = new GameObject("Encounter_" + eid).transform;
            g.SetParent(root, false);

            float cz0 = z0 + LegLength;
            float cz1 = cz0 + CrossDepth;
            float nz0 = cz1;
            float nz1 = nz0 + LegLength;
            float cx1 = x0 + L;

            // ---- lantai & langit-langit ----
            Slab(g, x0, x0 + Width, z0, cz0, "FloorSouth");
            Slab(g, x0, cx1, cz0, cz1, "FloorCross");
            Slab(g, x0 + L - Width, cx1, nz0, nz1, "FloorNorth");

            // ---- dinding kaki selatan ----
            // Tiga bukaan: koridor kabur (8..12), lemari (15,5..17,9), dan untuk E5
            // ruang gelap di sisi TIMUR (2..6).
            float closetS = z0 + 16.7f;   // titik tengah bukaan lemari selatan
            float closetN = nz0 + 1.3f;   // cermin: 180° terhadap pusat lorong melintang
            float escInA = z0 + 8f;       // mulut koridor kabur (barat)
            float escInB = z0 + 12f;

            WallZ(g, x0 - 0.15f, z0, escInA, "SouthWestA");
            WallZ(g, x0 - 0.15f, escInB, closetS - 1.2f, "SouthWestB");
            WallZ(g, x0 - 0.15f, closetS + 1.2f, cz0, "SouthWestC");

            if (e == 5)
            {
                // bukaan ruang gelap di dinding timur
                WallZ(g, x0 + Width + 0.15f, z0, z0 + 2f, "SouthEastA");
                WallZ(g, x0 + Width + 0.15f, z0 + 6f, cz0, "SouthEastB");
            }
            else
            {
                WallZ(g, x0 + Width + 0.15f, z0, cz0, "SouthEast");
            }

            // ---- dinding lorong melintang (tanpa bukaan lemari) ----
            WallX(g, cz0 - 0.15f, x0 + Width, cx1, "CrossSouth");
            WallX(g, cz1 + 0.15f, x0 + Width, cx1 - Width, "CrossNorth");
            WallZ(g, cx1 + 0.15f, cz0, cz1, "CrossEast");

            // ---- dinding kaki utara (bukaan lemari cermin + mulut koridor kabur) ----
            WallZ(g, cx1 - Width - 0.15f, nz0, nz0 + 10f, "NorthWestA");
            WallZ(g, cx1 - Width - 0.15f, nz0 + 14f, nz1, "NorthWestB");
            WallZ(g, cx1 + 0.15f, nz0, closetN - 1.2f, "NorthEastA");
            WallZ(g, cx1 + 0.15f, closetN + 1.2f, nz1, "NorthEastB");

            // ---- koridor kabur (jalur flight yang hanya dimasuki saat melarikan diri) ----
            BuildEscapeBranch(g, x0, z0, cx1, cz0);

            // ---- lemari (dua, simetris 180°) ----
            WallClosetZ(g, x0, closetS, -1f);
            WallClosetZ(g, cx1, closetN, 1f);

            // ---- tempat sembunyi ----
            var hideSouth = HideSpotAt(g, "HideSpot_" + eid + "S",
                new Vector3(x0 - 1.25f, 0f, closetS), "L" + e + "S");
            var hideNorth = HideSpotAt(g, "HideSpot_" + eid + "N",
                new Vector3(cx1 + 1.25f, 0f, closetN), "L" + e + "N");

            // ---- ancaman ----
            float sx = Mathf.Sqrt(Mathf.Max(1f, OnsetDistance[index] * OnsetDistance[index] - 16f));
            var threatPos = new Vector3(x0 + Width + sx, 0f, cz0 + CrossDepth * 0.5f);
            var threat = BuildThreat(g, eid, ThreatIds[index], threatPos);

            // ---- item (hanya E3/E5/E6) ----
            if (HasItem[index])
            {
                ItemAt(g, "Item_" + eid + "S", new Vector3(x0 + 3.3f, 0.35f, z0 + 13f));
                ItemAt(g, "Item_" + eid + "N", new Vector3(cx1 - 3.3f, 0.35f, nz1 - 5f));
            }

            // ---- portal ----
            // Portal kabur berdiri melintang di MULUT koridor kabur (barat & timur),
            // jadi hanya dilalui pemain yang benar-benar melarikan diri — bukan saat
            // masuk encounter. Inilah yang membuat `fl_route_escape` terukur.
            PortalAtX(g, "Portal_" + eid + "_EscapeS", new Vector3(x0 + 0.4f, 1.5f, z0 + 10f), RouteKind.escape);
            PortalAtX(g, "Portal_" + eid + "_EscapeN", new Vector3(cx1 - Width + 0.4f, 1.5f, z0 + 38f), RouteKind.escape);

            if (e == 5)
            {
                PortalAt(g, "Portal_E5_Lit", new Vector3(x0 + 3f, 1.5f, z0 + 15.5f), RouteKind.lit, Width);
                BuildDarkRoom(g, x0, z0);
            }
            else
            {
                PortalAt(g, "Portal_" + eid + "_Approach", new Vector3(x0 + 2f, 1.5f, z0 + 15.5f), RouteKind.approach, Width);
            }

            // ---- scare ----
            var scare = BuildScare(g, eid, new Vector3(x0 + 5.5f, 1.4f, cz0 + 1.5f));

            // ---- cahaya ----
            LightAt(g, new Vector3(x0 + 2f, Height - 0.4f, z0 + 8f), 10f, 1.5f);
            LightAt(g, new Vector3(x0 + 4f, Height - 0.4f, cz0 + 4f), 12f, 1.5f);
            LightAt(g, new Vector3(cx1 - 4f, Height - 0.4f, cz0 + 4f), 12f, 1.3f);
            LightAt(g, new Vector3(cx1 - 2f, Height - 0.4f, nz0 + 7f), 10f, 1.4f);

            // ---- zona ----
            var zoneGo = new GameObject("Zone_" + eid);
            zoneGo.transform.SetParent(g, false);
            zoneGo.transform.position = new Vector3(x0 + L * 0.5f - 5f, 2f, z0 + 22f);
            var box = zoneGo.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(L + 18f, 4.2f, 60f);

            var director = zoneGo.AddComponent<EncounterDirector>();
            director.encounterId = eid;
            director.autoStartOnTrigger = false;
            director.endOnExit = false;
            director.threats = new[] { threat.watcher };

            var zone = zoneGo.AddComponent<EncounterZone>();
            zone.director = director;
            zone.encounterId = eid;
            zone.sequence = e;
            zone.threat = threat.watcher;
            zone.patrol = threat.patrol;
            zone.chase = threat.chase;
            zone.scare = scare;
            zone.hideSpot = hideSouth;
            zone.hideSpots = new[] { hideSouth, hideNorth };
            zone.armChaseAtStart = true;
            zone.scareOffsetSeconds = ScareOffset[index];
            zone.checkpointPoint = new Vector3(x0 + 2f, 0.05f, z0 - 2f);
            zone.checkpointYaw = 0f;
            zone.hideApproach = new Vector3(x0 + 1.2f, 0f, closetS);

            zone.routeIn = new[]
            {
                new Vector3(x0 + 2f, 0f, z0 + 8f),
                new Vector3(x0 + 3f, 0f, cz0 + 2f),
                new Vector3(x0 + 6f, 0f, cz0 + 4f),
            };
            zone.routeOut = new[]
            {
                new Vector3(x0 + 2f, 0f, cz0 + 2f),
                new Vector3(x0 + 6f, 0f, cz0 + 4f),
                new Vector3(cx1 - 5f, 0f, cz0 + 4f),
                new Vector3(cx1 - 2f, 0f, cz1 + 3f),
                new Vector3(cx1 - 2f, 0f, nz1 - 2f),
            };
            zone.routeEscape = new[]
            {
                new Vector3(x0 + 2f, 0f, z0 + 10f),
                new Vector3(x0 - 6f, 0f, z0 + 10f),
                new Vector3(x0 - 6f, 0f, z0 + 38f),
                new Vector3(cx1 - 6f, 0f, z0 + 38f),
                new Vector3(cx1 - 2f, 0f, z0 + 42f),
                new Vector3(cx1 - 2f, 0f, z0 + 54f),
            };
            zone.routeInB = new[]
            {
                new Vector3(cx1 - 2f, 0f, nz1 - 8f),
                new Vector3(cx1 - 2f, 0f, cz1 + 3f),
                new Vector3(cx1 - 6f, 0f, cz1 - 4f),
            };
            zone.routeOutB = new[]
            {
                new Vector3(cx1 - 2f, 0f, cz1 - 2f),
                new Vector3(cx1 - 6f, 0f, cz1 - 4f),
                new Vector3(x0 + 2f, 0f, cz0 + 2f),
                new Vector3(x0 + 2f, 0f, z0 + 2f),
            };
            zone.routeEscapeB = new[]
            {
                new Vector3(cx1 - 2f, 0f, z0 + 38f),
                new Vector3(cx1 - 6f, 0f, z0 + 38f),
                new Vector3(x0 - 6f, 0f, z0 + 38f),
                new Vector3(x0 - 6f, 0f, z0 + 10f),
                new Vector3(x0 + 2f, 0f, z0 + 10f),
                new Vector3(x0 + 2f, 0f, z0 - 12f),
            };

            return zone;
        }

        class ThreatBundle
        {
            public ThreatWatcher watcher;
            public PatrolAgent patrol;
            public ChaseAgent chase;
            public CatchResolver catcher;
        }

        static ThreatBundle BuildThreat(Transform parent, string eid, string threatId, Vector3 pos)
        {
            var go = new GameObject("Threat_" + eid);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.layer = _threatLayer;

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(go.transform, false);
            body.transform.localPosition = new Vector3(0f, 1f, 0f);
            body.transform.localScale = new Vector3(0.75f, 1f, 0.75f);
            body.layer = _threatLayer;
            body.GetComponent<Renderer>().sharedMaterial = M.threat;
            Object.DestroyImmediate(body.GetComponent<CapsuleCollider>());

            var col = go.AddComponent<CapsuleCollider>();
            col.height = 2f;
            col.radius = 0.35f;
            col.center = new Vector3(0f, 1f, 0f);

            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            var watcher = go.AddComponent<ThreatWatcher>();
            watcher.threatId = threatId;
            watcher.onsetRadius = 15f;
            watcher.fovDegrees = 70f;
            watcher.occlusionMask = 1 << _occlusion;
            watcher.headOffset = 1.2f;
            watcher.state = "patrol";
            watcher.activeOnStart = false;

            var patrol = go.AddComponent<PatrolAgent>();
            patrol.watcher = watcher;
            patrol.speed = 1.1f;
            patrol.waitAtWaypoint = 1.2f;
            patrol.waypoints = new[]
            {
                new Vector3(pos.x, 0f, pos.z - 2f),
                new Vector3(pos.x, 0f, pos.z + 2f),
            };
            go.transform.position = new Vector3(pos.x, 0f, pos.z - 2f);

            var chase = go.AddComponent<ChaseAgent>();
            chase.watcher = watcher;
            chase.patrol = patrol;
            chase.chaseRadius = 18f;
            chase.chaseSpeed = 3.4f;
            chase.occlusionMask = 1 << _occlusion;

            var catcher = go.AddComponent<CatchResolver>();
            catcher.watcher = watcher;
            catcher.patrol = patrol;
            catcher.chase = chase;

            var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            eye.name = "Eye";
            eye.transform.SetParent(go.transform, false);
            eye.transform.localPosition = new Vector3(0f, 1.6f, 0.2f);
            eye.transform.localScale = new Vector3(0.15f, 0.15f, 0.15f);
            eye.GetComponent<Renderer>().sharedMaterial = M.item;
            Object.DestroyImmediate(eye.GetComponent<Collider>());

            return new ThreatBundle { watcher = watcher, patrol = patrol, chase = chase, catcher = catcher };
        }

        static HideSpot HideSpotAt(Transform parent, string name, Vector3 pos, string spotId)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(2.2f, 2.4f, 2.2f);
            var spot = go.AddComponent<HideSpot>();
            spot.spotId = spotId;
            return spot;
        }

        static DefenseItem ItemAt(Transform parent, string name, Vector3 pos)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(0.35f, 0.35f, 0.35f);
            go.GetComponent<Renderer>().sharedMaterial = M.item;
            var item = go.AddComponent<DefenseItem>();
            item.itemId = "flares";
            item.maxCharges = 2;
            return item;
        }

        static RoutePortal PortalAt(Transform parent, string name, Vector3 pos, RouteKind kind, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(width + 2f, 3f, 0.8f);
            var portal = go.AddComponent<RoutePortal>();
            portal.portalId = name;
            portal.kind = kind;
            return portal;
        }

        /// <summary>Portal yang berdiri melintang pada koridor berarah X (tipis di sumbu X).</summary>
        static RoutePortal PortalAtX(Transform parent, string name, Vector3 pos, RouteKind kind)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(0.8f, 3f, Width + 2f);
            var portal = go.AddComponent<RoutePortal>();
            portal.portalId = name;
            portal.kind = kind;
            return portal;
        }

        /// <summary>
        /// Koridor kabur: cabang dari kaki selatan ke barat, lalu utara, lalu timur
        /// menembus kaki utara. Hanya jalur "flight" yang memasukinya, sehingga portal
        /// di mulutnya hanya tercatat oleh pemain yang benar-benar melarikan diri.
        /// </summary>
        static void BuildEscapeBranch(Transform parent, float x0, float z0, float cx1, float cz0)
        {
            float zIn0 = z0 + 8f, zIn1 = z0 + 12f;
            float bx0 = x0 - 8f, bx1 = x0 - 4f;
            float cz0b = z0 + 36f, cz1b = z0 + 40f;

            Slab(parent, bx0, x0, zIn0, zIn1, "EscEntry");
            Box(parent, "EscEntryS", new Vector3((bx0 + x0) * 0.5f, Height * 0.5f, zIn0 - 0.15f),
                new Vector3(x0 - bx0, Height, 0.3f), M.wall, _occlusion);
            Box(parent, "EscEntryN", new Vector3((bx1 + x0) * 0.5f, Height * 0.5f, zIn1 + 0.15f),
                new Vector3(x0 - bx1, Height, 0.3f), M.wall, _occlusion);

            Slab(parent, bx0, bx1, zIn1, cz1b, "EscNorth");
            WallZ(parent, bx0 - 0.15f, zIn0 - 0.15f, cz1b + 0.15f, "EscWest");
            WallZ(parent, bx1 + 0.15f, zIn1, cz0b, "EscEast");

            Slab(parent, bx1, cx1 - 4f, cz0b, cz1b, "EscCross");
            Box(parent, "EscCrossS", new Vector3((bx1 + cx1 - 4f) * 0.5f, Height * 0.5f, cz0b - 0.15f),
                new Vector3(cx1 - 4f - bx1, Height, 0.3f), M.wall, _occlusion);
            Box(parent, "EscCrossN", new Vector3((bx1 + cx1 - 4f) * 0.5f, Height * 0.5f, cz1b + 0.15f),
                new Vector3(cx1 - 4f - bx1, Height, 0.3f), M.wall, _occlusion);

            LightAt(parent, new Vector3((bx0 + x0) * 0.5f, Height - 0.4f, z0 + 10f), 7f, 0.45f);
            LightAt(parent, new Vector3((bx0 + bx1) * 0.5f, Height - 0.4f, z0 + 24f), 7f, 0.45f);
            LightAt(parent, new Vector3((bx1 + cx1 - 4f) * 0.5f, Height - 0.4f, z0 + 38f), 7f, 0.45f);
        }

        static ScareTrigger BuildScare(Transform parent, string eid, Vector3 pos)
        {
            var go = new GameObject("Scare_" + eid);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            var prop = GameObject.CreatePrimitive(PrimitiveType.Cube);
            prop.name = "Prop";
            prop.transform.SetParent(go.transform, false);
            prop.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            prop.transform.localScale = new Vector3(0.55f, 1.8f, 0.35f);
            prop.GetComponent<Renderer>().sharedMaterial = M.threat;
            Object.DestroyImmediate(prop.GetComponent<Collider>());
            prop.SetActive(false);

            var light = new GameObject("Flash").AddComponent<Light>();
            light.transform.SetParent(go.transform, false);
            light.type = LightType.Point;
            light.range = 12f;
            light.intensity = 0.4f;
            light.color = new Color(1f, 0.55f, 0.45f);

            var audio = go.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;

            var scare = go.AddComponent<ScareTrigger>();
            scare.kind = "visual";
            scare.flashLight = light;
            scare.audioSource = audio;
            scare.scareProp = prop;
            return scare;
        }

        static void BuildDarkRoom(Transform parent, float x0, float z0)
        {
            var g = new GameObject("DarkRoom_E5").transform;
            g.SetParent(parent, false);

            float rx0 = x0 + Width;          // 4
            float rx1 = x0 + Width + 4f;     // 8
            float rz0 = z0 + 2f, rz1 = z0 + 6f;

            Slab(g, rx0, rx1, rz0, rz1, "FloorDark");
            WallZ(g, rx1 + 0.15f, rz0, rz1, "DarkEast");
            WallX(g, rz0 - 0.15f, rx0, rx1, "DarkSouth");
            WallX(g, rz1 + 0.15f, rx0, rx1, "DarkNorth");

            var noteGo = new GameObject("Note_E5");
            noteGo.transform.SetParent(g, false);
            noteGo.transform.position = new Vector3(rx1 - 1.2f, 1.2f, rz0 + 1.2f);
            var note = noteGo.AddComponent<NoteReadable>();
            note.noteText = "Catatan lapangan: ruang ini tidak dipakai untuk wawancara. " +
                            "Anda memeriksa ruang gelap sebelum bergerak maju. " +
                            "Tidak ada data pribadi di sini; hanya pengingat prosedur.";

            PortalAtX(g, "Portal_E5_Dark", new Vector3(rx0 + 0.4f, 1.5f, z0 + 4f), RouteKind.dark);
            LightAt(g, new Vector3(rx1 - 1.2f, 0.7f, rz0 + 1.2f), 4f, 0.3f);
        }

        // ------------------------------------------------------------------
        // tutorial
        // ------------------------------------------------------------------
        public static TutorialData BuildTutorial(Transform root, Mats mats)
        {
            M = mats;
            _root = root;
            _occlusion = LayerMask.NameToLayer("Occlusion");
            _threatLayer = LayerMask.NameToLayer("Threat");

            var g = new GameObject("TutorialCorridor").transform;
            g.SetParent(root, false);

            Slab(g, -2f, 2f, 0f, 40f, "FloorTut");
            WallZ(g, -2.15f, 0f, 40f, "WestTut");
            WallZ(g, 2.15f, 0f, 40f, "EastTutA");

            // "Lemari" selebar koridor pada z=27..29: pemain berjalan menembusnya,
            // jadi langkah sembunyi terukur dari perpindahan, bukan dari satu tombol.
            WallZ(g, -1.05f, 27f, 29f, "ClosetWest");
            WallZ(g, 1.05f, 27f, 29f, "ClosetEast");
            Box(g, "ClosetTop", new Vector3(0f, 2.2f, 28f), new Vector3(2.1f, 0.3f, 2f),
                M.dark, _occlusion);

            var hideGo = new GameObject("HideSpot_TUT");
            hideGo.transform.SetParent(g, false);
            hideGo.transform.position = new Vector3(0f, 0f, 28f);
            var hideBox = hideGo.AddComponent<BoxCollider>();
            hideBox.isTrigger = true;
            hideBox.size = new Vector3(2.0f, 2.4f, 2.0f);
            var hide = hideGo.AddComponent<HideSpot>();
            hide.spotId = "TUT1";

            var item = ItemAt(g, "Item_TUT", new Vector3(1.4f, 0.35f, 16f));
            item.maxCharges = 1;

            var noteGo = new GameObject("Note_TUT");
            noteGo.transform.SetParent(g, false);
            noteGo.transform.position = new Vector3(-1.3f, 1.2f, 8f);
            var note = noteGo.AddComponent<NoteReadable>();
            note.noteText = "Pembayangan: berjalan, menoleh, mengambil item, lalu masuk ke lemari di ujung koridor.";

            for (float z = 6f; z < 40f; z += 10f)
                LightAt(g, new Vector3(0f, Height - 0.3f, z), 10f, 1.1f);

            var gate = Node(g, "ExitGate_TUT", new Vector3(0f, 0f, 38f), 0f);
            return new TutorialData { exitGate = gate, item = item, hideSpot = hide };
        }

        // ------------------------------------------------------------------
        // geometri
        // ------------------------------------------------------------------
        static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material mat, int layer)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.localScale = size;
            go.layer = layer;
            var renderer = go.GetComponent<Renderer>();
            if (mat != null) renderer.sharedMaterial = mat;
            return go;
        }

        static void Corridor(Transform parent, float x0, float z0, float z1, float width, string name)
        {
            var g = new GameObject(name).transform;
            g.SetParent(parent, false);
            WallZ(g, x0 - 0.15f, z0, z1, "West");
            WallZ(g, x0 + width + 0.15f, z0, z1, "East");
            Slab(g, x0, x0 + width, z0, z1, "Floor");
            for (float z = z0 + 8f; z < z1; z += 18f)
                LightAt(g, new Vector3(x0 + width * 0.5f, Height - 0.3f, z), 10f, 0.95f);
        }

        static void Slab(Transform parent, float x0, float x1, float z0, float z1, string name)
        {
            float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f;
            float sx = Mathf.Abs(x1 - x0), sz = Mathf.Abs(z1 - z0);
            Box(parent, name + "_Floor", new Vector3(cx, -0.25f, cz), new Vector3(sx, 0.5f, sz), M.floor, 0);
            Box(parent, name + "_Ceil", new Vector3(cx, Height + 0.1f, cz), new Vector3(sx, 0.2f, sz), M.ceiling, 0);
        }

        /// <summary>Lantai pengaman di bawah seluruh level: mencegah pemain jatuh ke ruang kosong.</summary>
        public static void SafetyFloor(Transform parent, Vector3 min, Vector3 max)
        {
            var center = new Vector3((min.x + max.x) * 0.5f, -1.6f, (min.z + max.z) * 0.5f);
            var size = new Vector3(Mathf.Abs(max.x - min.x) + 40f, 0.4f, Mathf.Abs(max.z - min.z) + 40f);
            Box(parent, "SafetyFloor", center, size, M.dark, 0);
        }

        static void WallZ(Transform parent, float x, float z0, float z1, string name)
        {
            float len = Mathf.Abs(z1 - z0);
            if (len < 0.01f) return;
            Box(parent, name, new Vector3(x, Height * 0.5f, (z0 + z1) * 0.5f),
                new Vector3(0.3f, Height, len), M.wall, _occlusion);
        }

        static void WallX(Transform parent, float z, float x0, float x1, string name)
        {
            WallX(parent, z, x0, x1, name, 0f, 0f);
        }

        static void WallX(Transform parent, float z, float x0, float x1, string name,
            float openStart, float openEnd)
        {
            if (openEnd - openStart > 0.01f)
            {
                if (openStart - x0 > 0.01f)
                    Box(parent, name + "_A", new Vector3((x0 + openStart) * 0.5f, Height * 0.5f, z),
                        new Vector3(openStart - x0, Height, 0.3f), M.wall, _occlusion);
                if (x1 - openEnd > 0.01f)
                    Box(parent, name + "_B", new Vector3((openEnd + x1) * 0.5f, Height * 0.5f, z),
                        new Vector3(x1 - openEnd, Height, 0.3f), M.wall, _occlusion);
                return;
            }

            float len = Mathf.Abs(x1 - x0);
            if (len < 0.01f) return;
            Box(parent, name, new Vector3((x0 + x1) * 0.5f, Height * 0.5f, z),
                new Vector3(len, Height, 0.3f), M.wall, _occlusion);
        }

        /// <summary>Dinding lemari: tiga sisi (belakang + samping) menghadap koridor.</summary>
        static void Closet(Transform parent, float cx, float zWall, float dir)
        {
            float zBack = zWall + dir * 2.5f;
            Box(parent, "ClosetBack", new Vector3(cx, Height * 0.5f, zBack),
                new Vector3(2.4f, Height, 0.3f), M.wall, _occlusion);
            Box(parent, "ClosetL", new Vector3(cx - 1.35f, Height * 0.5f, zWall + dir * 1.25f),
                new Vector3(0.3f, Height, 2.5f), M.wall, _occlusion);
            Box(parent, "ClosetR", new Vector3(cx + 1.35f, Height * 0.5f, zWall + dir * 1.25f),
                new Vector3(0.3f, Height, 2.5f), M.wall, _occlusion);
            Slab(parent, cx - 1.2f, cx + 1.2f, Mathf.Min(zWall, zBack), Mathf.Max(zWall, zBack), "ClosetSlab");
        }

        /// <summary>
        /// Lemari pada dinding yang sejajar sumbu Z: bukaan dibuat pemanggil,
        /// di sini dibuat tiga sisi + lantai/langit-langit ceruknya.
        /// dirX = -1 → ceruk menjorok ke arah -X; +1 → ke arah +X.
        /// </summary>
        static void WallClosetZ(Transform parent, float xWall, float zCenter, float dirX)
        {
            float xBack = xWall + dirX * 2.6f;
            Box(parent, "ClosetBack", new Vector3(xBack, Height * 0.5f, zCenter),
                new Vector3(0.3f, Height, 2.4f), M.wall, _occlusion);
            Box(parent, "ClosetA", new Vector3(xWall + dirX * 1.25f, Height * 0.5f, zCenter - 1.35f),
                new Vector3(2.5f, Height, 0.3f), M.wall, _occlusion);
            Box(parent, "ClosetB", new Vector3(xWall + dirX * 1.25f, Height * 0.5f, zCenter + 1.35f),
                new Vector3(2.5f, Height, 0.3f), M.wall, _occlusion);
            Slab(parent, Mathf.Min(xWall, xBack), Mathf.Max(xWall, xBack),
                zCenter - 1.2f, zCenter + 1.2f, "ClosetSlab");
        }

        static void LightAt(Transform parent, Vector3 pos, float range, float intensity)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = range;
            light.intensity = intensity;
            light.color = new Color(0.86f, 0.83f, 0.73f);
            light.shadows = LightShadows.None;
        }

        static Transform Node(Transform parent, string name, Vector3 pos, float yaw)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return go.transform;
        }

        static LevelFinishTrigger FinishGate(Transform parent, string name, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(10f, 4f, 20f);
            return go.AddComponent<LevelFinishTrigger>();
        }
    }
}
#endif
