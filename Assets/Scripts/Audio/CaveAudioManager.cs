using UnityEngine;

namespace CaveExplorer
{
    /// <summary>
    /// Manages all procedural subterranean audio: looping 2D cave ambience, periodic 3D
    /// spatialized water drips around the listener, footsteps,
    /// torch ignition &amp; 3D torch crackle loops, and atmospheric discovery swells.
    /// </summary>
    public class CaveAudioManager : MonoBehaviour
    {
        [Header("Volumes")]
        [SerializeField, Range(0f, 1f)] private float ambienceVolume = 0.42f;
        [SerializeField, Range(0f, 1f)] private float dripVolume = 0.55f;
        [SerializeField, Range(0f, 1f)] private float walkFootstepVolume = 0.46f;
        [SerializeField, Range(0f, 1f)] private float torchIgniteVolume = 0.72f;
        [SerializeField, Range(0f, 1f)] private float torchCrackleVolume = 0.45f;
        [SerializeField, Range(0f, 1f)] private float discoveryVolume = 0.58f;
        [SerializeField, Range(0f, 1f)] private float doorUnlockVolume = 0.72f;
        [SerializeField, Range(0f, 1f)] private float gameCompleteVolume = 0.68f;

        [Header("Ambient Water Drips")]
        [SerializeField] private float minDripInterval = 4f;
        [SerializeField] private float maxDripInterval = 11f;
        [SerializeField] private float minDripDistance = 6f;
        [SerializeField] private float maxDripDistance = 18f;

        [Header("Torch 3D Spatialization")]
        [SerializeField] private float torchMinDistance = 1.5f;
        [SerializeField] private float torchMaxDistance = 14f;

        private AudioClip ambienceClip;
        private AudioClip[] waterDripClips;
        private AudioClip[] footstepClips;
        private AudioClip torchIgniteClip;
        private AudioClip torchCrackleLoopClip;
        private AudioClip discoveryClip;
        private AudioClip doorUnlockClip;
        private AudioClip gameCompleteClip;

        private AudioSource ambienceSource;
        private AudioSource sfx2DSource;
        private AudioSource discoverySource;
        private AudioSource[] spatialPool;
        private int spatialPoolCursor;

        private float nextDripTimer;
        private int lastFootstepIndex = -1;
        private int lastDripIndex = -1;

        private void Awake()
        {
            GenerateClips();
            SetupAudioSources();
            ScheduleNextDrip();
        }

        private void Start()
        {
            if (ambienceSource != null && ambienceClip != null && !ambienceSource.isPlaying)
            {
                ambienceSource.Play();
            }
        }

        private void Update()
        {
            if (waterDripClips == null || waterDripClips.Length == 0)
            {
                return;
            }

            nextDripTimer -= Time.deltaTime;
            if (nextDripTimer <= 0f)
            {
                PlayAmbientWaterDrip();
                ScheduleNextDrip();
            }
        }

        private void OnDestroy()
        {
            DestroyClip(ref ambienceClip);
            DestroyClipArray(ref waterDripClips);
            DestroyClipArray(ref footstepClips);
            DestroyClip(ref torchIgniteClip);
            DestroyClip(ref torchCrackleLoopClip);
            DestroyClip(ref discoveryClip);
            DestroyClip(ref doorUnlockClip);
            DestroyClip(ref gameCompleteClip);
        }

        /// <summary>
        /// Plays a randomized gravelly cave footstep sound.
        /// </summary>
        public void PlayFootstep()
        {
            if (sfx2DSource == null || footstepClips == null || footstepClips.Length == 0)
            {
                return;
            }

            int idx = PickNonRepeatingIndex(footstepClips.Length, ref lastFootstepIndex);
            AudioClip clip = footstepClips[idx];
            if (clip == null) return;

            sfx2DSource.pitch = Random.Range(0.90f, 1.05f);

            sfx2DSource.PlayOneShot(clip, walkFootstepVolume * Random.Range(0.90f, 1.08f));
        }

