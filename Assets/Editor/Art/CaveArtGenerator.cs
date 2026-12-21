using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace CaveExplorer.Editor
{
    public static class CaveArtGenerator
    {
        public const string Root = "Assets/CaveExplorer/Art";
        public const string CookiePath = Root + "/Textures/FlashlightCookie.png";
        const int N = 512;
        internal static readonly string[] Names = {
            "CaveRock_Wet", "CaveFloor_Gravel", "AgedWood", "RustedIron", "Crystal_Amethyst",
            "AncientStone", "FossilBone", "CaveWater", "BiolumMushroom", "TorchFlame_Ember"
        };
        static readonly float[] Bump = { 4.6f, 4, 2.5f, 2.3f, .75f, 3, 1.7f, 1.3f, 1.4f, 4 };
        static readonly Color[] Glow = {
            Color.black, Color.black, Color.black, Color.black, new(.014f,.005f,.037f),
            Color.black, Color.black, Color.black, new(.002f,.036f,.025f), new(7,1.4f,.18f)
        };

        [MenuItem("Cave Explorer/Generate Stage 1 Art")]
        public static void GenerateAll()
        {
            GenerateMaterials();
            CaveMeshGenerator.GenerateAll();
            CaveAtmosphereSetup.GenerateProfile();
            CaveAtmosphereSetup.ConfigureURPForDynamicShadows();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Cave Explorer art generation complete.");
        }

        // Integer-period lattice noise. Every octave, domain warp and cell ID wraps at the tile edge.
        static float Hash(int x, int y, int nx, int ny, int seed = 0)
        {
            unchecked
            {
                uint h = (uint)((x % nx + nx) % nx) * 0x9e3779b1u ^ (uint)((y % ny + ny) % ny) * 0x85ebca6bu ^ (uint)seed * 0xc2b2ae35u;
                h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; h *= 0x846ca68bu;
                return (h ^ (h >> 16)) / 4294967296f;
            }
        }
        static float Noise(float u, float v, int nx, int ny)
        {
            u *= nx; v *= ny;
            int x = FloorToInt(u), y = FloorToInt(v);
            float a = SmoothStep(0, 1, u - x), b = SmoothStep(0, 1, v - y);
            return Lerp(Lerp(Hash(x, y, nx, ny), Hash(x + 1, y, nx, ny), a),
                        Lerp(Hash(x, y + 1, nx, ny), Hash(x + 1, y + 1, nx, ny), a), b);
        }
        static float Fractal(float u, float v, int x, int y) =>
            .48f * Noise(u, v, x, y) + .27f * Noise(u, v, 2 * x, 2 * y) + .16f * Noise(u, v, 4 * x, 4 * y) + .09f * Noise(u, v, 8 * x, 8 * y);

        static float Cells(float u, float v, int nx, int ny, out float id, out float radius)
        {
            u *= nx; v *= ny;
            int x = FloorToInt(u), y = FloorToInt(v);
            float first = 10, second = 10;
            id = 0;
            for (int i = x - 1; i <= x + 1; i++)
                for (int j = y - 1; j <= y + 1; j++)
                {
                    float a = u - i - .13f - .74f * Hash(i, j, nx, ny, 1), b = v - j - .13f - .74f * Hash(i, j, nx, ny, 2);
                    float d = a * a + b * b;
                    if (d < first) { second = first; first = d; id = Hash(i, j, nx, ny, 3); }
                    else second = Min(second, d);
                }
            radius = Sqrt(first);
            return Sqrt(second) - radius;
        }

        static Color RGB(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        static Color Mix(int lo, int hi, float t) => Color.Lerp(RGB(lo), RGB(hi), t);
        static float Ramp(float a, float b, float v) => SmoothStep(0, 1, (v - a) / (b - a));

        static void Sample(int k, float u, float v, out Color color, out float h, out Color mask)
        {
            float cloud = Fractal(u, v, 4, 5), grit = Fractal(u + .34f, v, 32, 32), dust = Noise(u, v, 236, 236) - .5f;
            float x = u + .055f * (cloud - .5f) + .012f * (grit - .5f);
            float y = v + .08f * (Fractal(u + .45f, v, 5, 3) - .5f) + .009f * (grit - .5f);
            float grain = grit - .5f + .43f * dust, metal = 0, gloss = .4f;
            switch (k)
            {
                case 0:
                    float seam = Cells(x, y, 6, 13, out float slab, out _);
                    float layers = Fractal(x, y, 6, 53);
                    float crack = 1 - Ramp(.006f, .095f, seam);
                    float vein = Ramp(.69f, .78f, layers);
                    h = .31f * slab + .42f * layers + .17f * grain - .19f * crack + .08f * vein;
                    color = Mix(0x26262a, 0x928d7d, .29f * cloud + .22f * slab + .34f * layers + .38f * grain - .28f * crack + .23f * vein);
                    gloss = .38f + .4f * cloud - .22f * grain - .15f * crack;
                    break;
                case 1:
                    float rim = Cells(x, y, 44, 44, out float stone, out float r);
                    float bed = Ramp(.29f, .66f, cloud + .26f * grain);
                    float pebble = Ramp(0, .15f, rim) * Ramp(.61f, .05f, r) * Ramp(.32f, .76f, stone) * bed;
                    float edge = Cells(x, y, 17, 21, out float chip, out float distance);
                    float shale = Ramp(.05f, .24f, edge) * Ramp(.6f, .22f, distance) * Ramp(.55f, .84f, chip);
                    h = .43f * cloud + .24f * grain + .23f * pebble + .21f * shale;
                    color = Mix(0x211e1b, 0x958572, .57f * cloud + .17f * grit + .41f * grain + .32f * pebble + .18f * shale);
                    gloss = .29f + .26f * cloud - .1f * pebble;
                    break;
                case 2:
                    float fibre = Fractal(x + .016f * Noise(u, v, 7, 4), v, 57, 3);
                    float splits = Ramp(.63f, .75f, Noise(x, v, 113, 5));
                    h = .53f * fibre + .13f * grain - .17f * splits;
                    color = Mix(0x261b16, 0xb18f64, .95f * fibre + .28f * (cloud - .5f) - .26f * splits + .21f * grain);
                    gloss = .24f + .18f * fibre;
                    break;
                case 3:
                    float oxide = Ramp(.41f, .57f, cloud + .47f * grain);
                    metal = .87f - .77f * oxide;
                    gloss = .57f - .29f * oxide + .13f * grain;
                    h = .19f * oxide + .29f * grain;
                    color = Color.Lerp(Mix(0x252729, 0x767676, grit), Mix(0x42241b, 0xb16632, grit + grain), oxide);
                    break;
                case 4:
                    float split = Cells(x, y, 9, 4, out float shard, out _);
                    h = .12f * shard + .055f * grain;
                    color = Mix(0x391560, 0x8ae7ee, Ramp(.28f, .85f, cloud + .23f * (shard - .5f)) * .78f + .19f * (1 - Ramp(0, .03f, split)));
                    gloss = .86f + .12f * grit;
                    break;
                case 5:
                    float moss = Ramp(.57f, .69f, cloud + .42f * grain);
                    h = .31f * cloud + .25f * grain + .09f * moss;
                    color = Color.Lerp(Mix(0x28292d, 0x79756b, grit + .53f * grain), RGB(0x565732), moss);
                    gloss = .44f - .24f * moss;
                    break;
                case 6:
                    float pores = Ramp(.61f, .8f, Noise(x, y, 105, 54));
                    h = .22f * grit + .12f * grain - .15f * pores;
                    color = Mix(0x705135, 0xdecfa6, .19f + .67f * cloud + .31f * grain - .3f * pores);
                    gloss = .28f + .15f * grit;
                    break;
                case 7:
                    h = .38f * Fractal(x, y, 6, 25) + .23f * Fractal(y, x, 4, 17);
                    color = Mix(0x06151b, 0x173839, cloud);
                    gloss = .93f + .06f * grit;
                    break;
                case 8:
                    float fleck = Ramp(.64f, .78f, grit + .14f * dust);
                    h = .25f * cloud + .12f * grain + .08f * fleck;
                    color = Mix(0x103130, 0x69b598, .5f * cloud + .2f * grain + .41f * fleck);
                    gloss = .58f + .2f * cloud;
                    break;
                default:
                    float fissure = 1 - Ramp(.03f, .23f, Cells(x, y, 8, 9, out _, out _));
                    color = Mix(0x271412, 0xffaf33, .22f * grit + .9f * fissure + .21f * grain);
                    h = .27f * grain - .38f * fissure;
                    break;
            }
            mask = new Color(metal, 0, 0, gloss);
        }

        static Texture2D Write(string name, Color32[] pixels, bool normal = false, bool srgb = false, bool cookie = false)
        {
            string path = Root + "/Textures/" + name + ".png";
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false, true);
            t.SetPixels32(pixels);
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = srgb;
            importer.wrapMode = cookie ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.anisoLevel = 4;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        public static void GenerateMaterials()
        {
            foreach (string dir in new[] { "Textures", "Materials", "Meshes", "Prefabs/Discoveries" })
                Directory.CreateDirectory(Root + "/" + dir);
            AssetDatabase.Refresh();
            var albedo = new Color32[N * N];
            var normal = new Color32[N * N];
            var packed = new Color32[N * N];
            var height = new float[N * N];
            float H(int x, int y) => height[(x + N) % N + N * ((y + N) % N)];
            for (int k = 0; k < Names.Length; k++)
            {
                string name = Names[k];
                for (int i = 0; i < N * N; i++)
                {
                    Sample(k, (i % N) / (float)N, (i / N) / (float)N, out var c, out height[i], out var m);
                    albedo[i] = c;
                    packed[i] = m;
                }
                for (int i = 0; i < N * N; i++)
                {
                    int x = i % N, y = i / N;
                    Vector3 n = new Vector3(H(x - 1, y) - H(x + 1, y), H(x, y - 1) - H(x, y + 1), 1 / Bump[k]).normalized;
                    normal[i] = new Color(.5f + .5f * n.x, .5f + .5f * n.y, .5f + .5f * n.z);
                }
                var diffuse = Write(name + "_Albedo", albedo, srgb: true);
                var bump = Write(name + "_Normal", normal, normal: true);
                var mask = Write(name + "_MetallicSmoothness", packed);
                string path = Root + "/Materials/" + name + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!mat)
                {
                    mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    AssetDatabase.CreateAsset(mat, path);
                }
                mat.SetTexture("_BaseMap", diffuse);
                mat.SetTexture("_BumpMap", bump);
                mat.SetTexture("_MetallicGlossMap", mask);
                mat.SetFloat("_Smoothness", 1);
                mat.EnableKeyword("_NORMALMAP");
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                if (Glow[k] != Color.black)
                {
                    mat.SetTexture("_EmissionMap", k == 9 ? diffuse : null);
                    mat.SetColor("_EmissionColor", Glow[k]);
                    mat.EnableKeyword("_EMISSION");
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
                }
                if (k == 4)
                {
                    mat.SetColor("_BaseColor", new Color(1, 1, 1, .78f));
                    mat.SetFloat("_Surface", 1);
                    mat.SetFloat("_ZWrite", 0);
                    mat.SetInt("_SrcBlend", (int)BlendMode.One);
                    mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                    mat.SetOverrideTag("RenderType", "Transparent");
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                    mat.renderQueue = (int)RenderQueue.Transparent;
                    mat.SetShaderPassEnabled("ShadowCaster", false);
                }
                EditorUtility.SetDirty(mat);
            }
            for (int i = 0; i < N * N; i++)
            {
                float x = (i % N + .5f) / N * 2 - 1, y = (i / N + .5f) / N * 2 - 1;
                float r = Sqrt(x * x + y * y);
                float beam = (.33f + .65f * Exp(-9 * r * r) + .09f * Exp(-310 * Pow(r - .65f, 2))
                    + .012f * Cos(58 * r)) * (1 - Ramp(.69f, .995f, r));
                albedo[i] = new Color(beam, beam, beam, beam);
            }
            Write("FlashlightCookie", albedo, cookie: true);
            AssetDatabase.SaveAssets();
        }
    }
}
