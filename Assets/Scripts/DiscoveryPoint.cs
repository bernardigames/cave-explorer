using System.Collections.Generic;
using UnityEngine;

namespace CaveExplorer
{
    /// <summary>
    /// A point of interest the player discovers by walking within <see cref="DiscoveryRadius"/>.
    /// Self-registers in <see cref="All"/> so <see cref="DiscoverySystem"/> needs no scene search.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class DiscoveryPoint : MonoBehaviour
    {
        [SerializeField] private string discoveryId = "discovery_01";
        [SerializeField] private string title = "Unnamed Discovery";
        [TextArea(2, 6)]
        [SerializeField] private string description = "";
        [SerializeField] private float discoveryRadius = 5.0f;
        [Tooltip("Marks the Level Exit discovery; it does not count toward unlocking the exit.")]
        [SerializeField] private bool isExitDiscovery;

        private static readonly List<DiscoveryPoint> registry = new List<DiscoveryPoint>();

        /// <summary>All enabled discovery points in loaded scenes.</summary>
        public static IReadOnlyList<DiscoveryPoint> All => registry;

        public string DiscoveryId => discoveryId;
        public string Title => title;
        public string Description => description;
        public float DiscoveryRadius => discoveryRadius;
        public bool IsExitDiscovery => isExitDiscovery;
        public bool IsDiscovered { get; private set; }

        /// <summary>Runtime setup for procedurally assembled scenes.</summary>
        public void Configure(string id, string displayTitle, string displayDescription, float radius = 5.0f, bool exitDiscovery = false)
        {
            discoveryId = id;
            title = displayTitle;
            description = displayDescription;
            discoveryRadius = radius;
            isExitDiscovery = exitDiscovery;
        }

        /// <summary>Marks discovered. Returns false if it already was.</summary>
        internal bool MarkDiscovered()
        {
            if (IsDiscovered) return false;
            IsDiscovered = true;
            return true;
        }

        private void OnEnable()
        {
            if (!registry.Contains(this)) registry.Add(this);
        }

        private void OnDisable()
        {
            registry.Remove(this);
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            Gizmos.color = IsDiscovered ? new Color(0.3f, 1f, 0.4f, 0.35f) : new Color(1f, 0.85f, 0.2f, 0.35f);
            Gizmos.DrawWireSphere(transform.position, discoveryRadius);
        }
#endif
    }
}
