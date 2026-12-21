using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Serialization;

namespace CaveExplorer
{
    /// <summary>
    /// The player's handheld small torch (class name kept for existing scene/builder references).
    /// Always lit — there is no toggle. Drives a warm, softly flickering, shadow-casting URP point light
    /// and a small first-person torch model (wood handle, iron collar, glowing ember tip, compact flame
    /// and ember particles) held in the lower-right of the view with rotational lag, sway and walk bob.
    /// The model never casts shadows, has no colliders and sits on the Ignore Raycast layer, so it can't
    /// shadow the view or block torch-placement raycasts.
    /// </summary>
    public class FlashlightController : MonoBehaviour
    {
        private const string RigName = "HandheldTorch";

        [Header("References")]
        [FormerlySerializedAs("spotLight")]
        [SerializeField] private Light torchLight;
        [SerializeField] private Transform followCamera;

        [Header("Visual Assets (optional, fallbacks generated)")]
        [SerializeField] private Material woodMaterial;      // AgedWood.mat
        [SerializeField] private Material ironMaterial;      // RustedIron.mat
        [SerializeField] private Material emberMaterial;     // TorchFlame_Ember.mat
        [SerializeField] private Material particleMaterial;  // TorchFireParticles.mat

        [Header("Light")]
        [SerializeField] private float intensity = 5.5f;
        [SerializeField] private float range = 6.0f;
        [SerializeField] private Color fireColor = new Color(1f, 0.643f, 0.294f);   // #FFA44B
        [Tooltip("Hotter/yellower amber blended in on intensity peaks.")]
        [SerializeField] private Color hotColor = new Color(1f, 0.74f, 0.42f);
        [Tooltip("Deeper ember orange blended in on intensity dips.")]
        [SerializeField] private Color emberColor = new Color(1f, 0.52f, 0.2f);
        [SerializeField] private float shadowStrength = 0.9f;
        [Tooltip("Fractional intensity flicker (0.1 = +/-10%).")]
        [SerializeField] private float flickerAmount = 0.1f;
        [SerializeField] private float flickerSpeed = 1f;
        [Tooltip("Max light position jitter in metres (makes shadows breathe).")]
        [SerializeField] private float positionJitter = 0.01f;
        // Renamed from lightOffsetFromTip (no FormerlySerializedAs) so scenes pick up the new default:
        // the light now sits slightly back toward the viewer so the camera-facing side of the handle
        // and collar catches firelight instead of reading as a black silhouette.
        [Tooltip("Light offset from the ember tip, in torch-local space (up, slightly back toward the viewer).")]
        [SerializeField] private Vector3 tipLightOffset = new Vector3(0f, 0.09f, -0.02f);

        [Header("Handheld Feel")]
        [Tooltip("Grip position in camera local space (right, down, forward).")]
        [SerializeField] private Vector3 holdOffset = new Vector3(0.34f, -0.32f, 0.56f);
        [Tooltip("Natural right-hand tilt (top leans forward and in toward the view centre).")]
        [SerializeField] private Vector3 holdTiltEuler = new Vector3(20f, -6f, 12f);
        [Tooltip("Higher = the torch catches up with camera turns faster.")]
        [SerializeField] private float rotationFollowSharpness = 11f;
        [SerializeField] private float maxLagDegrees = 12f;
        [Tooltip("Idle hand sway amplitude in degrees.")]
        [SerializeField] private float swayDegrees = 0.8f;
        [SerializeField] private float swayFrequency = 0.45f;
        [Tooltip("Vertical walk bob amplitude in metres at full walking speed.")]
        [SerializeField] private float bobAmount = 0.008f;
        [SerializeField] private float bobFrequency = 1.8f;

