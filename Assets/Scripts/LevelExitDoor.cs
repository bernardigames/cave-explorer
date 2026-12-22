using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace CaveExplorer
{
    /// <summary>
    /// The level's exit. Starts locked; <see cref="Unlock"/> (called once every regular discovery is found)
    /// opens it visually and lights a beacon. While unlocked and the player is within
    /// <see cref="interactDistance"/>, using the exit input raises <see cref="OnExitActivated"/> exactly once.
    /// Optional children: "LockBar" (hidden on unlock), "DoorLeaf" (swung ajar), "UnlockGlowAnchor" (light position).
    /// </summary>
    [DisallowMultipleComponent]
    public class LevelExitDoor : MonoBehaviour
    {
        public const string LockBarName = "LockBar";
        public const string DoorLeafName = "DoorLeaf";
        public const string GlowAnchorName = "UnlockGlowAnchor";

        [SerializeField] private Transform player;
        [SerializeField] private float interactDistance = 4.0f;
        [Tooltip("Max height difference between player and door for interaction.")]
        [SerializeField] private float maxVerticalOffset = 3.0f;

        [Header("Unlock visuals")]
        [SerializeField] private float leafOpenAngle = 28f;
        [SerializeField] private float leafOpenDuration = 1.2f;
        [SerializeField] private Color glowColor = new Color(0.478f, 1f, 0.729f); // #7AFFBA emerald
        [SerializeField] private Color beaconColor = new Color(1f, 0.835f, 0.5f); // #FFD580 amber
        [SerializeField] private Material beaconMaterial; // saved ExitBeacon.mat keeps the URP Unlit shader in player builds
        [SerializeField] private float glowIntensity = 22f;
        [SerializeField] private float glowRange = 15f;
        [SerializeField] private float glowPulseAmount = 0.12f;
        [SerializeField] private float glowPulseSpeed = 1.6f;

        public bool IsUnlocked { get; private set; }
        public bool IsPaused { get; set; }
        public bool IsPlayerInRange { get; private set; }

        public event Action OnUnlocked;
        public event Action OnExitActivated;

        private bool triggered;
        private Light glowLight;
        private Transform beacon;

        private void Start()
        {
            // While locked the exit stays dark: disable any authored glow light.
            if (!IsUnlocked)
            {
                Transform anchor = FindDeepChild(transform, GlowAnchorName);
                if (anchor != null)
                    foreach (Light l in anchor.GetComponentsInChildren<Light>(true)) l.enabled = false;
            }
        }

        private void Awake()
        {
            if (player == null)
            {
                FirstPersonController fpc = FindAnyObjectByType<FirstPersonController>();
                if (fpc != null) player = fpc.transform;
            }
        }

        public void SetPlayer(Transform playerTransform) => player = playerTransform;

        public void Unlock()
        {
            if (IsUnlocked) return;
            IsUnlocked = true;

            Transform lockBar = FindDeepChild(transform, LockBarName);
            if (lockBar != null) lockBar.gameObject.SetActive(false);

            Transform leaf = FindDeepChild(transform, DoorLeafName);
            if (leaf != null) StartCoroutine(SwingLeafAjar(leaf));

            SpawnGlow();
            OnUnlocked?.Invoke();
        }

        private void Update()
        {
            IsPlayerInRange = ComputeInRange();

            if (glowLight != null)
            {
                float pulse = 1f + Mathf.Sin(Time.time * glowPulseSpeed * Mathf.PI * 2f) * glowPulseAmount;
                glowLight.intensity = glowIntensity * pulse;
                if (beacon != null) beacon.localScale = Vector3.one * (0.35f * pulse);
            }

            if (triggered || !IsUnlocked || !IsPlayerInRange || IsPaused) return;
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            Gamepad gamepad = Gamepad.current;
            if ((keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
                || (mouse != null && mouse.rightButton.wasPressedThisFrame)
                || (gamepad != null && (gamepad.leftTrigger.wasPressedThisFrame || gamepad.buttonEast.wasPressedThisFrame)))
            {
                triggered = true;
                OnExitActivated?.Invoke();
            }
        }

        private bool ComputeInRange()
        {
            if (player == null) return false;
            Vector3 delta = player.position - transform.position;
            if (Mathf.Abs(delta.y) > maxVerticalOffset) return false;
            delta.y = 0f;
            return delta.sqrMagnitude <= interactDistance * interactDistance;
        }

        /// <summary>HUD prompt for the current state, or null when the player is out of range.</summary>
        public string GetPromptText(int remainingDiscoveries, bool isFinalLevel, int nextLevelNumber)
        {
            if (!IsPlayerInRange) return null;
            if (!IsUnlocked)
            {
                return $"Level Exit  [Locked — {remainingDiscoveries} {(remainingDiscoveries == 1 ? "discovery" : "discoveries")} remaining]";
            }
            return isFinalLevel ? "[Space / RMB / LT / B] Exit the Caves" : $"[Space / RMB / LT / B] Proceed to Level {nextLevelNumber}";
        }

        /// <summary>Swings the leaf around its hinge edge (min local X of its renderer bounds); colliders follow the transform.</summary>
        private IEnumerator SwingLeafAjar(Transform leaf)
        {
            Vector3 hingeWorld = leaf.position;
            Renderer r = leaf.GetComponentInChildren<Renderer>();
            if (r != null)
            {
                Bounds lb = r.localBounds;
                hingeWorld = r.transform.TransformPoint(new Vector3(lb.min.x, lb.center.y, lb.center.z));
            }
            Vector3 axis = transform.up;

            float applied = 0f;
            float t = 0f;
            float duration = Mathf.Max(0.01f, leafOpenDuration);
            while (t < 1f)
            {
                t = Mathf.Min(1f, t + Time.deltaTime / duration);
                float target = leafOpenAngle * Mathf.SmoothStep(0f, 1f, t);
                leaf.RotateAround(hingeWorld, axis, target - applied);
                applied = target;
                yield return null;
            }
        }

        private void SpawnGlow()
        {
            Transform anchor = FindDeepChild(transform, GlowAnchorName);
            if (anchor == null) anchor = transform;

            glowLight = anchor.GetComponentInChildren<Light>(true);
            if (glowLight == null)
            {
                var go = new GameObject("ExitUnlockGlow");
                go.transform.SetParent(anchor, false);
                if (anchor == transform) go.transform.localPosition = new Vector3(0f, 1.5f, 0.6f);
                glowLight = go.AddComponent<Light>();
            }
            glowLight.gameObject.SetActive(true);
            glowLight.enabled = true;
            glowLight.type = LightType.Point;
            glowLight.color = glowColor;
            glowLight.intensity = glowIntensity;
            glowLight.range = glowRange;
            glowLight.shadows = LightShadows.None;
            glowLight.renderMode = LightRenderMode.ForcePixel;

            SpawnBeaconOrb(glowLight.transform);
        }

        /// <summary>Small unlit emissive orb so the unlocked doorway reads from far down a tunnel.</summary>
        private void SpawnBeaconOrb(Transform parent)
        {
            if (beacon != null) return;
            GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.name = "ExitBeaconOrb";
            Collider col = orb.GetComponent<Collider>();
            if (col != null) Destroy(col);
            int ignore = LayerMask.NameToLayer("Ignore Raycast");
            if (ignore >= 0) orb.layer = ignore;
            orb.transform.SetParent(parent, false);
            orb.transform.localPosition = Vector3.zero;
            orb.transform.localScale = Vector3.one * 0.35f;

            MeshRenderer mr = orb.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            if (beaconMaterial != null)
            {
                mr.sharedMaterial = beaconMaterial;
                beacon = orb.transform;
                return;
            }
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) sh = Shader.Find("Unlit/Color");
            if (sh != null)
            {
                Material m = new Material(sh);
                Color c = beaconColor * 2.5f; c.a = 1f; // HDR boost for bloom
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_Color")) m.SetColor("_Color", c);
                mr.sharedMaterial = m;
            }
            beacon = orb.transform;
        }

        public void SetBeaconMaterial(Material m) { beaconMaterial = m; }

        private static Transform FindDeepChild(Transform root, string childName)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                Transform c = root.GetChild(i);
                if (c.name == childName) return c;
                Transform found = FindDeepChild(c, childName);
                if (found != null) return found;
            }
            return null;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = IsUnlocked ? new Color(0.5f, 1f, 0.4f, 0.4f) : new Color(1f, 0.4f, 0.2f, 0.4f);
            Gizmos.DrawWireSphere(transform.position, interactDistance);
        }
#endif
    }
}
