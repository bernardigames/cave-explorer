using System;
using System.Collections.Generic;
using UnityEngine;

namespace CaveExplorer
{
    /// <summary>
    /// Tracks the player's distance to every <see cref="DiscoveryPoint"/> (at ~5 Hz) and raises
    /// <see cref="OnDiscovered"/> the first time the player enters a point's radius.
    /// </summary>
    public class DiscoverySystem : MonoBehaviour
    {
        [Tooltip("Transform whose position is tested. Defaults to the FirstPersonController, else this transform.")]
        [SerializeField] private Transform player;
        [Tooltip("Seconds between proximity checks.")]
        [SerializeField] private float checkInterval = 0.2f;

        /// <summary>(point, discoveredCount, totalCount)</summary>
        public event Action<DiscoveryPoint, int, int> OnDiscovered;
        /// <summary>Raised once when every point has been discovered.</summary>
        public event Action OnAllDiscovered;
        /// <summary>Raised once when every non-exit (regular) point has been discovered — unlocks the Level Exit.</summary>
        public event Action OnAllRegularDiscovered;

        private const float MaxVerticalOffset = 3.5f;

        private readonly List<DiscoveryPoint> points = new List<DiscoveryPoint>();
        private float nextCheckTime;
        private bool allDiscoveredRaised;
        private bool allRegularDiscoveredRaised;

        public IReadOnlyList<DiscoveryPoint> Points => points;
        public int DiscoveredCount { get; private set; }
        public int TotalCount => points.Count;
        public bool AllDiscovered => points.Count > 0 && DiscoveredCount >= points.Count;

        /// <summary>Discovered points excluding the Level Exit.</summary>
        public int RegularDiscoveredCount { get; private set; }
        /// <summary>Total points excluding the Level Exit.</summary>
        public int RegularTotalCount { get; private set; }
        public bool AllRegularDiscovered => RegularTotalCount > 0 && RegularDiscoveredCount >= RegularTotalCount;
        public int RemainingRegularDiscoveries => Mathf.Max(0, RegularTotalCount - RegularDiscoveredCount);

        private void Awake()
        {
            if (player == null)
            {
                FirstPersonController fpc = GetComponentInParent<FirstPersonController>();
                if (fpc == null) fpc = FindAnyObjectByType<FirstPersonController>();
                player = fpc != null ? fpc.transform : transform;
            }
        }

        private void Start()
        {
            RefreshPoints();
        }

        /// <summary>Re-reads the registered points (call after spawning new ones at runtime).</summary>
        public void RefreshPoints()
        {
            IReadOnlyList<DiscoveryPoint> all = DiscoveryPoint.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (!points.Contains(all[i])) points.Add(all[i]);
            }
            points.RemoveAll(p => p == null);
            points.Sort((a, b) => string.CompareOrdinal(a.DiscoveryId, b.DiscoveryId));
            RecountDiscovered();
        }

        public void SetPlayer(Transform playerTransform) => player = playerTransform;

        private void Update()
        {
            if (Time.time < nextCheckTime || player == null) return;
            CheckNow();
        }

        /// <summary>
        /// Runs the proximity check immediately against every undiscovered point, bypassing the
        /// ~5 Hz throttle. Call before acting on something that depends on discovery state (e.g. the
        /// Level Exit being activated the same frame the player reaches it).
        /// </summary>
        public void CheckNow()
        {
            if (player == null) return;
            nextCheckTime = Time.time + checkInterval;

            if (points.Count != DiscoveryPoint.All.Count) RefreshPoints();

            Vector3 pos = player.position;
            for (int i = 0; i < points.Count; i++)
            {
                DiscoveryPoint p = points[i];
                if (p == null || p.IsDiscovered) continue;
                if (IsWithinRadius(p, pos) && p.MarkDiscovered())
                {
                    DiscoveredCount++;
                    if (!p.IsExitDiscovery) RegularDiscoveredCount++;
                    OnDiscovered?.Invoke(p, DiscoveredCount, points.Count);
                }
            }

            RaiseCompletionEvents();
        }

        /// <summary>
        /// Horizontal (XZ) distance test with a generous vertical guard, so the player's pivot/eye
        /// height offset relative to a point doesn't shrink the effective discovery radius.
        /// </summary>
        private static bool IsWithinRadius(DiscoveryPoint p, Vector3 playerPos)
        {
            Vector3 d = p.transform.position - playerPos;
            if (Mathf.Abs(d.y) > Mathf.Max(MaxVerticalOffset, p.DiscoveryRadius)) return false;
            float r = p.DiscoveryRadius;
            return d.x * d.x + d.z * d.z <= r * r;
        }

        private void RaiseCompletionEvents()
        {
            // Regular first so the exit unlocks before any "everything found" listeners run.
            if (!allRegularDiscoveredRaised && AllRegularDiscovered)
            {
                allRegularDiscoveredRaised = true;
                OnAllRegularDiscovered?.Invoke();
            }
            if (!allDiscoveredRaised && AllDiscovered)
            {
                allDiscoveredRaised = true;
                OnAllDiscovered?.Invoke();
            }
        }

        private void RecountDiscovered()
        {
            int n = 0, regular = 0, regularDiscovered = 0;
            for (int i = 0; i < points.Count; i++)
            {
                DiscoveryPoint p = points[i];
                if (p == null) continue;
                if (p.IsDiscovered) n++;
                if (p.IsExitDiscovery) continue;
                regular++;
                if (p.IsDiscovered) regularDiscovered++;
            }
            DiscoveredCount = n;
            RegularTotalCount = regular;
            RegularDiscoveredCount = regularDiscovered;
        }
    }
}
