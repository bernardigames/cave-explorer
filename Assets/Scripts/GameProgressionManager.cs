using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CaveExplorer
{
    public struct DiscoveryTimeRecord
    {
        public string Title;
        public float TimestampSeconds;
    }

    public class LevelRunRecord
    {
        public int LevelNumber;
        public string LevelName;
        public List<DiscoveryTimeRecord> Discoveries = new List<DiscoveryTimeRecord>();
        public float LevelTimeSeconds;
        public bool TimerStopped;
    }

    /// <summary>
    /// Persistent (DontDestroyOnLoad) singleton that tracks the multi-level run: which level is active,
    /// how many levels exist, and cumulative discovery / torch stats for the ending screen.
    /// Levels are the scenes in Build Settings, in order (build index 0 = Level 1).
    /// </summary>
    [DisallowMultipleComponent]
    public class GameProgressionManager : MonoBehaviour
    {
        public const int FallbackTotalLevels = 5;

        public static GameProgressionManager Instance { get; private set; }

        /// <summary>0-based index of the active level (its build index).</summary>
        public int CurrentLevelIndex
        {
            get
            {
                int index = SceneManager.GetActiveScene().buildIndex;
                return index < 0 ? 0 : index;
            }
        }

        /// <summary>Number of levels in the run (scenes in Build Settings, else 5).</summary>
        public int TotalLevels
        {
            get
            {
                int count = SceneManager.sceneCountInBuildSettings;
                return count > 0 ? count : FallbackTotalLevels;
            }
        }

        public int CumulativeDiscoveries { get; private set; }
        public int CumulativeTorchesPlaced { get; private set; }

        public bool IsFinalLevel => CurrentLevelIndex >= TotalLevels - 1;

        private bool loadPending;

        private readonly List<LevelRunRecord> levelRecords = new List<LevelRunRecord>();
        private LevelRunRecord currentRecord;

        public IReadOnlyList<LevelRunRecord> LevelRecords => levelRecords;
        public float CurrentLevelElapsed { get; private set; }
        public bool IsLevelTimerRunning { get; private set; }

        /// <summary>False until the player leaves the Title Screen; Start Over / next level keep it true.</summary>
        public bool HasStartedGame { get; private set; }

        public void MarkGameStarted() => HasStartedGame = true;

        public float TotalGameTimeSeconds
        {
            get
            {
                float total = 0f;
                for (int i = 0; i < levelRecords.Count; i++) total += levelRecords[i].LevelTimeSeconds;
                return total;
            }
        }

        /// <summary>Starts (or restarts) the timer for a level; re-entering a level replaces its record.</summary>
        public void BeginLevel(int levelNumber, string levelName)
        {
            levelRecords.RemoveAll(r => r.LevelNumber == levelNumber);
            currentRecord = new LevelRunRecord { LevelNumber = levelNumber, LevelName = levelName };
            levelRecords.Add(currentRecord);
            levelRecords.Sort((a, b) => a.LevelNumber.CompareTo(b.LevelNumber));
            CurrentLevelElapsed = 0f;
            IsLevelTimerRunning = true;
        }

        /// <summary>Advance with scaled Time.deltaTime so the timer pauses while timeScale is 0.</summary>
        public void TickLevelTimer(float deltaTime)
        {
            if (!IsLevelTimerRunning || deltaTime <= 0f) return;
            CurrentLevelElapsed += deltaTime;
            if (currentRecord != null) currentRecord.LevelTimeSeconds = CurrentLevelElapsed;
        }

        /// <summary>Records a discovery at the current level time (once per title); returns the timestamp.</summary>
        public float RecordDiscoveryTimestamp(string title)
        {
            if (currentRecord == null) return CurrentLevelElapsed;
            for (int i = 0; i < currentRecord.Discoveries.Count; i++)
                if (currentRecord.Discoveries[i].Title == title) return currentRecord.Discoveries[i].TimestampSeconds;
            currentRecord.Discoveries.Add(new DiscoveryTimeRecord { Title = title, TimestampSeconds = CurrentLevelElapsed });
            return CurrentLevelElapsed;
        }

        /// <summary>Freezes the level timer (idempotent).</summary>
        public void StopLevelTimer()
        {
            if (currentRecord != null && !currentRecord.TimerStopped)
            {
                currentRecord.LevelTimeSeconds = CurrentLevelElapsed;
                currentRecord.TimerStopped = true;
            }
            IsLevelTimerRunning = false;
        }

        /// <summary>Formats as mm:ss.f, or h:mm:ss.f at one hour or more.</summary>
        public static string FormatTime(float seconds)
        {
            if (seconds < 0f || float.IsNaN(seconds)) seconds = 0f;
            long tenths = (long)(seconds * 10f);
            long totalSeconds = tenths / 10;
            long t = tenths % 10, s = totalSeconds % 60, m = (totalSeconds / 60) % 60, h = totalSeconds / 3600;
            return h > 0 ? $"{h}:{m:00}:{s:00}.{t}" : $"{m:00}:{s:00}.{t}";
        }

        /// <summary>Returns the singleton, creating it if missing (so play can start from any level scene).</summary>
        public static GameProgressionManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameProgressionManager existing = FindAnyObjectByType<GameProgressionManager>();
            if (existing != null)
            {
                existing.Adopt();
                return existing;
            }
            var go = new GameObject("GameProgressionManager");
            return go.AddComponent<GameProgressionManager>();
        }

        // Reset the static when entering play mode with domain reload disabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { if (Instance != null) Instance.HasStartedGame = false; Instance = null; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Adopt();
        }

        private void Adopt()
        {
            Instance = this;
            if (transform.parent != null) transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
        }

        private void OnEnable() => SceneManager.sceneLoaded += HandleSceneLoaded;
        private void OnDisable() => SceneManager.sceneLoaded -= HandleSceneLoaded;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode) => loadPending = false;

        public void RecordDiscovery() => CumulativeDiscoveries++;
        public void RecordTorchPlaced() => CumulativeTorchesPlaced++;

        /// <summary>Loads the next level scene. Does nothing on the final level.</summary>
        public void LoadNextLevel()
        {
            if (loadPending) return;
            HasStartedGame = true;
            int next = CurrentLevelIndex + 1;
            if (next >= SceneManager.sceneCountInBuildSettings)
            {
                Debug.LogWarning($"[GameProgressionManager] No scene at build index {next}; cannot load next level.");
                return;
            }
            ResetTimeAndAudio();
            loadPending = true;
            SceneManager.LoadScene(next);
        }

        /// <summary>Clears run stats and returns to Level 1 (build index 0).</summary>
        public void RestartGame()
        {
            if (loadPending) return;
            HasStartedGame = true;
            CumulativeDiscoveries = 0;
            CumulativeTorchesPlaced = 0;
            levelRecords.Clear();
            currentRecord = null;
            CurrentLevelElapsed = 0f;
            IsLevelTimerRunning = false;
            ResetTimeAndAudio();
            loadPending = true;
            SceneManager.LoadScene(0);
        }

        private static void ResetTimeAndAudio()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }
    }
}
