using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CaveExplorer
{
    /// <summary>
    /// Realistic fire lighting for a torch: multi-octave Perlin flicker on a shadow-casting
    /// URP point light, subtle warm colour temperature shifts, 1-2cm flame jitter so shadows
    /// dance, and a lightweight runtime flame + ember particle system at the flame anchor.
    /// Works on pre-placed scene torches (auto-discovers/creates its Light) or via <see cref="Configure"/>.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class TorchLightFlicker : MonoBehaviour
    {
        [Header("References (auto-found if empty)")]
        [SerializeField] private Light torchLight;
        [Tooltip("Flame position. Defaults to child 'LightAnchor'/'FlameAnchor', else the light's transform.")]
        [SerializeField] private Transform flameAnchor;
        [Tooltip("Optional particle material override (otherwise a soft glow material is generated).")]
        [SerializeField] private Material particleMaterial;

        [Header("Light")]
        [Tooltip("URP point intensity. ~22-32 gives a clear warm pool of light in a pitch-black cave.")]
        [SerializeField] private float baseIntensity = 26f;
        [SerializeField] private float range = 16f;
        [SerializeField] private Color fireColor = new Color(1f, 0.608f, 0.259f); // #FF9B42
        [Tooltip("Hotter/yellower tint blended in on intensity peaks.")]
        [SerializeField] private Color hotColor = new Color(1f, 0.72f, 0.38f);
        [Tooltip("Cooler/redder tint blended in on intensity dips.")]
        [SerializeField] private Color emberColor = new Color(1f, 0.5f, 0.2f);
        [SerializeField] private float shadowStrength = 0.88f;

        [Header("Flicker")]
        [Tooltip("Fractional intensity variation (0.18 = +/-18%).")]
        [SerializeField] private float flickerAmount = 0.18f;
        [SerializeField] private float flickerSpeed = 1f;
        [Tooltip("Max flame position jitter in metres.")]
        [SerializeField] private float positionJitter = 0.015f;

        [Header("Particles")]
        [SerializeField] private bool spawnParticles = true;

        private static Material sharedGlowMaterial;
        private static Texture2D sharedGlowTexture;

        private Vector3 lightRestLocalPos;
        private float seed;
        private bool configured;

        public Light TorchLight => torchLight;

        /// <summary>Explicit setup used by <see cref="TorchPlacementSystem"/>.</summary>
        public void Configure(Light light, Transform anchor)
        {
            torchLight = light;
            flameAnchor = anchor;
            configured = false;
            Setup();
        }

        /// <summary>Explicit setup with light tuning and an optional saved particle material.</summary>
        public void Configure(Light light, Transform anchor, float intensity, float lightRange, Color color, Material particleMat)
        {
            baseIntensity = intensity;
            range = lightRange;
            fireColor = color;
            if (particleMat != null) particleMaterial = particleMat;
            Configure(light, anchor);
        }

        private void Awake()
        {
            seed = Random.Range(0f, 500f);
        }

        private void Start()
        {
            Setup();
        }

        private void Setup()
        {
            if (configured) return;
            configured = true;

            if (flameAnchor == null)
            {
                flameAnchor = FindDeepChild(transform, "LightAnchor") ?? FindDeepChild(transform, "FlameAnchor");
            }

            if (torchLight == null) torchLight = GetComponentInChildren<Light>();
            if (torchLight == null)
            {
                GameObject go = new GameObject("TorchLight");
                Transform parent = flameAnchor != null ? flameAnchor : transform;
                go.transform.SetParent(parent, false);
                go.transform.localPosition = flameAnchor != null ? Vector3.zero : Vector3.up * 0.6f;
                torchLight = go.AddComponent<Light>();
            }

            if (flameAnchor == null) flameAnchor = torchLight.transform;

            ConfigureLight(torchLight, baseIntensity, range, fireColor, shadowStrength);
            lightRestLocalPos = torchLight.transform.localPosition;

            if (spawnParticles && flameAnchor.GetComponentInChildren<ParticleSystem>() == null)
            {
                CreateFireParticles(flameAnchor);
            }
        }

        /// <summary>Applies the standard realtime soft-shadow point light setup.</summary>
        public static void ConfigureLight(Light light, float intensity, float range, Color color, float shadowStrength)
        {
            light.type = LightType.Point;
            light.intensity = intensity;
            light.range = range;
            light.color = color;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = shadowStrength;
            light.shadowBias = 0.05f;
            light.shadowNormalBias = 0.4f;
            light.shadowNearPlane = 0.1f;
            light.renderMode = LightRenderMode.ForcePixel;
#if UNITY_EDITOR
            light.lightmapBakeType = LightmapBakeType.Realtime;
#endif

            if (!light.TryGetComponent(out UniversalAdditionalLightData data))
            {
                data = light.gameObject.AddComponent<UniversalAdditionalLightData>();
            }
            data.usePipelineSettings = false;
            data.softShadowQuality = SoftShadowQuality.Medium;
            // Point lights use 6 cubemap faces in the shared additional-light shadow atlas; the Low tier
            // keeps many torches from overflowing it (the flashlight stays on High). URP only allows
            // changing the tier in Play mode.
            if (Application.isPlaying)
                data.additionalLightsShadowResolutionTier = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow;
        }

        private void Update()
        {
            if (torchLight == null) return;

            float t = Time.time * flickerSpeed + seed;
            // Three octaves: slow breathing, mid flutter, fast crackle.
            float n = (Mathf.PerlinNoise(t * 1.3f, seed) - 0.5f) * 1.1f
                    + (Mathf.PerlinNoise(t * 4.7f, seed + 17.3f) - 0.5f) * 0.6f
                    + (Mathf.PerlinNoise(t * 13.1f, seed + 41.9f) - 0.5f) * 0.3f;
            n = Mathf.Clamp(n, -1f, 1f);

            torchLight.intensity = baseIntensity * (1f + n * flickerAmount * 1.6f);

            Color tint = n >= 0f ? Color.Lerp(fireColor, hotColor, n) : Color.Lerp(fireColor, emberColor, -n);
            torchLight.color = tint;

            float jx = Mathf.PerlinNoise(t * 3.1f, seed + 3.3f) - 0.5f;
            float jy = Mathf.PerlinNoise(seed + 7.7f, t * 3.7f) - 0.5f;
            float jz = Mathf.PerlinNoise(t * 2.9f, seed + 11.1f) - 0.5f;
            torchLight.transform.localPosition = lightRestLocalPos + new Vector3(jx, jy * 1.4f, jz) * (positionJitter * 2f);
        }

        private void CreateFireParticles(Transform anchor)
        {
            Material mat = particleMaterial != null ? particleMaterial : GetGlowMaterial();

            // Flame body.
            GameObject flameGo = new GameObject("FireParticles");
            flameGo.transform.SetParent(anchor, false);
            // World-aligned so the -90° cone below always points world-up, even on a tilted wall torch.
            flameGo.transform.rotation = Quaternion.identity;
            ParticleSystem flame = flameGo.AddComponent<ParticleSystem>();
            flame.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = flame.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.18f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.35f, 0.9f), new Color(1f, 0.5f, 0.15f, 0.8f));
            main.gravityModifier = -0.25f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 40;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            var emission = flame.emission;
            emission.rateOverTime = 30f;

            var shape = flame.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = 0.03f;
            shape.rotation = new Vector3(-90f, 0f, 0f); // emit world-up (emitter transform is world-aligned)

            var col = flame.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.85f, 0.5f), 0f), new GradientColorKey(new Color(1f, 0.45f, 0.12f), 0.5f), new GradientColorKey(new Color(0.6f, 0.12f, 0.03f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.12f), new GradientAlphaKey(0.5f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);

            var size = flame.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.15f)));

            var noise = flame.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 2.5f;
            noise.scrollSpeed = 1.2f;

            ConfigureRenderer(flameGo.GetComponent<ParticleSystemRenderer>(), mat);
            flame.Play();

            // Sparse rising embers.
            GameObject emberGo = new GameObject("EmberParticles");
            emberGo.transform.SetParent(anchor, false);
            emberGo.transform.rotation = Quaternion.identity;
            ParticleSystem embers = emberGo.AddComponent<ParticleSystem>();
            embers.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var em = embers.main;
            em.loop = true;
            em.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 2.2f);
            em.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
            em.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.02f);
            em.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.7f, 0.3f, 1f), new Color(1f, 0.4f, 0.1f, 1f));
            em.gravityModifier = -0.05f;
            em.simulationSpace = ParticleSystemSimulationSpace.World;
            em.maxParticles = 20;

            var ee = embers.emission;
            ee.rateOverTime = 4f;

            var es = embers.shape;
            es.shapeType = ParticleSystemShapeType.Sphere;
            es.radius = 0.04f;

            var ecol = embers.colorOverLifetime;
            ecol.enabled = true;
            Gradient eg = new Gradient();
            eg.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.8f, 0.4f), 0f), new GradientColorKey(new Color(1f, 0.3f, 0.05f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            ecol.color = new ParticleSystem.MinMaxGradient(eg);

            var en = embers.noise;
            en.enabled = true;
            en.strength = 0.6f;
            en.frequency = 1.2f;

            ConfigureRenderer(emberGo.GetComponent<ParticleSystemRenderer>(), mat);
            embers.Play();
        }

        private static void ConfigureRenderer(ParticleSystemRenderer r, Material mat)
        {
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingFudge = 0f;
        }

        private static Material GetGlowMaterial()
        {
            if (sharedGlowMaterial != null) return sharedGlowMaterial;

            Texture2D tex = GetGlowTexture();
            Shader urp = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (urp != null)
            {
                Material m = new Material(urp) { name = "TorchGlow_Runtime" };
                ConfigureGlowMaterial(m, tex);
                sharedGlowMaterial = m;
                return m;
            }

            Shader sprites = Shader.Find("Sprites/Default");
            if (sprites == null) sprites = Shader.Find("Universal Render Pipeline/Unlit");
            Material fallback = new Material(sprites) { name = "TorchGlow_Runtime" };
            fallback.mainTexture = tex;
            sharedGlowMaterial = fallback;
            return fallback;
        }

        /// <summary>
        /// Configures a URP Particles/Unlit material for additive transparent fire. Shared by the runtime
        /// fallback and the editor scene builder (which saves it as an asset so the shader survives stripping).
        /// </summary>
        public static void ConfigureGlowMaterial(Material m, Texture tex)
        {
            // Transparent + additive blending.
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_ColorMode", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.EnableKeyword("_BLENDMODE_ADD");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetOverrideTag("RenderType", "Transparent");
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (tex != null) m.mainTexture = tex;
        }

        /// <summary>Soft radial glow sprite used by fire particles (runtime-generated).</summary>
        public static Texture2D GetGlowTexture()
        {
            if (sharedGlowTexture != null) return sharedGlowTexture;
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "TorchGlowTex_Runtime",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            Color[] px = new Color[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a); // smoothstep falloff
                    px[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            sharedGlowTexture = tex;
            return tex;
        }

        internal static Transform FindDeepChild(Transform root, string name)
        {
            foreach (Transform child in root)
            {
                if (child.name == name) return child;
                Transform found = FindDeepChild(child, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
