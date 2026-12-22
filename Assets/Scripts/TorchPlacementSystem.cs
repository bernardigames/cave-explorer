using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CaveExplorer
{
    /// <summary>
    /// Lets the player place torches with T, left-click, RT, or A. Raycasts from the camera, classifies the surface
    /// (ground / wall / rejected ceiling), enforces a minimum spacing, then spawns the matching
    /// prefab (or a procedural fallback) with a shadow-casting URP point light + <see cref="TorchLightFlicker"/>.
    /// State is exposed via properties/events so HUD and audio can observe without coupling.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class TorchPlacementSystem : MonoBehaviour
    {
        public enum TorchPlacementType { None, Ground, Wall }

        [Header("References")]
        [Tooltip("Ray origin. Defaults to the child Camera, else Camera.main.")]
        [SerializeField] private Transform playerCamera;
        [Tooltip("Upright torch (pivot at base, +Y up).")]
        [SerializeField] private GameObject groundTorchPrefab;
        [Tooltip("Wall torch (pivot at wall contact, local +Z points outward along the wall normal).")]
        [SerializeField] private GameObject wallTorchPrefab;
        [Tooltip("Optional parent for spawned torches (keeps the hierarchy tidy).")]
        [SerializeField] private Transform torchContainer;
        [Tooltip("Optional: gates input while paused. Auto-found if empty.")]
        [SerializeField] private FirstPersonController playerController;

        [Header("Placement")]
        [SerializeField] private float maxReach = 4.5f;
        [Tooltip("Layers the ray can hit. 'Player' and 'Ignore Raycast' are always excluded.")]
        [SerializeField] private LayerMask placementMask = ~0;
        [SerializeField] private float groundNormalMinY = 0.6f;
        [SerializeField] private float ceilingNormalMaxY = -0.35f;
        [SerializeField] private float minTorchSpacing = 1.0f;
        [Tooltip("Push wall torches this far off the surface to avoid z-fighting/clipping.")]
        [SerializeField] private float wallSurfaceOffset = 0.02f;
        [Tooltip("0 = unlimited.")]
        [SerializeField] private int maxTorches = 0;

        [Header("Torch Light")]
        [SerializeField] private float lightIntensity = 26f;
        [SerializeField] private float lightRange = 16f;
        [SerializeField] private Color lightColor = new Color(1f, 0.608f, 0.259f); // #FF9B42
        [Tooltip("Saved fire particle material (URP Particles/Unlit). Referencing an asset keeps the shader in player builds.")]
        [SerializeField] private Material fireParticleMaterial;

        [Header("Torch Light Budget")]
        [Tooltip("At most this many placed torches cast (soft) shadows: the closest ones to the camera.")]
        [SerializeField] private int maxShadowedTorches = 4;
        [Tooltip("Torches farther than this never cast shadows.")]
        [SerializeField] private float shadowedTorchDistance = 24f;
        [Tooltip("Torch lights farther than this are switched off.")]
        [SerializeField] private float litTorchDistance = 38f;
        [Tooltip("Seconds between light budget passes (~5 Hz).")]
        [SerializeField] private float budgetInterval = 0.2f;

        /// <summary>Raised after a torch is spawned: (torch root, type, world position).</summary>
        public event Action<GameObject, TorchPlacementType, Vector3> OnTorchPlaced;
        /// <summary>Raised when placement is attempted but no valid surface is targeted.</summary>
        public event Action OnPlacementRejected;

        /// <summary>The surface type currently under the crosshair (None if invalid / out of reach / too close).</summary>
        public TorchPlacementType CurrentTargetType { get; private set; }
        /// <summary>True when something placeable-looking is targeted but rejected for spacing.</summary>
        public bool IsTargetTooClose { get; private set; }
        public Vector3 CurrentTargetPoint { get; private set; }
        public Vector3 CurrentTargetNormal { get; private set; }
        public int PlacedTorchCount => placedTorches.Count;
        public IReadOnlyList<GameObject> PlacedTorches => placedTorches;

        /// <summary>When true placement input is ignored (driven by the pause menu via CaveGameBootstrap).</summary>
        public bool IsPaused
        {
            get => isPaused;
            set
            {
                if (isPaused && !value) resumedFrame = Time.frameCount;
                isPaused = value;
            }
        }

        private bool isPaused;
        private int resumedFrame = -1;

        private readonly List<GameObject> placedTorches = new List<GameObject>();
        private readonly List<Light> placedLights = new List<Light>();
        private readonly List<LightDistance> budgetScratch = new List<LightDistance>();
        private static readonly Comparison<LightDistance> ByDistance = (a, b) => a.sqrDistance.CompareTo(b.sqrDistance);
        private float nextBudgetTime;

        private struct LightDistance
        {
            public Light light;
            public float sqrDistance;
        }
        private readonly RaycastHit[] hitBuffer = new RaycastHit[16];
        private int ignoreRaycastLayer;
        private int effectiveMask;

        private static Material fallbackWoodMaterial;
        private static Material fallbackMetalMaterial;
        private static Material fallbackEmberMaterial;

        private void Awake()
        {
            if (playerCamera == null)
            {
                Camera cam = GetComponentInChildren<Camera>();
                if (cam == null) cam = Camera.main;
                if (cam != null) playerCamera = cam.transform;
            }
            if (playerController == null)
            {
                playerController = GetComponentInParent<FirstPersonController>();
                if (playerController == null) playerController = FindAnyObjectByType<FirstPersonController>();
            }

            ignoreRaycastLayer = LayerMask.NameToLayer("Ignore Raycast");
            effectiveMask = placementMask.value;
            if (ignoreRaycastLayer >= 0) effectiveMask &= ~(1 << ignoreRaycastLayer);
            int playerLayer = LayerMask.NameToLayer("Player");
            if (playerLayer >= 0) effectiveMask &= ~(1 << playerLayer);
        }

        private bool wasCursorLocked;

        private void Update()
        {
            UpdateTarget();

            bool paused = IsPaused || (playerController != null && playerController.IsPaused);
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            bool cursorLocked = Cursor.lockState == CursorLockMode.Locked;
            bool keyPressed = keyboard != null && keyboard.tKey.wasPressedThisFrame;
            // Only accept left-click when the cursor was already locked last frame, so the click
            // that locks the cursor (WebGL focus, title screen, unpausing) never plants a torch.
            bool clickPressed = mouse != null && mouse.leftButton.wasPressedThisFrame && cursorLocked && wasCursorLocked;
            Gamepad gamepad = Gamepad.current;
            // A can start the game or toggle a pause setting. Don't reuse it on the frame gameplay resumes.
            bool gamepadPressed = gamepad != null
                && (gamepad.rightTrigger.wasPressedThisFrame
                    || (Time.frameCount != resumedFrame && gamepad.buttonSouth.wasPressedThisFrame));
            if (!paused && (keyPressed || clickPressed || gamepadPressed))
            {
                TryPlaceTorch();
            }
            wasCursorLocked = cursorLocked && !paused;

            if (Time.unscaledTime >= nextBudgetTime) ApplyLightBudget();
        }

        /// <summary>
        /// Keeps the URP additional-light shadow atlas from overflowing: only the closest few torches
        /// cast shadows, mid-range torches light without shadows, and distant torches are switched off.
        /// </summary>
        private void ApplyLightBudget()
        {
            nextBudgetTime = Time.unscaledTime + budgetInterval;
            Transform cam = playerCamera;
            if (cam == null && Camera.main != null) cam = Camera.main.transform;
            if (cam == null) return;
            Vector3 eye = cam.position;

            budgetScratch.Clear();
            for (int i = placedLights.Count - 1; i >= 0; i--)
            {
                Light l = placedLights[i];
                if (l == null) { placedLights.RemoveAt(i); continue; }
                budgetScratch.Add(new LightDistance { light = l, sqrDistance = (l.transform.position - eye).sqrMagnitude });
            }
            budgetScratch.Sort(ByDistance);

            float shadowSq = shadowedTorchDistance * shadowedTorchDistance;
            float litSq = litTorchDistance * litTorchDistance;
            int shadowed = 0;
            for (int i = 0; i < budgetScratch.Count; i++)
            {
                LightDistance e = budgetScratch[i];
                if (e.sqrDistance > litSq)
                {
                    if (e.light.enabled) e.light.enabled = false;
                    continue;
                }
                if (!e.light.enabled) e.light.enabled = true;
                bool castShadows = shadowed < maxShadowedTorches && e.sqrDistance <= shadowSq;
                if (castShadows) shadowed++;
                LightShadows mode = castShadows ? LightShadows.Soft : LightShadows.None;
                if (e.light.shadows != mode) e.light.shadows = mode;
            }
        }

        /// <summary>Assign torch prefabs at runtime (scene assembly). Null keeps the procedural fallback.</summary>
        public void SetPrefabs(GameObject groundPrefab, GameObject wallPrefab, Transform container = null)
        {
            groundTorchPrefab = groundPrefab;
            wallTorchPrefab = wallPrefab;
            if (container != null) torchContainer = container;
        }

        /// <summary>Assign the saved fire particle material used by spawned torches.</summary>
        public void SetFireParticleMaterial(Material material) => fireParticleMaterial = material;

        /// <summary>Attempts to place a torch at the current target. Returns the torch or null.</summary>
        public GameObject TryPlaceTorch()
        {
            UpdateTarget();
            if (CurrentTargetType == TorchPlacementType.None || (maxTorches > 0 && placedTorches.Count >= maxTorches))
            {
                OnPlacementRejected?.Invoke();
                return null;
            }

            GameObject torch = SpawnTorch(CurrentTargetType, CurrentTargetPoint, CurrentTargetNormal);
            placedTorches.Add(torch);
            Light torchLight = torch.GetComponentInChildren<Light>();
            if (torchLight != null) placedLights.Add(torchLight);
            ApplyLightBudget();
            OnTorchPlaced?.Invoke(torch, CurrentTargetType, torch.transform.position);
            return torch;
        }

        private void UpdateTarget()
        {
            CurrentTargetType = TorchPlacementType.None;
            IsTargetTooClose = false;
            if (playerCamera == null) return;

            if (!TryGetHit(out RaycastHit hit)) return;

            CurrentTargetPoint = hit.point;
            CurrentTargetNormal = hit.normal;

            TorchPlacementType type;
            if (hit.normal.y > groundNormalMinY) type = TorchPlacementType.Ground;
            else if (hit.normal.y > ceilingNormalMaxY) type = TorchPlacementType.Wall;
            else return; // ceiling / overhang

            float minSq = minTorchSpacing * minTorchSpacing;
            for (int i = placedTorches.Count - 1; i >= 0; i--)
            {
                GameObject t = placedTorches[i];
                if (t == null) { placedTorches.RemoveAt(i); continue; }
                if ((t.transform.position - hit.point).sqrMagnitude < minSq)
                {
                    IsTargetTooClose = true;
                    return;
                }
            }

            CurrentTargetType = type;
        }

        private bool TryGetHit(out RaycastHit best)
        {
            best = default;
            Ray ray = new Ray(playerCamera.position, playerCamera.forward);
            int count = Physics.RaycastNonAlloc(ray, hitBuffer, maxReach, effectiveMask, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            bool found = false;
            Transform self = transform.root;
            for (int i = 0; i < count; i++)
            {
                RaycastHit h = hitBuffer[i];
                if (h.collider == null || h.collider.transform.IsChildOf(self)) continue;
                if (h.distance < bestDist)
                {
                    bestDist = h.distance;
                    best = h;
                    found = true;
                }
            }
            return found;
        }

        private GameObject SpawnTorch(TorchPlacementType type, Vector3 point, Vector3 normal)
        {
            Vector3 position;
            Quaternion rotation;
            if (type == TorchPlacementType.Ground)
            {
                Vector3 away = point - playerCamera.position;
                away.y = 0f;
                if (away.sqrMagnitude < 1e-4f) away = playerCamera.forward;
                away.y = 0f;
                if (away.sqrMagnitude < 1e-4f) away = Vector3.forward;
                position = point;
                rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
            }
            else
            {
                position = point + normal * wallSurfaceOffset;
                // Face along the horizontal part of the wall normal so the bracket stays upright and the
                // shaft leans straight out, even on sloped/overhanging limestone.
                Vector3 outward = new Vector3(normal.x, 0f, normal.z);
                if (outward.sqrMagnitude < 1e-4f)
                {
                    outward = playerCamera.position - point;
                    outward.y = 0f;
                    if (outward.sqrMagnitude < 1e-4f) outward = -playerCamera.forward;
                    outward.y = 0f;
                    if (outward.sqrMagnitude < 1e-4f) outward = Vector3.back;
                }
                rotation = Quaternion.LookRotation(outward.normalized, Vector3.up);
            }

            GameObject prefab = type == TorchPlacementType.Ground ? groundTorchPrefab : wallTorchPrefab;
            GameObject torch = prefab != null
                ? Instantiate(prefab, position, rotation, torchContainer)
                : BuildFallbackTorch(type, position, rotation);
            torch.name = (type == TorchPlacementType.Ground ? "PlacedTorch_Ground_" : "PlacedTorch_Wall_") + (placedTorches.Count + 1);

            // Keep placed torches out of the placement ray so they don't block / confuse classification.
            if (ignoreRaycastLayer >= 0) SetLayerRecursive(torch.transform, ignoreRaycastLayer);

            // The torch light sits inside the cage/coals: torch meshes must never cast shadows, or they
            // project giant spoke patterns over the cave. (Scenery keeps casting shadows.)
            foreach (Renderer r in torch.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            Transform anchor = TorchLightFlicker.FindDeepChild(torch.transform, "LightAnchor")
                               ?? TorchLightFlicker.FindDeepChild(torch.transform, "FlameAnchor");
            if (anchor == null)
            {
                GameObject a = new GameObject("LightAnchor");
                a.transform.SetParent(torch.transform, false);
                a.transform.position = ComputeTopOfTorch(torch, type);
                anchor = a.transform;
            }

            Light light = torch.GetComponentInChildren<Light>();
            if (light == null)
            {
                GameObject lgo = new GameObject("TorchLight");
                lgo.transform.SetParent(anchor, false);
                // Lift slightly above the flame base so the torch's own mesh doesn't shadow everything.
                lgo.transform.position = anchor.position + Vector3.up * 0.08f + (type == TorchPlacementType.Wall ? normal * 0.06f : Vector3.zero);
                light = lgo.AddComponent<Light>();
            }
            TorchLightFlicker.ConfigureLight(light, lightIntensity, lightRange, lightColor, 0.88f);

            // Light stays on LightAnchor; fire particles go on FlameAnchor (the coal bed) when present.
            Transform flameAnchor = TorchLightFlicker.FindDeepChild(torch.transform, "FlameAnchor") ?? anchor;

            if (!torch.TryGetComponent(out TorchLightFlicker flicker))
            {
                flicker = torch.AddComponent<TorchLightFlicker>();
            }
            flicker.Configure(light, flameAnchor, lightIntensity, lightRange, lightColor, fireParticleMaterial);
            return torch;
        }

        private static Vector3 ComputeTopOfTorch(GameObject torch, TorchPlacementType type)
        {
            Renderer[] renderers = torch.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                return torch.transform.position + Vector3.up * (type == TorchPlacementType.Ground ? 0.7f : 0.35f);
            }
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return new Vector3(b.center.x, b.max.y, b.center.z);
        }

        private GameObject BuildFallbackTorch(TorchPlacementType type, Vector3 position, Quaternion rotation)
        {
            GameObject root = new GameObject("Torch");
            root.transform.SetParent(torchContainer, false);
            root.transform.SetPositionAndRotation(position, rotation);

            EnsureFallbackMaterials();
            Transform anchor = new GameObject("LightAnchor").transform;
            anchor.SetParent(root.transform, false);

            if (type == TorchPlacementType.Ground)
            {
                // Shaft + small rock cairn base + charred head.
                AddPart(root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.36f, 0f), Quaternion.identity, new Vector3(0.05f, 0.36f, 0.05f), fallbackWoodMaterial);
                AddPart(root.transform, PrimitiveType.Sphere, new Vector3(0f, 0.05f, 0f), Quaternion.identity, new Vector3(0.22f, 0.1f, 0.22f), fallbackMetalMaterial);
                AddPart(root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.76f, 0f), Quaternion.identity, new Vector3(0.075f, 0.05f, 0.075f), fallbackEmberMaterial);
                anchor.localPosition = new Vector3(0f, 0.82f, 0f);
            }
            else
            {
                // Iron bracket against the wall + angled shaft leaning outward.
                AddPart(root.transform, PrimitiveType.Cube, new Vector3(0f, 0f, 0.02f), Quaternion.identity, new Vector3(0.1f, 0.16f, 0.04f), fallbackMetalMaterial);
                AddPart(root.transform, PrimitiveType.Cube, new Vector3(0f, 0f, 0.1f), Quaternion.identity, new Vector3(0.03f, 0.03f, 0.14f), fallbackMetalMaterial);
                Quaternion tilt = Quaternion.Euler(25f, 0f, 0f); // lean top outward (+Z)
                Vector3 shaftCenter = new Vector3(0f, 0.12f, 0.17f);
                AddPart(root.transform, PrimitiveType.Cylinder, shaftCenter, tilt, new Vector3(0.045f, 0.24f, 0.045f), fallbackWoodMaterial);
                Vector3 headPos = shaftCenter + tilt * new Vector3(0f, 0.25f, 0f);
                AddPart(root.transform, PrimitiveType.Cylinder, headPos, tilt, new Vector3(0.07f, 0.045f, 0.07f), fallbackEmberMaterial);
                anchor.localPosition = headPos + tilt * new Vector3(0f, 0.06f, 0f);
            }
            return root;
        }

        private static void AddPart(Transform parent, PrimitiveType prim, Vector3 localPos, Quaternion localRot, Vector3 scale, Material mat)
        {
            GameObject part = GameObject.CreatePrimitive(prim);
            Collider c = part.GetComponent<Collider>();
            if (c != null) Destroy(c);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localRotation = localRot;
            part.transform.localScale = scale;
            Renderer r = part.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // the torch light sits inside it
        }

        private static void EnsureFallbackMaterials()
        {
            if (fallbackWoodMaterial != null) return;
            fallbackWoodMaterial = MakeLitMaterial("TorchWood_Runtime", new Color(0.24f, 0.15f, 0.08f), 0.15f, Color.black);
            fallbackMetalMaterial = MakeLitMaterial("TorchIron_Runtime", new Color(0.16f, 0.15f, 0.14f), 0.35f, Color.black);
            fallbackEmberMaterial = MakeLitMaterial("TorchEmber_Runtime", new Color(0.15f, 0.06f, 0.02f), 0.1f, new Color(2.2f, 0.7f, 0.15f));
        }

        private static Material MakeLitMaterial(string name, Color baseColor, float smoothness, Color emission)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (shader == null) shader = Shader.Find("Standard");
            Material m = new Material(shader) { name = name };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseColor);
            if (m.HasProperty("_Color")) m.SetColor("_Color", baseColor);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0f && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
            }
            return m;
        }

        private static void SetLayerRecursive(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform child in t) SetLayerRecursive(child, layer);
        }
    }
}
