#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using FfhfGame.Core;
using FfhfGame.DebugTools;
using FfhfGame.Encounters;
using FfhfGame.Player;
using FfhfGame.UI;
using FfhfTelemetry;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FfhfGame.EditorTools
{
    /// <summary>
    /// Membangun seluruh aset proyek secara deterministik: tag/layer, pengaturan
    /// pemain, material, prefab, dan empat adegan. Dijalankan dari menu atau
    /// batch mode:
    ///
    ///   Unity.exe -batchmode -quit -projectPath &lt;proyek&gt;
    ///            -executeMethod FfhfGame.EditorTools.ProjectBuilder.BuildFromCommandLine
    ///
    /// Menjalankan ulang aman: adegan ditulis ulang, prefab dibuat ulang.
    /// </summary>
    public static class ProjectBuilder
    {
        const string Root = "Assets/_Project";
        const string ScenesDir = Root + "/Scenes";
        const string PrefabsDir = Root + "/Prefabs";
        const string MaterialsDir = Root + "/Materials";
        const string SettingsDir = Root + "/Settings/Resources";

        // ------------------------------------------------------------------
        // entry point
        // ------------------------------------------------------------------
        [MenuItem("FFHF/Build Project (tags, settings, scenes)")]
        public static void BuildAll()
        {
            Debug.Log("[Builder] mulai membangun proyek");
            EnsureFolders();
            SetupTagsAndLayers();
            SetupPlayerSettings();
            SetupPhysicsAndTime();
            var mats = CreateMaterials();
            CreateTelemetrySettings();
            var telemetryPrefab = CreateTelemetryPrefab();
            var playerPrefab = CreatePlayerPrefab();

            CreateBootScene(telemetryPrefab);
            CreateMenuScene(telemetryPrefab);
            CreateTutorialScene(telemetryPrefab, playerPrefab);
            CreateLevelScene(telemetryPrefab, playerPrefab);

            SetupBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Builder] selesai");
        }

        public static void BuildFromCommandLine()
        {
            try
            {
                BuildAll();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("[Builder] GAGAL: " + e);
                EditorApplication.Exit(1);
            }
        }

        // ------------------------------------------------------------------
        // folder
        // ------------------------------------------------------------------
        static void EnsureFolders()
        {
            foreach (string dir in new[]
                     {
                         ScenesDir, PrefabsDir, MaterialsDir, SettingsDir,
                         Root + "/Scripts/Telemetry", Root + "/Scripts/Core", Root + "/Scripts/UI",
                         Root + "/Scripts/Player", Root + "/Scripts/Threat", Root + "/Scripts/Encounters",
                         Root + "/Scripts/Debug", Root + "/Editor"
                     })
            {
                if (!AssetDatabase.IsValidFolder(dir))
                {
                    string parent = Path.GetDirectoryName(dir).Replace('\\', '/');
                    string leaf = Path.GetFileName(dir);
                    AssetDatabase.CreateFolder(parent, leaf);
                }
            }
        }

        // ------------------------------------------------------------------
        // tag & layer
        // ------------------------------------------------------------------
        static void SetupTagsAndLayers()
        {
            var tagManager = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (tagManager == null || tagManager.Length == 0)
            {
                Debug.LogError("[Builder] TagManager.asset tidak ditemukan");
                return;
            }

            var so = new SerializedObject(tagManager[0]);
            var tags = so.FindProperty("tags");
            if (!HasTag(tags, "Player"))
            {
                tags.InsertArrayElementAtIndex(tags.arraySize);
                tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = "Player";
            }

            var layers = so.FindProperty("layers");
            SetLayer(layers, 8, "Player");
            SetLayer(layers, 9, "Threat");
            SetLayer(layers, 10, "Occlusion");
            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            Debug.Log("[Builder] tag/layer disiapkan (Player, Threat, Occlusion)");
        }

        static bool HasTag(SerializedProperty tags, string wanted)
        {
            for (int i = 0; i < tags.arraySize; i++)
                if (tags.GetArrayElementAtIndex(i).stringValue == wanted) return true;
            return false;
        }

        static void SetLayer(SerializedProperty layers, int index, string name)
        {
            if (index >= layers.arraySize) return;
            var element = layers.GetArrayElementAtIndex(index);
            if (element.stringValue == name) return;
            if (string.IsNullOrEmpty(element.stringValue)) element.stringValue = name;
        }

        // ------------------------------------------------------------------
        // pengaturan pemain
        // ------------------------------------------------------------------
        static void SetupPlayerSettings()
        {
            PlayerSettings.companyName = "FFHF Research";
            PlayerSettings.productName = "FPRA";
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.usePlayerLog = true;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.SetApiCompatibilityLevel(BuildTargetGroup.Standalone, ApiCompatibilityLevel.NET_Standard_2_0);

            // Active Input Handling = Both (0 = lama, 1 = baru, 2 = keduanya)
            var settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (settings != null && settings.Length > 0)
            {
                var so = new SerializedObject(settings[0]);
                var prop = so.FindProperty("activeInputHandler");
                if (prop != null && prop.intValue != 2)
                {
                    prop.intValue = 2;
                    so.ApplyModifiedProperties();
                }
            }

            try
            {
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Builder] gagal pindah target build: " + e.Message);
            }
        }

        static void SetupPhysicsAndTime()
        {
            var timeManager = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TimeManager.asset");
            if (timeManager != null && timeManager.Length > 0)
            {
                var so = new SerializedObject(timeManager[0]);
                var fixedStep = so.FindProperty("Fixed Timestep");
                if (fixedStep != null) fixedStep.floatValue = 0.02f;
                so.ApplyModifiedProperties();
            }
            Physics.gravity = new Vector3(0f, -18f, 0f);
        }

        // ------------------------------------------------------------------
        // material
        // ------------------------------------------------------------------
        static LevelGenerator.Mats CreateMaterials()
        {
            return new LevelGenerator.Mats
            {
                wall = MakeMaterial("Greybox_Wall", new Color(0.34f, 0.33f, 0.31f), 0.05f),
                floor = MakeMaterial("Greybox_Floor", new Color(0.22f, 0.21f, 0.20f), 0.02f),
                ceiling = MakeMaterial("Greybox_Ceiling", new Color(0.16f, 0.15f, 0.14f), 0f),
                threat = MakeMaterial("Threat_Dark", new Color(0.06f, 0.05f, 0.06f), 0f),
                item = MakeMaterial("Item_Yellow", new Color(0.85f, 0.65f, 0.10f), 0.1f),
                dark = MakeMaterial("Greybox_Dark", new Color(0.03f, 0.03f, 0.03f), 0f),
            };
        }

        static Material MakeMaterial(string name, Color color, float smoothness)
        {
            string path = MaterialsDir + "/" + name + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;

            var shader = Shader.Find("Standard");
            var mat = new Material(shader) { name = name };
            mat.SetColor("_Color", color);
            mat.SetFloat("_Glossiness", smoothness);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static void CreateTelemetrySettings()
        {
            string path = SettingsDir + "/TelemetrySettings.asset";
            if (AssetDatabase.LoadAssetAtPath<TelemetrySettings>(path) != null) return;
            var asset = ScriptableObject.CreateInstance<TelemetrySettings>();
            AssetDatabase.CreateAsset(asset, path);
        }

        // ------------------------------------------------------------------
        // prefab
        // ------------------------------------------------------------------
        static GameObject CreateTelemetryPrefab()
        {
            var go = new GameObject("Telemetry");
            var logger = go.AddComponent<TelemetryLogger>();
            logger.participantId = "P000";
            logger.sessionSuffix = "S01";
            logger.orderCondition = "A";
            logger.gameVersion = "1.0.0";
            logger.buildHash = "dev";
            logger.operatorId = "OP1";
            logger.usePersistentDataPath = true;
            logger.flushEvery = 20;
            logger.fpsCap = 60f;
            logger.mouseSensitivity = 1f;

            return SavePrefab(go, PrefabsDir + "/Telemetry.prefab");
        }

        static GameObject CreatePlayerPrefab()
        {
            int playerLayer = LayerMask.NameToLayer("Player");
            var go = new GameObject("Player");
            go.tag = "Player";
            go.layer = playerLayer;

            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 70f;
            rb.freezeRotation = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.height = 1.8f;
            capsule.radius = 0.3f;
            capsule.center = new Vector3(0f, 0.9f, 0f);

            var camGo = new GameObject("Camera");
            camGo.transform.SetParent(go.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 150f;
            cam.fieldOfView = 65f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.01f, 0.01f, 0.015f);
            camGo.AddComponent<AudioListener>();
            camGo.tag = "MainCamera";

            var motor = go.AddComponent<PlayerMotor>();
            motor.walkSpeed = 2.8f;
            motor.runSpeed = 4.2f;

            var look = go.AddComponent<PlayerLook>();
            look.cameraTransform = camGo.transform;

            var interaction = go.AddComponent<Interaction>();
            interaction.cameraTransform = cam;

            var carrying = go.AddComponent<CarryingItem>();
            carrying.cameraTransform = cam;

            var sampler = go.AddComponent<TelemetrySampler>();
            sampler.player = go.transform;
            sampler.cameraTransform = camGo.transform;
            sampler.interval = 0.1f;
            sampler.useLegacyInputAxis = true;
            sampler.referenceSpeed = 3.0f;

            return SavePrefab(go, PrefabsDir + "/Player.prefab");
        }

        static GameObject SavePrefab(GameObject go, string path)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            UnityEngine.Object.DestroyImmediate(go);
            Debug.Log("[Builder] prefab " + path);
            return prefab;
        }

        // ------------------------------------------------------------------
        // adegan
        // ------------------------------------------------------------------
        static void CreateBootScene(GameObject telemetryPrefab)
        {
            var scene = NewScene();
            AddCamera(new Vector3(0f, 1.6f, -6f), Quaternion.identity, out _);
            AddSystems();
            AddTelemetry(telemetryPrefab);
            var ui = new GameObject("BootUI");
            ui.AddComponent<IdentityScreen>();
            Save(scene, "00_Boot");
        }

        static void CreateMenuScene(GameObject telemetryPrefab)
        {
            var scene = NewScene();
            AddCamera(new Vector3(0f, 1.6f, -6f), Quaternion.identity, out _);
            AddSystems();
            AddTelemetry(telemetryPrefab);
            var ui = new GameObject("MenuUI");
            ui.AddComponent<MenuUI>();
            Save(scene, "01_Menu");
        }

        static void CreateTutorialScene(GameObject telemetryPrefab, GameObject playerPrefab)
        {
            var scene = NewScene();
            var levelRoot = new GameObject("Tutorial").transform;

            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            player.transform.position = new Vector3(0f, 0.05f, 1.5f);
            player.transform.rotation = Quaternion.Euler(0f, 0f, 0f);

            AddSystems();
            AddTelemetry(telemetryPrefab);
            AddHud();

            var mats = LoadMaterials();
            var data = LevelGenerator.BuildTutorial(levelRoot, mats);

            var tutorial = new GameObject("TutorialController");
            var tracker = tutorial.AddComponent<TutorialTracker>();
            tracker.tutorialEncounterId = "TUT";
            tracker.totalSteps = 4;
            var controller = tutorial.AddComponent<TutorialController>();
            controller.tracker = tracker;
            controller.exitGate = data.exitGate;
            controller.practiceItem = data.item;

            Save(scene, "02_Tutorial");
        }

        static void CreateLevelScene(GameObject telemetryPrefab, GameObject playerPrefab)
        {
            var scene = NewScene();
            var levelRoot = new GameObject("Level01").transform;

            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            player.transform.position = new Vector3(2f, 0.05f, -14f);

            AddSystems();
            AddTelemetry(telemetryPrefab);
            AddHud();

            var debrief = new GameObject("DebriefUI");
            debrief.AddComponent<DebriefUI>();

            var mats = LoadMaterials();
            var data = LevelGenerator.BuildLevel(levelRoot, mats);

            var flowGo = new GameObject("LevelFlow");
            var flow = flowGo.AddComponent<LevelFlow>();
            flow.spawnA = data.spawnA;
            flow.spawnB = data.spawnB;
            flow.finishA = data.finishA;
            flow.finishB = data.finishB;
            flow.pathA = data.path;
            flow.zones = data.zones;
            flow.finishZNorth = data.finishZNorth;
            flow.finishZSouth = data.finishZSouth;

            foreach (var gate in new[] { data.finishA, data.finishB })
                if (gate != null) gate.level = flow;

            var autopilot = new GameObject("AutoPilot");
            var ap = autopilot.AddComponent<AutoPilot>();
            ap.level = flow;

            // prefab encounter & ancaman (artefak yang diminta kontrak §4.1)
            SaveEncounterPrefabs(data);

            Save(scene, "10_Level01");
        }

        static void SaveEncounterPrefabs(LevelGenerator.LevelData data)
        {
            // Prefab zona encounter: berisi BoxCollider + EncounterDirector + EncounterZone
            // dengan nilai skalar terisi. Referensi ke ancaman/lemari sengaja kosong karena
            // objek itu milik adegan; generator level mengisinya per instance.
            foreach (var zone in data.zones)
            {
                if (zone == null) continue;
                var copy = UnityEngine.Object.Instantiate(zone.gameObject);
                copy.name = "Encounter_" + zone.encounterId;
                copy.transform.position = Vector3.zero;
                PrefabUtility.SaveAsPrefabAsset(copy, PrefabsDir + "/Encounter_" + zone.encounterId + ".prefab");
                UnityEngine.Object.DestroyImmediate(copy);
            }

            // Prefab ancaman: seluruh referensinya ada di dalam prefab sendiri
            // (watcher, patrol, chase, catch) sehingga prefab ini lengkap dan bisa dipakai ulang.
            for (int e = 1; e <= 6; e++)
            {
                var src = GameObject.Find("Threat_E" + e);
                if (src == null) continue;
                var copy = UnityEngine.Object.Instantiate(src);
                copy.name = "Threat_E" + e;
                copy.transform.position = Vector3.zero;
                PrefabUtility.SaveAsPrefabAsset(copy, PrefabsDir + "/Threat_E" + e + ".prefab");
                UnityEngine.Object.DestroyImmediate(copy);
            }
        }

        static void AddCamera(Vector3 pos, Quaternion rot, out Camera camera)
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            go.transform.position = pos;
            go.transform.rotation = rot;
            camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.01f, 0.01f, 0.015f);
            go.AddComponent<AudioListener>();
        }

        static void AddSystems()
        {
            var go = new GameObject("GameSystems");
            go.AddComponent<SessionFlow>();
            go.AddComponent<PauseMenu>();
            go.AddComponent<GameManager>();
            go.AddComponent<LogSelfCheck>();
            var overlay = go.AddComponent<OverlayDebug>();
            overlay.visible = false;
        }

        static void AddTelemetry(GameObject telemetryPrefab)
        {
            var telem = (GameObject)PrefabUtility.InstantiatePrefab(telemetryPrefab);
            telem.name = "Telemetry";
            telem.SetActive(false); // diaktifkan SessionFlow setelah identitas diisi
        }

        static void AddHud()
        {
            var hud = new GameObject("HUD");
            hud.AddComponent<HudUI>();
        }

        static LevelGenerator.Mats LoadMaterials()
        {
            return new LevelGenerator.Mats
            {
                wall = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/Greybox_Wall.mat"),
                floor = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/Greybox_Floor.mat"),
                ceiling = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/Greybox_Ceiling.mat"),
                threat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/Threat_Dark.mat"),
                item = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/Item_Yellow.mat"),
                dark = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/Greybox_Dark.mat"),
            };
        }

        static Scene NewScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.045f, 0.045f, 0.055f);
            RenderSettings.fog = false;
            Lightmapping.bakedGI = false;
            Lightmapping.realtimeGI = false;
            return scene;
        }

        static void Save(Scene scene, string name)
        {
            string path = ScenesDir + "/" + name + ".unity";
            EditorSceneManager.SaveScene(scene, path);
            Debug.Log("[Builder] adegan " + path);
        }

        static void SetupBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(ScenesDir + "/00_Boot.unity", true),
                new EditorBuildSettingsScene(ScenesDir + "/01_Menu.unity", true),
                new EditorBuildSettingsScene(ScenesDir + "/02_Tutorial.unity", true),
                new EditorBuildSettingsScene(ScenesDir + "/10_Level01.unity", true),
            };
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ------------------------------------------------------------------
        // build player
        // ------------------------------------------------------------------
        public static void BuildWindows()
        {
            string output = Path.GetFullPath(Path.Combine(Application.dataPath, "../Build/FPRA.exe"));
            Directory.CreateDirectory(Path.GetDirectoryName(output) ?? ".");

            var options = new BuildPlayerOptions
            {
                scenes = new[]
                {
                    ScenesDir + "/00_Boot.unity",
                    ScenesDir + "/01_Menu.unity",
                    ScenesDir + "/02_Tutorial.unity",
                    ScenesDir + "/10_Level01.unity",
                },
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log("[Builder] BUILD_RESULT " + report.summary.result + " errors=" + report.summary.totalErrors +
                      " size=" + report.summary.totalSize);
            EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }
    }
}
#endif
