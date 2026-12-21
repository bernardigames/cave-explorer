using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CaveExplorer.Editor
{
    /// <summary>
    /// Builds the Milestone 1 walkable prototype: a 50 m checkerboard floor, a dozen colored
    /// cubes to walk around and bump into, a first-person Player and a shadow-casting sun.
    /// Idempotent: every run regenerates the scene from scratch and reuses generated assets.
    /// Batchmode: -executeMethod CaveExplorer.Editor.PrototypeSceneBuilder.BuildPrototypeScene
    /// </summary>
    public static class PrototypeSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string GeneratedRoot = "Assets/Prototype";
        private const string MaterialsFolder = GeneratedRoot + "/Materials";
        private const string TexturesFolder = GeneratedRoot + "/Textures";
        private const string CheckerTexturePath = TexturesFolder + "/FloorChecker.png";
        private const string PipelineAssetPath = "Assets/Settings/PC_RPAsset.asset";
        private const string LitShaderName = "Universal Render Pipeline/Lit";

        private const float FloorSize = 50f;

        private struct CubeSpec
        {
            public string Name;
            public Vector3 Position; // x/z centre on the floor; y is ignored (cube rests on the floor)
            public Vector3 Size;
            public float Yaw;
            public Color Color;

            public CubeSpec(string name, float x, float z, Vector3 size, float yaw, Color color)
            {
                Name = name;
                Position = new Vector3(x, 0f, z);
                Size = size;
                Yaw = yaw;
                Color = color;
            }
        }

        // All cubes are at least ~4 m from the spawn point (0, 1, 0).
        private static readonly CubeSpec[] Cubes =
        {
            new CubeSpec("Cube_Red",      5f,   6f, new Vector3(2f, 1f, 2f),     0f, new Color(0.85f, 0.22f, 0.20f)),
            new CubeSpec("Cube_Orange",  -6f,   5f, new Vector3(3f, 2f, 3f),    15f, new Color(0.95f, 0.55f, 0.15f)),
            new CubeSpec("Cube_Yellow",   9f,  -4f, new Vector3(1.5f, 3f, 1.5f), 30f, new Color(0.95f, 0.85f, 0.20f)),
            new CubeSpec("Cube_Green",   -4f,  -7f, new Vector3(4f, 0.5f, 4f),   0f, new Color(0.30f, 0.70f, 0.30f)),
            new CubeSpec("Cube_Teal",    12f,  10f, new Vector3(2.5f, 4f, 2.5f), 45f, new Color(0.15f, 0.65f, 0.65f)),
            new CubeSpec("Cube_Blue",   -12f,  -2f, new Vector3(2f, 6f, 2f),     0f, new Color(0.20f, 0.40f, 0.85f)),
            new CubeSpec("Cube_Purple",   0f,  14f, new Vector3(8f, 2.5f, 1f),   0f, new Color(0.55f, 0.30f, 0.80f)),
            new CubeSpec("Cube_Pink",    -9f,  12f, new Vector3(1f, 1f, 1f),    20f, new Color(0.95f, 0.45f, 0.70f)),
            new CubeSpec("Cube_White",    6f, -12f, new Vector3(5f, 1.5f, 3f),  -10f, new Color(0.90f, 0.90f, 0.88f)),
            new CubeSpec("Cube_Grey",   -15f, -14f, new Vector3(3f, 8f, 3f),     0f, new Color(0.45f, 0.45f, 0.48f)),
            new CubeSpec("Cube_Brown",   16f,  -9f, new Vector3(2f, 2f, 6f),    60f, new Color(0.50f, 0.33f, 0.20f)),
        };

        [MenuItem("Cave Explorer/Build Prototype Scene")]
        public static void BuildPrototypeScene()
        {
            EnsureFolder(GeneratedRoot);
            EnsureFolder(MaterialsFolder);
            EnsureFolder(TexturesFolder);
            EnsureFolder("Assets/Scenes");

            EnsureUrpAssigned();

            Shader lit = Shader.Find(LitShaderName);
            if (lit == null)
            {
                throw new System.InvalidOperationException(
                    $"Shader '{LitShaderName}' not found. Is com.unity.render-pipelines.universal installed?");
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            ConfigureEnvironment();
            CreateSun();
            CreateFloor(lit);
            CreateCubes(lit);
            CreatePlayer();

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                throw new IOException($"Failed to save scene to {ScenePath}");
            }

            EnsureSceneInBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[PrototypeSceneBuilder] Built {ScenePath}: floor {FloorSize}x{FloorSize} m, {Cubes.Length} cubes, Player at (0, 1, 0).");
        }

        private static void EnsureUrpAssigned()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(PipelineAssetPath);
            if (pipeline == null)
            {
                Debug.LogWarning($"[PrototypeSceneBuilder] {PipelineAssetPath} not found; leaving render pipeline settings unchanged.");
                return;
            }

            if (GraphicsSettings.defaultRenderPipeline == null)
            {
                GraphicsSettings.defaultRenderPipeline = pipeline;
                Debug.Log($"[PrototypeSceneBuilder] Assigned {PipelineAssetPath} as the default render pipeline.");
            }
        }

        private static void ConfigureEnvironment()
        {
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            // Trilight ambient works without a lighting bake, so shadows read clearly but are never pitch black.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.62f, 0.75f);
            RenderSettings.ambientEquatorColor = new Color(0.40f, 0.42f, 0.45f);
            RenderSettings.ambientGroundColor = new Color(0.20f, 0.19f, 0.17f);
            RenderSettings.fog = false;
        }

        private static void CreateSun()
        {
            var go = new GameObject("Directional Light");
            go.transform.SetPositionAndRotation(new Vector3(0f, 10f, 0f), Quaternion.Euler(50f, -35f, 0f));
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.96f, 0.88f);
            light.intensity = 1.3f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.9f;
            light.shadowBias = 0.05f;
            light.shadowNormalBias = 0.4f;
            RenderSettings.sun = light;
        }

        private static void CreateFloor(Shader lit)
        {
            Texture2D checker = GetOrCreateCheckerTexture();
            Material mat = GetOrCreateMaterial("Floor_Checker", lit, Color.white);
            mat.SetTexture("_BaseMap", checker);
            mat.mainTexture = checker;
            // Unity's plane is 10x10 units; texture holds 2x2 checks, so tiling 25 => 1 m checks over 50 m.
            float tiling = FloorSize / 2f;
            mat.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
            mat.mainTextureScale = new Vector2(tiling, tiling);
            mat.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(mat);

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.position = Vector3.zero;
            floor.transform.localScale = new Vector3(FloorSize / 10f, 1f, FloorSize / 10f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = mat;
            GameObjectUtility.SetStaticEditorFlags(floor, StaticEditorFlags.BatchingStatic);
        }

        private static void CreateCubes(Shader lit)
        {
            var parent = new GameObject("Obstacles").transform;
            foreach (CubeSpec spec in Cubes)
            {
                Material mat = GetOrCreateMaterial(spec.Name, lit, spec.Color);

                GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube); // includes a BoxCollider
                cube.name = spec.Name;
                cube.transform.SetParent(parent, false);
                cube.transform.localPosition = new Vector3(spec.Position.x, spec.Size.y * 0.5f, spec.Position.z);
                cube.transform.localRotation = Quaternion.Euler(0f, spec.Yaw, 0f);
                cube.transform.localScale = spec.Size;
                cube.GetComponent<MeshRenderer>().sharedMaterial = mat;
                GameObjectUtility.SetStaticEditorFlags(cube, StaticEditorFlags.BatchingStatic);
            }
        }

        private static void CreatePlayer()
        {
            var player = new GameObject("Player");
            player.transform.SetPositionAndRotation(new Vector3(0f, 1f, 0f), Quaternion.identity);

            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = Vector3.zero; // capsule spans y 0.1..1.9 world; settles onto the floor on first frame
            cc.slopeLimit = 45f;
            cc.stepOffset = 0.35f;
            cc.skinWidth = 0.05f;

            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            cameraGo.transform.SetParent(player.transform, false);
            cameraGo.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            cameraGo.transform.localRotation = Quaternion.identity;
            var cam = cameraGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 500f;
            cam.fieldOfView = 70f;
            cameraGo.AddComponent<AudioListener>();

            var fpc = player.AddComponent<FirstPersonController>();
            var so = new SerializedObject(fpc);
            so.FindProperty("cameraTransform").objectReferenceValue = cameraGo.transform;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Material GetOrCreateMaterial(string name, Shader shader, Color color)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", color);
            mat.color = color;
            mat.SetFloat("_Smoothness", 0.3f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D GetOrCreateCheckerTexture()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(CheckerTexturePath);
            if (existing != null)
            {
                return existing;
            }

            const int size = 256;
            const int half = size / 2;
            const int line = 3;
            var light = new Color32(200, 200, 196, 255);
            var dark = new Color32(120, 122, 126, 255);
            var grid = new Color32(60, 62, 66, 255);

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool onLine = (x % half) < line || (y % half) < line;
                    bool isLight = ((x / half) + (y / half)) % 2 == 0;
                    pixels[y * size + x] = onLine ? grid : (isLight ? light : dark);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();

            File.WriteAllBytes(Path.GetFullPath(CheckerTexturePath), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(CheckerTexturePath, ImportAssetOptions.ForceSynchronousImport);

            var importer = (TextureImporter)AssetImporter.GetAtPath(CheckerTexturePath);
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.mipmapEnabled = true;
            importer.sRGBTexture = true;
            importer.SaveAndReimport();

            return AssetDatabase.LoadAssetAtPath<Texture2D>(CheckerTexturePath);
        }

        private static void EnsureSceneInBuildSettings(string scenePath)
        {
            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes
                .Where(s => s.path != scenePath)
                .ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string leaf = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