        [Header("Wall Avoidance")]
        [Tooltip("Sphere-cast radius used to keep the handheld torch (handle, collar, tip, flame) out of walls.")]
        [SerializeField] private float wallProbeRadius = 0.06f;
        [Tooltip("Extra clearance kept between the torch and rock, in metres.")]
        [SerializeField] private float wallMargin = 0.02f;
        [Tooltip("Maximum distance the torch is pulled back toward the camera.")]
        [SerializeField] private float maxWallPullback = 0.4f;
        [Tooltip("Degrees the torch straightens up (less forward lean) at full pullback.")]
        [SerializeField] private float wallUprightDegrees = 16f;
        [Tooltip("How quickly the torch eases back out once the wall is gone (pull-in is instant).")]
        [SerializeField] private float wallReleaseSharpness = 9f;
        [Tooltip("Light distance to rock below which intensity starts dimming.")]
        [SerializeField] private float wallDimDistance = 0.25f;
        [Tooltip("Intensity multiplier when the light is right against rock.")]
        [SerializeField] private float wallDimMinFactor = 0.5f;

        // Model dimensions (torch local space: grip at origin, +Y toward the flame).
        private const float HandleBottom = -0.22f;
        private const float HandleTop = 0.14f;      // 0.36m handle
        private const float CollarTop = 0.19f;
        private const float TipY = 0.215f;
        private const float FlameTopY = TipY + 0.11f;

        // Torch-local probe points kept clear of walls: flame top, ember tip, collar, grip band, handle butt.
        private static readonly Vector3[] WallProbes =
        {
            new Vector3(0f, FlameTopY, 0f),
            new Vector3(0f, TipY, 0f),
            new Vector3(0f, HandleTop, 0f),
            new Vector3(0f, 0f, 0f),
            new Vector3(0f, HandleBottom, 0f),
        };

        /// <summary>The torch is always lit.</summary>
        public bool IsOn => true;
        public Light TorchLight => torchLight;

        /// <summary>Set by CaveGameBootstrap while the pause menu is open (freezes bob/sway).</summary>
        public bool IsPaused { get; set; }

        private Transform rig;
        private Transform lightAnchor;
        private Transform flameEmitter;
        private Transform emberEmitter;
        private Quaternion smoothedCamRotation;
        private Vector3 lastCamPos;
        private float bobPhase;
        private float bobWeight;
        private float seed;
        private int raycastMask;
        private float wallPullback;     // current (smoothed) pullback distance in metres
        private float wallDimFactor = 1f;
        private readonly Vector3[] dimProbeDirs = new Vector3[6];

        private static Material fallbackWood, fallbackIron, fallbackEmber, fallbackParticle;

        /// <summary>Called by CaveSceneBuilder. The cookie argument is ignored (kept for compatibility).</summary>
        public void Initialize(Light light, Transform cameraTransform, Texture unusedCookie = null)
        {
            torchLight = light;
            followCamera = cameraTransform;
            EnsureLight();
            ConfigureLight();
            torchLight.intensity = intensity; // serialize the real value in Edit-mode scene YAML
            // Edit-mode placeholder: put the light where the torch tip will be held.
            if (followCamera != null && torchLight.transform.parent == followCamera)
                torchLight.transform.localPosition = holdOffset + Quaternion.Euler(holdTiltEuler) * (Vector3.up * TipY + tipLightOffset);
        }

        /// <summary>Optional: pass the real PBR/particle materials (AgedWood, RustedIron, TorchFlame_Ember, TorchFireParticles).</summary>
        public void SetVisualAssets(Material woodMat, Material ironMat, Material emberMat, Material particleMat)
        {
            woodMaterial = woodMat;
            ironMaterial = ironMat;
            emberMaterial = emberMat;
            particleMaterial = particleMat;
        }

        private void Awake()
        {
            seed = Random.Range(0f, 500f);
            if (followCamera == null)
            {
                Camera cam = GetComponentInChildren<Camera>();
                if (cam == null) cam = Camera.main;
                if (cam != null) followCamera = cam.transform;
            }
        }