        /// <summary>
        /// Plays a 3D spatialized flame whoosh &amp; initial crackle at the given world position.
        /// </summary>
        public void PlayTorchIgnite(Vector3 worldPos)
        {
            if (torchIgniteClip == null)
            {
                return;
            }

            AudioSource src = AcquireSpatialSource();
            if (src == null) return;

            src.transform.position = worldPos;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = 2.0f;
            src.maxDistance = 20.0f;
            src.pitch = Random.Range(0.94f, 1.06f);
            src.volume = torchIgniteVolume;
            src.clip = torchIgniteClip;
            src.Play();
        }

        /// <summary>
        /// Attaches a looping 3D spatialized crackle AudioSource to a placed torch GameObject.
        /// </summary>
        public void AttachTorchCrackle(GameObject torchObj)
        {
            if (torchObj == null || torchCrackleLoopClip == null)
            {
                return;
            }

            AudioSource src = torchObj.GetComponent<AudioSource>();
            if (src == null)
            {
                src = torchObj.AddComponent<AudioSource>();
            }

            src.clip = torchCrackleLoopClip;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = torchMinDistance;
            src.maxDistance = torchMaxDistance;
            src.dopplerLevel = 0f;
            src.volume = torchCrackleVolume;
            src.pitch = Random.Range(0.93f, 1.07f);

            // Randomize start phase so nearby torches never phase-lock
            if (torchCrackleLoopClip.length > 0.1f)
            {
                src.time = Random.Range(0f, torchCrackleLoopClip.length * 0.95f);
            }

            src.Play();
        }

        /// <summary>
        /// Plays the eerie, resonant subterranean harmonic swell for a discovery.
        /// </summary>
        public void PlayDiscovery()
        {
            if (discoverySource == null || discoveryClip == null)
            {
                return;
            }

            discoverySource.PlayOneShot(discoveryClip, discoveryVolume);
        }

        /// <summary>
        /// Plays the heavy subterranean stone grinding, iron bolt clunk, and cavern boom
        /// when a level exit door unlocks (routed through pitch-locked discoverySource).
        /// </summary>
        public void PlayDoorUnlock()
        {
            if (discoverySource == null || doorUnlockClip == null)
            {
                return;
            }

            discoverySource.PlayOneShot(doorUnlockClip, doorUnlockVolume);
        }

        /// <summary>
        /// Plays the haunting-yet-triumphant resonant chord swell upon completing the expedition
        /// (routed through pitch-locked discoverySource).
        /// </summary>
        public void PlayGameComplete()
        {
            if (discoverySource == null || gameCompleteClip == null)
            {
                return;
            }

            discoverySource.PlayOneShot(gameCompleteClip, gameCompleteVolume);
        }

        private void GenerateClips()
        {
            ambienceClip = CaveAudioGenerator.CreateCaveAmbienceClip();
            waterDripClips = CaveAudioGenerator.CreateWaterDripClips(4);
            footstepClips = CaveAudioGenerator.CreateFootstepClips(4);
            torchIgniteClip = CaveAudioGenerator.CreateTorchIgniteClip();
            torchCrackleLoopClip = CaveAudioGenerator.CreateTorchCrackleLoopClip();
            discoveryClip = CaveAudioGenerator.CreateDiscoveryChimeClip();
            doorUnlockClip = CaveAudioGenerator.CreateDoorUnlockClip();
            gameCompleteClip = CaveAudioGenerator.CreateGameCompleteClip();
        }

