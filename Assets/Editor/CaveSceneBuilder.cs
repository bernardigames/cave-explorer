using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace CaveExplorer.Editor
{
    /// <summary>
    /// Assembles the five playable level scenes from Elena's level art and the gameplay scripts.
    /// Idempotent: rebuilds Assets/Scenes/{Level.SceneName}.unity from scratch and registers them in Build Settings.
    /// Batchmode: -executeMethod CaveExplorer.Editor.CaveSceneBuilder.BuildAllLevels
    /// </summary>
    public static class CaveSceneBuilder
    {
        public const string ScenesFolder = "Assets/Scenes";
        public const string IntegrationRoot = "Assets/CaveExplorer/Integration";
        public const string GlowTexturePath = IntegrationRoot + "/TorchFireGlow.png";
        public const string FireMaterialPath = IntegrationRoot + "/TorchFireParticles.mat";
        public const string MaterialsRoot = CaveArtGenerator.Root + "/Materials/";
        public const string ExitTitle = "Level Exit";
        public const string ExitCaption = "A heavy iron-bound gate bars the passage deeper. Find all discoveries to unlock it.";
        const string ParticleShaderName = "Universal Render Pipeline/Particles/Unlit";

        static readonly Color CameraBackground = new Color(2f / 255f, 3f / 255f, 5f / 255f); // #020305

        public static string ScenePathFor(CaveMeshGenerator.LevelSpec level) => $"{ScenesFolder}/{level.SceneName}.unity";

        /// <summary>Legacy entry point; builds every level.</summary>
        [MenuItem("Cave Explorer/Build Cave Scene")]
        public static void BuildCaveScene() => BuildAllLevels();

        [MenuItem("Cave Explorer/Build All 5 Levels")]
        public static void BuildAllLevels()
        {
            CaveAtmosphereSetup.ConfigureURPForDynamicShadows();
            EnsureFolder(ScenesFolder);
            EnsureFolder(IntegrationRoot);

            Material fireMaterial = GetOrCreateFireMaterial();
            var visuals = (
                wood: LoadRequired<Material>(MaterialsRoot + "AgedWood.mat"),
                iron: LoadRequired<Material>(MaterialsRoot + "RustedIron.mat"),
                ember: LoadRequired<Material>(MaterialsRoot + "TorchFlame_Ember.mat"),
                particle: fireMaterial);

            var buildScenes = new List<EditorBuildSettingsScene>();
            foreach (CaveMeshGenerator.LevelSpec level in CaveMeshGenerator.Levels)
            {
                string path = BuildLevel(level, visuals);
                buildScenes.Add(new EditorBuildSettingsScene(path, true));
            }

            EditorBuildSettings.scenes = buildScenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log($"[CaveSceneBuilder] Built {buildScenes.Count} levels: {string.Join(", ", buildScenes.Select(s => s.path))}");
        }

        static string BuildLevel(CaveMeshGenerator.LevelSpec level, (Material wood, Material iron, Material ember, Material particle) visuals)
        {
            string path = ScenePathFor(level);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            ConfigureEnvironment(level);
            CreateGlobalVolume();
            Instantiate(level.CavePrefabPath, Vector3.zero, Quaternion.identity);
            CreateDiscoveries(level);
            LevelExitDoor exitDoor = CreateExit(level);
            CreateReflectionProbes(level);
            CreatePlayer(level, visuals, exitDoor);

            if (!EditorSceneManager.SaveScene(scene, path))
                throw new IOException($"Failed to save scene to {path}");
            Debug.Log($"[CaveSceneBuilder] Saved {path}: \"{level.DisplayName}\", {level.Discoveries.Length} discoveries + Level Exit, spawn {level.SpawnFeet + Vector3.up * 0.95f}.");
            return path;
        }

        static void ConfigureEnvironment(CaveMeshGenerator.LevelSpec level)
        {
            // Pitch black underground: no sun, no sky, near-black ambient, thick dark fog (tinted per level).
            RenderSettings.skybox = null;
            RenderSettings.sun = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = level.AmbientColor;
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = null;
            RenderSettings.reflectionIntensity = 0.35f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = level.FogColor;
            RenderSettings.fogDensity = level.FogDensity;
        }

        static void CreateGlobalVolume()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(CaveAtmosphereSetup.ProfilePath);
            if (profile == null) profile = CaveAtmosphereSetup.GenerateProfile();

            var go = new GameObject("Global Volume");
            go.layer = 0; // Default
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 0f;
            volume.weight = 1f;
            volume.sharedProfile = profile;
        }

        static void CreateDiscoveries(CaveMeshGenerator.LevelSpec level)
        {
            var root = new GameObject("Discoveries").transform;
            foreach (CaveMeshGenerator.DiscoverySpec d in level.Discoveries)
            {
                GameObject go = Instantiate(d.PrefabPath, d.Position, Quaternion.Euler(0f, d.Yaw, 0f));
                go.transform.SetParent(root, true);
                ConfigurePoint(go, d.Id, d.Title, d.Caption, d.Radius, exitDiscovery: false);
            }
        }

        static LevelExitDoor CreateExit(CaveMeshGenerator.LevelSpec level)
        {
            GameObject go = Instantiate(CaveMeshGenerator.ExitPrefabPath, level.ExitPosition, Quaternion.Euler(0f, level.ExitYaw, 0f));
            go.name = "LevelExitDoor";
            if (!go.TryGetComponent(out LevelExitDoor door)) door = go.AddComponent<LevelExitDoor>();
            door.SetBeaconMaterial(GetOrCreateExitBeaconMaterial());
            if (PrefabUtility.IsPartOfPrefabInstance(door)) PrefabUtility.RecordPrefabInstancePropertyModifications(door);
            EditorUtility.SetDirty(door);
            ConfigurePoint(go, $"L{level.LevelNumber}_Exit", ExitTitle, ExitCaption, level.ExitDiscoveryRadius, exitDiscovery: true);
            return door;
        }

        const string ExitBeaconMatPath = "Assets/CaveExplorer/Integration/ExitBeacon.mat";

        static Material GetOrCreateExitBeaconMaterial()
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(ExitBeaconMatPath);
            if (m != null) return m;
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            Directory.CreateDirectory(Path.GetDirectoryName(ExitBeaconMatPath));
            AssetDatabase.Refresh();
            m = new Material(sh) { name = "ExitBeacon" };
            Color c = new Color(1f, 0.835f, 0.5f) * 2.5f; c.a = 1f;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            AssetDatabase.CreateAsset(m, ExitBeaconMatPath);
            AssetDatabase.SaveAssets();
            return m;
        }

        static void ConfigurePoint(GameObject go, string id, string title, string caption, float radius, bool exitDiscovery)
        {
            if (!go.TryGetComponent(out DiscoveryPoint point)) point = go.AddComponent<DiscoveryPoint>();
            point.Configure(id, title, caption, radius, exitDiscovery);
            if (PrefabUtility.IsPartOfPrefabInstance(point)) PrefabUtility.RecordPrefabInstancePropertyModifications(point);
            EditorUtility.SetDirty(point);
        }

        static void CreateReflectionProbes(CaveMeshGenerator.LevelSpec level)
        {
            // Capture the (black) cave once on load: keeps wet surfaces dark and glossy while
            // punctual torch speculars still glint off them.
            Vector3[] positions = level.ReflectionProbePositions ?? new Vector3[0];
            for (int i = 0; i < positions.Length; i++)
            {
                var go = new GameObject($"Reflection Probe {i + 1}");
                go.transform.position = positions[i];
                var probe = go.AddComponent<ReflectionProbe>();
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
                probe.size = new Vector3(18f, 7f, 18f);
                probe.boxProjection = true;
                probe.resolution = 128;
                probe.hdr = true;
                probe.intensity = 1f;
                probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
                probe.backgroundColor = Color.black;
                probe.shadowDistance = 0f;
                probe.farClipPlane = 40f;
            }
        }

        static void CreatePlayer(CaveMeshGenerator.LevelSpec level, (Material wood, Material iron, Material ember, Material particle) visuals, LevelExitDoor exitDoor)
        {
            var player = new GameObject("Player") { tag = "Player" };
            player.transform.SetPositionAndRotation(level.SpawnFeet + Vector3.up * 0.95f, Quaternion.Euler(0f, level.SpawnYaw, 0f));

            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = Vector3.zero;
            cc.stepOffset = 0.45f;
            cc.slopeLimit = 45f;
            cc.skinWidth = 0.04f;
            cc.minMoveDistance = 0f;

            // Camera (eye ~1.65 m above the feet with a centre-pivot 1.8 m capsule).
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(player.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0.72f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = CameraBackground;
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 150f;
            cam.fieldOfView = 70f;
            cam.allowHDR = true;
            camGo.AddComponent<AudioListener>();
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.volumeLayerMask = 1; // Default
            camData.renderShadows = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            // Always-on small handheld torch: warm Point Light (no cookie / spot setup).
            var torchGo = new GameObject("Handheld Torch Light");
            torchGo.transform.SetParent(camGo.transform, false);
            var torchLight = torchGo.AddComponent<Light>();
            torchLight.type = LightType.Point;
            torchGo.AddComponent<UniversalAdditionalLightData>();

            var fpc = player.AddComponent<FirstPersonController>();
            var flashlight = player.AddComponent<FlashlightController>();
            flashlight.Initialize(torchLight, camGo.transform);
            flashlight.SetVisualAssets(visuals.wood, visuals.iron, visuals.ember, visuals.particle);

            var torches = player.AddComponent<TorchPlacementSystem>();
            var ground = AssetDatabase.LoadAssetAtPath<GameObject>(CaveMeshGenerator.Prefabs + "Torch_GroundPole.prefab");
            var wall = AssetDatabase.LoadAssetAtPath<GameObject>(CaveMeshGenerator.Prefabs + "Torch_WallMount.prefab");
            if (ground == null || wall == null) Debug.LogWarning("[CaveSceneBuilder] Torch prefab(s) missing; procedural fallback torches will be used.");
            var container = new GameObject("Placed Torches").transform;
            torches.SetPrefabs(ground, wall, container);
            torches.SetFireParticleMaterial(visuals.particle);

            var discovery = player.AddComponent<DiscoverySystem>();
            discovery.SetPlayer(player.transform);
            var audio = player.AddComponent<CaveAudioManager>();
            var hud = player.AddComponent<CaveHUDController>();
            var bootstrap = player.AddComponent<CaveGameBootstrap>();
            bootstrap.ConfigureLevelInfo(level.LevelNumber, level.DisplayName);

            if (exitDoor != null)
            {
                exitDoor.SetPlayer(player.transform);
                SetRefs(exitDoor, ("player", player.transform));
                if (PrefabUtility.IsPartOfPrefabInstance(exitDoor)) PrefabUtility.RecordPrefabInstancePropertyModifications(exitDoor);
            }

            // Serialize all cross-references explicitly so nothing depends on runtime discovery.
            SetRefs(fpc, ("cameraTransform", camGo.transform));
            SetRefs(flashlight, ("torchLight", torchLight), ("followCamera", camGo.transform),
                ("woodMaterial", visuals.wood), ("ironMaterial", visuals.iron), ("emberMaterial", visuals.ember), ("particleMaterial", visuals.particle));
            SetRefs(torches, ("playerCamera", camGo.transform), ("playerController", fpc),
                ("groundTorchPrefab", ground), ("wallTorchPrefab", wall), ("torchContainer", container), ("fireParticleMaterial", visuals.particle));
            SetRefs(discovery, ("player", player.transform));
            SetRefs(bootstrap, ("firstPerson", fpc), ("flashlight", flashlight), ("torchPlacement", torches),
                ("discoverySystem", discovery), ("audioManager", audio), ("hud", hud), ("exitDoor", exitDoor));
        }

        static T LoadRequired<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) Debug.LogWarning($"[CaveSceneBuilder] Missing {typeof(T).Name} at {path}; fallback will be used.");
            return asset;
        }

        static void SetRefs(Object target, params (string field, Object value)[] refs)
        {
            var so = new SerializedObject(target);
            foreach (var (field, value) in refs)
            {
                SerializedProperty p = so.FindProperty(field);
                if (p == null)
                {
                    Debug.LogWarning($"[CaveSceneBuilder] {target.GetType().Name}.{field} not found.");
                    continue;
                }
                p.objectReferenceValue = value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Saved URP particle material so the shader and its additive variant survive build stripping.</summary>
        static Material GetOrCreateFireMaterial()
        {
            Texture2D glow = GetOrCreateGlowTexture();
            Shader shader = Shader.Find(ParticleShaderName);
            if (shader == null) throw new System.InvalidOperationException($"Shader '{ParticleShaderName}' not found.");

            var mat = AssetDatabase.LoadAssetAtPath<Material>(FireMaterialPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "TorchFireParticles" };
                AssetDatabase.CreateAsset(mat, FireMaterialPath);
            }
            mat.shader = shader;
            TorchLightFlicker.ConfigureGlowMaterial(mat, glow);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssetIfDirty(mat);
            return mat;
        }

        static Texture2D GetOrCreateGlowTexture()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(GlowTexturePath);
            if (existing != null) return existing;

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half, dy = (y - half) / half;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    a = a * a * (3f - 2f * a);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            File.WriteAllBytes(Path.GetFullPath(GlowTexturePath), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(GlowTexturePath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(GlowTexturePath);
            importer.textureType = TextureImporterType.Default;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.sRGBTexture = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(GlowTexturePath);
        }

        static GameObject Instantiate(string prefabPath, Vector3 position, Quaternion rotation)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) throw new FileNotFoundException($"Prefab not found: {prefabPath}");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = Vector3.one;
            return go;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