        private void Start()
        {
            EnsureLight();
            ConfigureLight();

            int ignore = LayerMask.NameToLayer("Ignore Raycast");
            int player = LayerMask.NameToLayer("Player");
            raycastMask = ~0;
            if (ignore >= 0) raycastMask &= ~(1 << ignore);
            if (player >= 0) raycastMask &= ~(1 << player);

            if (followCamera == null)
            {
                Debug.LogWarning("[FlashlightController] No camera to hold the torch; light only.");
                return;
            }

            BuildRig(ignore >= 0 ? ignore : 2);
            smoothedCamRotation = followCamera.rotation;
            lastCamPos = followCamera.position;
            UpdatePose(0f);
        }

        private void EnsureLight()
        {
            if (torchLight != null) return;
            GameObject go = new GameObject("HandheldTorchLight");
            go.transform.SetParent(followCamera != null ? followCamera : transform, false);
            torchLight = go.AddComponent<Light>();
        }

        private void ConfigureLight()
        {
            torchLight.type = LightType.Point;
            torchLight.cookie = null;
            torchLight.range = range;
            torchLight.color = fireColor;
            torchLight.shadows = LightShadows.Soft;
            torchLight.shadowStrength = shadowStrength;
            torchLight.shadowBias = 0.05f;
            torchLight.shadowNormalBias = 0.4f;
            torchLight.shadowNearPlane = 0.1f;
            torchLight.renderMode = LightRenderMode.ForcePixel;
            torchLight.enabled = true;
#if UNITY_EDITOR
            torchLight.lightmapBakeType = LightmapBakeType.Realtime;
#endif
            if (!torchLight.TryGetComponent(out UniversalAdditionalLightData data))
                data = torchLight.gameObject.AddComponent<UniversalAdditionalLightData>();
            data.usePipelineSettings = false;
            data.softShadowQuality = SoftShadowQuality.Medium;
            // Player's primary light keeps the High tier (URP only allows changing it in Play mode).
            if (Application.isPlaying)
                data.additionalLightsShadowResolutionTier = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh;
        }

        // ---------------------------------------------------------------- Model

        private void BuildRig(int layer)
        {
            Transform existing = followCamera.Find(RigName);
            if (existing != null) Destroy(existing.gameObject);

            rig = new GameObject(RigName).transform;
            rig.SetParent(followCamera, false);

            Material wood = woodMaterial != null ? woodMaterial : GetFallback(ref fallbackWood, "HandheldTorchWood_Runtime", new Color(0.17f, 0.1f, 0.055f), 0f, 0.18f, Color.black);
            Material iron = ironMaterial != null ? ironMaterial : GetFallback(ref fallbackIron, "HandheldTorchIron_Runtime", new Color(0.09f, 0.085f, 0.08f), 0.7f, 0.32f, Color.black);
            Material ember = emberMaterial != null ? emberMaterial : GetFallback(ref fallbackEmber, "HandheldTorchEmber_Runtime", new Color(0.15f, 0.05f, 0.02f), 0f, 0.1f, new Color(2.6f, 0.8f, 0.18f));

            // Tapered, weathered wooden handle (wider toward the head).
            AddPart("Handle", TaperedCylinder(0.0145f, 0.02f, HandleTop - HandleBottom, 10), wood, new Vector3(0f, HandleBottom, 0f));
            // Iron binding band at the grip and the collar cup holding the fuel.
            AddPart("Band", TaperedCylinder(0.0185f, 0.0185f, 0.014f, 12), iron, new Vector3(0f, -0.02f, 0f));
            AddPart("Collar", TaperedCylinder(0.021f, 0.029f, CollarTop - HandleTop + 0.01f, 12), iron, new Vector3(0f, HandleTop - 0.01f, 0f));
            // Glowing pitch/cloth ember bed, domed above the collar.
            AddPart("EmberTip", TaperedCylinder(0.026f, 0.012f, 0.035f, 12), ember, new Vector3(0f, CollarTop - 0.01f, 0f));

            lightAnchor = new GameObject("LightAnchor").transform;
            lightAnchor.SetParent(rig, false);
            lightAnchor.localPosition = Vector3.up * TipY + tipLightOffset;

            torchLight.transform.SetParent(rig, false);
            torchLight.transform.localPosition = lightAnchor.localPosition;
            torchLight.transform.localRotation = Quaternion.identity;

            Material pMat = particleMaterial != null ? particleMaterial : GetFallbackParticle();
            flameEmitter = CreateFlame(pMat);
            emberEmitter = CreateEmbers(pMat);

            SetLayerRecursive(rig, layer);
        }