        private void SetupAudioSources()
        {
            // Dedicated 2D looping ambience source
            var ambienceGo = new GameObject("CaveAmbienceSource");
            ambienceGo.transform.SetParent(transform, false);
            ambienceSource = ambienceGo.AddComponent<AudioSource>();
            ambienceSource.clip = ambienceClip;
            ambienceSource.loop = true;
            ambienceSource.playOnAwake = false;
            ambienceSource.spatialBlend = 0f;
            ambienceSource.volume = ambienceVolume;

            // Dedicated 2D one-shot SFX source (footsteps, clicks)
            var sfxGo = new GameObject("CaveSFX2DSource");
            sfxGo.transform.SetParent(transform, false);
            sfx2DSource = sfxGo.AddComponent<AudioSource>();
            sfx2DSource.loop = false;
            sfx2DSource.playOnAwake = false;
            sfx2DSource.spatialBlend = 0f;

            // Dedicated 2D discovery harmonic swell source (fixed pitch = 1f, never mutated)
            var discoveryGo = new GameObject("CaveDiscoverySource");
            discoveryGo.transform.SetParent(transform, false);
            discoverySource = discoveryGo.AddComponent<AudioSource>();
            discoverySource.loop = false;
            discoverySource.playOnAwake = false;
            discoverySource.spatialBlend = 0f;
            discoverySource.pitch = 1f;

            // Small reusable pool of 3D spatial sources for drips & torch ignitions
            const int poolSize = 4;
            spatialPool = new AudioSource[poolSize];
            for (int i = 0; i < poolSize; i++)
            {
                var go = new GameObject($"CaveSpatialSFX_{i}");
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.loop = false;
                src.playOnAwake = false;
                src.spatialBlend = 1f;
                src.rolloffMode = AudioRolloffMode.Logarithmic;
                src.dopplerLevel = 0f;
                spatialPool[i] = src;
            }
        }

        private void PlayAmbientWaterDrip()
        {
            AudioSource src = AcquireSpatialSource();
            if (src == null) return;

            Vector3 listenerPos = GetListenerPosition();
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float dist = Random.Range(minDripDistance, maxDripDistance);
            float heightOffset = Random.Range(-1.5f, 4.0f);

            Vector3 offset = new Vector3(Mathf.Cos(angle) * dist, heightOffset, Mathf.Sin(angle) * dist);
            src.transform.position = listenerPos + offset;

            int idx = PickNonRepeatingIndex(waterDripClips.Length, ref lastDripIndex);
            AudioClip clip = waterDripClips[idx];
            if (clip == null) return;

            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = 2.5f;
            src.maxDistance = 26f;
            src.pitch = Random.Range(0.86f, 1.18f);
            src.volume = dripVolume * Random.Range(0.75f, 1.0f);
            src.clip = clip;
            src.Play();
        }

        private Vector3 GetListenerPosition()
        {
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                return mainCam.transform.position;
            }

            return transform.position;
        }

        private AudioSource AcquireSpatialSource()
        {
            if (spatialPool == null || spatialPool.Length == 0)
            {
                return null;
            }

            // Prefer an idle source first
            for (int i = 0; i < spatialPool.Length; i++)
            {
                if (spatialPool[i] != null && !spatialPool[i].isPlaying)
                {
                    return spatialPool[i];
                }
            }

            // Otherwise round-robin recycle the oldest slot
            AudioSource fallback = spatialPool[spatialPoolCursor];
            spatialPoolCursor = (spatialPoolCursor + 1) % spatialPool.Length;
            return fallback;
        }

        private void ScheduleNextDrip()
        {
            float min = Mathf.Max(0.5f, minDripInterval);
            float max = Mathf.Max(min, maxDripInterval);
            nextDripTimer = Random.Range(min, max);
        }

        private static int PickNonRepeatingIndex(int count, ref int lastIndex)
        {
            if (count <= 1)
            {
                lastIndex = 0;
                return 0;
            }

            int idx = Random.Range(0, count);
            if (idx == lastIndex)
            {
                idx = (idx + 1) % count;
            }
            lastIndex = idx;
            return idx;
        }

        private static void DestroyClip(ref AudioClip clip)
        {
            if (clip != null)
            {
                Destroy(clip);
                clip = null;
            }
        }

        private static void DestroyClipArray(ref AudioClip[] clips)
        {
            if (clips == null) return;
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null)
                {
                    Destroy(clips[i]);
                    clips[i] = null;
                }
            }
            clips = null;
        }
    }
}