        private void AddPart(string name, Mesh mesh, Material mat, Vector3 localPos)
        {
            // Built from MeshFilter/MeshRenderer only: no collider ever exists on the handheld torch.
            GameObject go = new GameObject(name);
            go.transform.SetParent(rig, false);
            go.transform.localPosition = localPos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false; // the light sits right above it; avoids self-shadow acne in view
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>Closed tapered cylinder along +Y from y=0 to y=height.</summary>
        private static Mesh TaperedCylinder(float rBottom, float rTop, float height, int segments)
        {
            var verts = new System.Collections.Generic.List<Vector3>();
            var norms = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var tris = new System.Collections.Generic.List<int>();
            float slope = (rBottom - rTop) / height;

            for (int i = 0; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                Vector3 n = new Vector3(c, slope, s).normalized;
                verts.Add(new Vector3(c * rBottom, 0f, s * rBottom)); norms.Add(n); uvs.Add(new Vector2(i / (float)segments, 0f));
                verts.Add(new Vector3(c * rTop, height, s * rTop)); norms.Add(n); uvs.Add(new Vector2(i / (float)segments, height * 4f));
            }
            for (int i = 0; i < segments; i++)
            {
                int b = i * 2;
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b + 1); tris.Add(b + 3); tris.Add(b + 2);
            }

            AddCap(verts, norms, uvs, tris, rTop, height, segments, true);
            AddCap(verts, norms, uvs, tris, rBottom, 0f, segments, false);

            var mesh = new Mesh { name = "HandheldTorchPart" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        private static void AddCap(System.Collections.Generic.List<Vector3> v, System.Collections.Generic.List<Vector3> n,
            System.Collections.Generic.List<Vector2> uv, System.Collections.Generic.List<int> t, float r, float y, int segments, bool up)
        {
            int centre = v.Count;
            Vector3 normal = up ? Vector3.up : Vector3.down;
            v.Add(new Vector3(0f, y, 0f)); n.Add(normal); uv.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                v.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r)); n.Add(normal);
                uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            for (int i = 0; i < segments; i++)
            {
                if (up) { t.Add(centre); t.Add(centre + i + 2); t.Add(centre + i + 1); }
                else { t.Add(centre); t.Add(centre + i + 1); t.Add(centre + i + 2); }
            }
        }

        // ---------------------------------------------------------------- Particles

        private Transform CreateFlame(Material mat)
        {
            GameObject go = new GameObject("FlameParticles");
            go.transform.SetParent(rig, false);
            go.transform.localPosition = Vector3.up * (TipY + 0.005f);
            go.transform.rotation = Quaternion.identity; // kept world-upright in LateUpdate
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.065f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.35f, 0.85f), new Color(1f, 0.5f, 0.15f, 0.75f));
            main.gravityModifier = -0.12f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.emitterVelocityMode = ParticleSystemEmitterVelocityMode.Transform;
            main.maxParticles = 24;

            var emission = ps.emission;
            emission.rateOverTime = 28f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 6f;
            shape.radius = 0.012f;
            shape.rotation = new Vector3(-90f, 0f, 0f); // world-up

            // Carry the flame with the walking player so it stays on the torch instead of streaming behind.
            var inherit = ps.inheritVelocity;
            inherit.enabled = true;
            inherit.mode = ParticleSystemInheritVelocityMode.Current;
            inherit.curve = new ParticleSystem.MinMaxCurve(0.85f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.85f, 0.5f), 0f), new GradientColorKey(new Color(1f, 0.45f, 0.12f), 0.5f), new GradientColorKey(new Color(0.6f, 0.12f, 0.03f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.15f), new GradientAlphaKey(0.45f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.15f)));

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.08f;
            noise.frequency = 3f;
            noise.scrollSpeed = 1.2f;

            ConfigureParticleRenderer(go.GetComponent<ParticleSystemRenderer>(), mat);
            ps.Play();
            return go.transform;
        }

        private Transform CreateEmbers(Material mat)
        {
            GameObject go = new GameObject("EmberParticles");
            go.transform.SetParent(rig, false);
            go.transform.localPosition = Vector3.up * (TipY + 0.01f);
            go.transform.rotation = Quaternion.identity;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.009f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.7f, 0.3f, 1f), new Color(1f, 0.4f, 0.1f, 1f));
            main.gravityModifier = -0.04f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.emitterVelocityMode = ParticleSystemEmitterVelocityMode.Transform;
            main.maxParticles = 8;

            var emission = ps.emission;
            emission.rateOverTime = 2.5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 20f;
            shape.radius = 0.015f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var inherit = ps.inheritVelocity;
            inherit.enabled = true;
            inherit.mode = ParticleSystemInheritVelocityMode.Initial;
            inherit.curve = new ParticleSystem.MinMaxCurve(0.6f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.8f, 0.4f), 0f), new GradientColorKey(new Color(1f, 0.3f, 0.05f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.3f;
            noise.frequency = 1.2f;

            ConfigureParticleRenderer(go.GetComponent<ParticleSystemRenderer>(), mat);
            ps.Play();
            return go.transform;
        }

        private static void ConfigureParticleRenderer(ParticleSystemRenderer r, Material mat)
        {
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.maxParticleSize = 0.25f; // never let a particle fill the screen this close to the camera
        }

        // ---------------------------------------------------------------- Update

        private void LateUpdate()
        {
            if (rig == null || followCamera == null) return;
            UpdatePose(Time.deltaTime);
            UpdateLight();
        }

        private void UpdatePose(float dt)
        {
            Quaternion camRot = followCamera.rotation;
            if (dt > 0f)
                smoothedCamRotation = Quaternion.Slerp(smoothedCamRotation, camRot, 1f - Mathf.Exp(-rotationFollowSharpness * dt));
            else if (!IsPaused)
                smoothedCamRotation = camRot;

            // Lag = how far the hand trails the view, expressed in camera space and clamped.
            Quaternion lag = Quaternion.Inverse(camRot) * smoothedCamRotation;
            lag.ToAngleAxis(out float lagAngle, out Vector3 lagAxis);
            if (lagAngle > 180f) lagAngle -= 360f;
            if (Mathf.Abs(lagAngle) > maxLagDegrees)
            {
                lag = Quaternion.AngleAxis(Mathf.Sign(lagAngle) * maxLagDegrees, lagAxis);
                smoothedCamRotation = camRot * lag;
            }

            // Idle hand sway.
            float t = Time.time * swayFrequency + seed;
            float swayX = (Mathf.PerlinNoise(t, 0.37f) - 0.5f) * 2f * swayDegrees;
            float swayZ = (Mathf.PerlinNoise(0.71f, t * 1.13f) - 0.5f) * 2f * swayDegrees;

            // Walk bob from camera horizontal speed.
            Vector3 camPos = followCamera.position;
            if (dt > 0f)
            {
                Vector3 delta = camPos - lastCamPos;
                delta.y = 0f;
                float speed = delta.magnitude / dt;
                bobWeight = Mathf.Lerp(bobWeight, Mathf.Clamp01(speed / 4f), 1f - Mathf.Exp(-6f * dt));
                bobPhase += dt * bobFrequency * Mathf.PI * 2f * Mathf.Lerp(0.6f, 1f, bobWeight);
            }
            lastCamPos = camPos;
            Vector3 bob = new Vector3(Mathf.Cos(bobPhase * 0.5f) * 0.5f, -Mathf.Abs(Mathf.Sin(bobPhase)), 0f) * (bobAmount * bobWeight);

            Vector3 basePos = lag * holdOffset + bob;
            Vector3 baseEuler = holdTiltEuler + new Vector3(swayX, 0f, swayZ);
            // Direction (camera-local) the torch retreats along: back toward the eye, mostly -Z.
            Vector3 retreatDir = (lag * holdOffset).normalized;

            // Two passes: measure with the natural pose, straighten the torch in proportion, then
            // re-measure with the straightened pose so the final pose is the one that is verified clear.
            float needed = ComputeWallPullback(basePos, lag * Quaternion.Euler(baseEuler), retreatDir, 0f);
            float upright = maxWallPullback > 0f ? Mathf.Clamp01(needed / (maxWallPullback * 0.6f)) : 0f;
            Quaternion rot = lag * Quaternion.Euler(baseEuler - new Vector3(wallUprightDegrees * upright, 0f, 0f));
            needed = ComputeWallPullback(basePos, rot, retreatDir, 0f);
            needed = ComputeWallPullback(basePos, rot, retreatDir, needed); // refine against curved rock

            // Pull in instantly (never visibly penetrate), ease back out smoothly.
            if (needed >= wallPullback || dt <= 0f) wallPullback = needed;
            else wallPullback = Mathf.Lerp(wallPullback, needed, 1f - Mathf.Exp(-wallReleaseSharpness * dt));

            float uprightNow = maxWallPullback > 0f ? Mathf.Clamp01(wallPullback / (maxWallPullback * 0.6f)) : 0f;
            rig.localPosition = basePos - retreatDir * wallPullback;
            rig.localRotation = lag * Quaternion.Euler(baseEuler - new Vector3(wallUprightDegrees * uprightNow, 0f, 0f));

            // Flame and embers always rise world-up.
            if (flameEmitter != null) flameEmitter.rotation = Quaternion.identity;
            if (emberEmitter != null) emberEmitter.rotation = Quaternion.identity;
        }

        /// <summary>
        /// Returns how far (metres, along <paramref name="retreatDir"/>) the torch must be pulled toward the
        /// camera so every probe point stays at least <see cref="wallProbeRadius"/> + margin in front of rock.
        /// <paramref name="startPullback"/> lets a second pass refine an earlier estimate.
        /// </summary>
        private float ComputeWallPullback(Vector3 rigLocalPos, Quaternion rigLocalRot, Vector3 retreatDir, float startPullback)
        {
            Vector3 eye = followCamera.position;
            Vector3 retreatWorld = followCamera.TransformDirection(retreatDir);
            float pull = startPullback;

            for (int i = 0; i < WallProbes.Length; i++)
            {
                Vector3 local = rigLocalPos - retreatDir * startPullback + rigLocalRot * WallProbes[i];
                Vector3 world = followCamera.TransformPoint(local);
                Vector3 toProbe = world - eye;
                float probeDist = toProbe.magnitude;
                if (probeDist < 1e-4f) continue;
                Vector3 dir = toProbe / probeDist;

                if (!Physics.SphereCast(eye, wallProbeRadius, dir, out RaycastHit hit, probeDist + wallMargin,
                        raycastMask, QueryTriggerInteraction.Ignore))
                    continue;

                // Shortfall along the ray, converted to a distance along the surface normal.
                float deficit = probeDist + wallMargin - hit.distance;
                if (deficit <= 0f) continue;
                Vector3 n = hit.normal;
                float alongNormal = deficit * Mathf.Max(0.25f, -Vector3.Dot(dir, n));
                // Retreating by d moves the probe d * -dot(retreat, n) out of the wall.
                float gain = Mathf.Max(0.3f, -Vector3.Dot(retreatWorld, n));
                pull = Mathf.Max(pull, startPullback + alongNormal / gain);
            }
            return Mathf.Clamp(pull, 0f, maxWallPullback);
        }

        private void UpdateLight()
        {
            if (torchLight == null) return;

            float t = Time.time * flickerSpeed + seed;
            float n = (Mathf.PerlinNoise(t * 1.3f, seed) - 0.5f) * 1.1f
                    + (Mathf.PerlinNoise(t * 4.7f, seed + 17.3f) - 0.5f) * 0.6f
                    + (Mathf.PerlinNoise(t * 13.1f, seed + 41.9f) - 0.5f) * 0.3f;
            n = Mathf.Clamp(n * 1.6f, -1f, 1f);

            float flickered = intensity * (1f + n * flickerAmount);
            torchLight.color = n >= 0f ? Color.Lerp(fireColor, hotColor, n) : Color.Lerp(fireColor, emberColor, -n);

            Vector3 jitter = new Vector3(
                Mathf.PerlinNoise(t * 3.1f, seed + 3.3f) - 0.5f,
                Mathf.PerlinNoise(seed + 7.7f, t * 3.7f) - 0.5f,
                Mathf.PerlinNoise(t * 2.9f, seed + 11.1f) - 0.5f) * (positionJitter * 2f);

            // Keep the light out of walls when the player presses up against rock.
            Vector3 eye = followCamera.position;
            Vector3 target = lightAnchor.position + jitter;
            Vector3 dir = target - eye;
            float dist = dir.magnitude;
            if (dist > 1e-4f && Physics.Raycast(eye, dir / dist, out RaycastHit hit, dist + 0.08f, raycastMask, QueryTriggerInteraction.Ignore))
                target = eye + dir / dist * Mathf.Max(0.05f, hit.distance - 0.08f);

            torchLight.transform.position = target;

            // Dim when the flame is brushing rock so the nearby texture doesn't blow out to white.
            float wallDist = NearestWallDistance(target, eye);
            float dimTarget = wallDist >= wallDimDistance ? 1f : Mathf.Lerp(wallDimMinFactor, 1f, Mathf.Clamp01(wallDist / wallDimDistance));
            float dimDt = Time.deltaTime;
            wallDimFactor = dimDt > 0f ? Mathf.Lerp(wallDimFactor, dimTarget, 1f - Mathf.Exp(-12f * dimDt)) : dimTarget;
            torchLight.intensity = flickered * wallDimFactor;
        }

        private float NearestWallDistance(Vector3 lightPos, Vector3 eye)
        {
            float best = wallDimDistance;
            Vector3 away = lightPos - eye;
            Vector3 d0 = away.sqrMagnitude > 1e-6f ? away.normalized : followCamera.forward;
            Vector3 fwd = followCamera.forward, right = followCamera.right, up = followCamera.up;
            dimProbeDirs[0] = d0; dimProbeDirs[1] = fwd; dimProbeDirs[2] = right;
            dimProbeDirs[3] = -right; dimProbeDirs[4] = up; dimProbeDirs[5] = -up;
            for (int i = 0; i < dimProbeDirs.Length; i++)
            {
                if (Physics.Raycast(lightPos, dimProbeDirs[i], out RaycastHit h, wallDimDistance, raycastMask, QueryTriggerInteraction.Ignore)
                    && h.distance < best)
                    best = h.distance;
            }
            return best;
        }

        // ---------------------------------------------------------------- Helpers

        private static Material GetFallback(ref Material cache, string name, Color baseColor, float metallic, float smoothness, Color emission)
        {
            if (cache != null) return cache;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (shader == null) shader = Shader.Find("Standard");
            Material m = new Material(shader) { name = name };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseColor);
            if (m.HasProperty("_Color")) m.SetColor("_Color", baseColor);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0f && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
            }
            cache = m;
            return m;
        }

        private static Material GetFallbackParticle()
        {
            if (fallbackParticle != null) return fallbackParticle;
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            Material m = new Material(shader) { name = "HandheldTorchFire_Runtime" };
            TorchLightFlicker.ConfigureGlowMaterial(m, TorchLightFlicker.GetGlowTexture());
            fallbackParticle = m;
            return m;
        }

        private static void SetLayerRecursive(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform child in t) SetLayerRecursive(child, layer);
        }
    }
}
