using UnityEngine;

namespace CaveExplorer
{
    /// <summary>
    /// Wires the gameplay systems together: pause menu ↔ controls, sensitivity slider ↔ mouse look,
    /// footsteps / torches / discoveries ↔ audio and HUD. The handheld torch (FlashlightController) is always lit
    /// and deliberately silent so cave ambience and drips stay audible; only placed torches crackle.
    /// References are assigned by the scene builder; any left empty are found on this object or in the scene.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class CaveGameBootstrap : MonoBehaviour
    {
        public const string PromptGroundTorch = "[T / LMB / RT / A] Place Ground Torch";
        public const string PromptWallTorch = "[T / LMB / RT / A] Mount Wall Torch";
        public const string PromptTooClose = "Too close to another torch";

        [SerializeField] private FirstPersonController firstPerson;
        [SerializeField] private FlashlightController flashlight;
        [SerializeField] private TorchPlacementSystem torchPlacement;
        [SerializeField] private DiscoverySystem discoverySystem;
        [SerializeField] private CaveAudioManager audioManager;
        [SerializeField] private CaveHUDController hud;
        [SerializeField] private LevelExitDoor exitDoor;

        [Header("Level")]
        [Range(1, 5)]
        [SerializeField] private int levelNumber = 1;
        [SerializeField] private string levelName = "The Cave";

        public const string AllDiscoveredHeadline = "ALL DISCOVERIES FOUND";
        public const string AllDiscoveredDetail = "The Level Exit is now unlocked. Proceed to the exit and press [Space / RMB / LT / B] to continue.";

        private GameProgressionManager progression;
        private bool wired;
        private bool gameEnded;
        private string lastPrompt;
        private string lastExitPrompt;

        public int LevelNumber => levelNumber;
        public string LevelName => levelName;

        /// <summary>Called by CaveSceneBuilder when assembling each level scene.</summary>
        public void ConfigureLevelInfo(int number, string name)
        {
            levelNumber = Mathf.Clamp(number, 1, 5);
            levelName = name;
        }

        private void Awake()
        {
            firstPerson = Resolve(firstPerson);
            flashlight = Resolve(flashlight);
            torchPlacement = Resolve(torchPlacement);
            discoverySystem = Resolve(discoverySystem);
            audioManager = Resolve(audioManager);
            hud = Resolve(hud);
            exitDoor = Resolve(exitDoor);
            progression = GameProgressionManager.EnsureInstance();
        }

        private T Resolve<T>(T current) where T : Component
        {
            if (current != null) return current;
            T found = GetComponentInChildren<T>();
            if (found == null) found = FindAnyObjectByType<T>();
            if (found == null) Debug.LogWarning($"[CaveGameBootstrap] No {typeof(T).Name} found; related wiring skipped.");
            return found;
        }

        private void Start()
        {
            if (hud != null)
            {
                hud.OnPauseChanged += HandlePauseChanged;
                hud.OnSensitivityChanged += HandleSensitivityChanged;
                hud.OnStickInversionChanged += HandleStickInversionChanged;
                if (firstPerson != null)
                {
                    hud.SetInitialSensitivity(firstPerson.MouseSensitivity);
                    hud.SetInitialStickInversion(firstPerson.InvertStickX, firstPerson.InvertStickY);
                }
            }
            if (firstPerson != null) firstPerson.OnFootstep += HandleFootstep;
            if (torchPlacement != null) torchPlacement.OnTorchPlaced += HandleTorchPlaced;
            if (discoverySystem != null)
            {
                discoverySystem.RefreshPoints();
                discoverySystem.OnDiscovered += HandleDiscovered;
                discoverySystem.OnAllRegularDiscovered += HandleAllRegularDiscovered;
            }
            if (exitDoor != null)
            {
                if (firstPerson != null) exitDoor.SetPlayer(firstPerson.transform);
                exitDoor.OnExitActivated += HandleExitActivated;
            }
            if (hud != null)
            {
                hud.OnRestartRequested += HandleRestartRequested;
                hud.OnStartGameRequested += HandleStartGameRequested;
            }
            if (discoverySystem != null) discoverySystem.OnAllDiscovered += HandleAllDiscovered;
            wired = true;

            bool showTitle = hud != null && levelNumber == 1 && !progression.HasStartedGame;
            if (showTitle)
            {
                // Live cavern behind the Title Screen: no time freeze, audio on, handheld torch flickers,
                // but player input/torches/exit are locked and the level timer has not begun.
                Time.timeScale = 1f;
                AudioListener.pause = false;
                if (firstPerson != null)
                {
                    firstPerson.IsPaused = true;
                    firstPerson.SetCursorLocked(false);
                }
                if (flashlight != null) flashlight.IsPaused = false;
                if (torchPlacement != null) torchPlacement.IsPaused = true;
                if (exitDoor != null) exitDoor.IsPaused = true;
                hud.SetStats(0, discoverySystem != null ? discoverySystem.TotalCount : 0, 0);
                hud.ShowTitleScreen();
            }
            else
            {
                progression.MarkGameStarted();
                progression.BeginLevel(levelNumber, levelName);
            }

            if (hud != null && !showTitle)
            {
                hud.SetStats(0, discoverySystem != null ? discoverySystem.TotalCount : 0, 0);
                hud.SetLevelInfo(levelNumber, progression.TotalLevels, levelName);
                HandlePauseChanged(hud.IsPaused);
            }

            // A level with no regular discoveries would otherwise be unbeatable.
            if (exitDoor != null && (discoverySystem == null || discoverySystem.RegularTotalCount == 0))
            {
                Debug.LogWarning("[CaveGameBootstrap] No regular discoveries in this level; unlocking the exit immediately.");
                exitDoor.Unlock();
            }
        }

        private void Update()
        {
            if (hud != null && hud.IsTitleScreen) return; // no timer, prompts or compass on the Title Screen
            if (progression != null && !gameEnded && (hud == null || !hud.IsPaused))
                progression.TickLevelTimer(Time.deltaTime);
            if (hud == null) return;
            UpdateExitPrompt();
            UpdateExitCompass();
            if (torchPlacement == null) return;

            string prompt = null;
            if (!hud.IsPaused && !gameEnded)
            {
                if (torchPlacement.IsTargetTooClose) prompt = PromptTooClose;
                else if (torchPlacement.CurrentTargetType == TorchPlacementSystem.TorchPlacementType.Ground) prompt = PromptGroundTorch;
                else if (torchPlacement.CurrentTargetType == TorchPlacementSystem.TorchPlacementType.Wall) prompt = PromptWallTorch;
            }

            if (prompt != lastPrompt)
            {
                lastPrompt = prompt;
                hud.SetTorchPrompt(prompt);
            }
        }

        /// <summary>Drives the upper-right exit compass; only shown once the exit is unlocked.</summary>
        private void UpdateExitCompass()
        {
            Transform playerTransform = firstPerson != null ? firstPerson.transform : null;
            if (exitDoor != null && exitDoor.IsUnlocked && !gameEnded && !hud.IsPaused && playerTransform != null)
            {
                Vector3 flatForward = playerTransform.forward; flatForward.y = 0f;
                Vector3 flatToExit = exitDoor.transform.position - playerTransform.position; flatToExit.y = 0f;
                float angle = Vector3.SignedAngle(flatForward, flatToExit, Vector3.up);
                hud.SetExitCompass(true, angle, flatToExit.magnitude);
            }
            else
            {
                hud.SetExitCompass(false, 0f, 0f);
            }
        }

        private void UpdateExitPrompt()
        {
            string exitPrompt = null;
            if (exitDoor != null && !gameEnded && !hud.IsPaused && !exitDoor.IsPaused)
            {
                int remaining = discoverySystem != null ? discoverySystem.RemainingRegularDiscoveries : 0;
                exitPrompt = exitDoor.GetPromptText(remaining, progression.IsFinalLevel, progression.CurrentLevelIndex + 2);
            }
            if (exitPrompt != lastExitPrompt)
            {
                lastExitPrompt = exitPrompt;
                hud.SetExitPrompt(exitPrompt);
            }
        }

        private void OnDestroy()
        {
            // Never leave the game frozen/muted if this object goes away while paused.
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (!wired) return;
            if (hud != null)
            {
                hud.OnPauseChanged -= HandlePauseChanged;
                hud.OnSensitivityChanged -= HandleSensitivityChanged;
                hud.OnStickInversionChanged -= HandleStickInversionChanged;
                hud.OnRestartRequested -= HandleRestartRequested;
                hud.OnStartGameRequested -= HandleStartGameRequested;
            }
            if (exitDoor != null) exitDoor.OnExitActivated -= HandleExitActivated;
            if (firstPerson != null) firstPerson.OnFootstep -= HandleFootstep;
            if (torchPlacement != null) torchPlacement.OnTorchPlaced -= HandleTorchPlaced;
            if (discoverySystem != null)
            {
                discoverySystem.OnDiscovered -= HandleDiscovered;
                discoverySystem.OnAllRegularDiscovered -= HandleAllRegularDiscovered;
                discoverySystem.OnAllDiscovered -= HandleAllDiscovered;
            }
            wired = false;
        }

        private void HandlePauseChanged(bool paused)
        {
            // Once the ending screen is up, gameplay stays frozen regardless of the pause menu.
            if (gameEnded)
            {
                ApplyFrozen(true);
                AudioListener.pause = false;
                return;
            }
            ApplyFrozen(paused);
            AudioListener.pause = paused;
        }

        private void ApplyFrozen(bool paused)
        {
            if (firstPerson != null)
            {
                firstPerson.IsPaused = paused;
                firstPerson.SetCursorLocked(!paused);
            }
            if (flashlight != null) flashlight.IsPaused = paused;
            if (torchPlacement != null) torchPlacement.IsPaused = paused;
            if (exitDoor != null) exitDoor.IsPaused = paused;
            // Freeze gameplay simulation (particles, flicker, physics) while the menu is open.
            Time.timeScale = paused ? 0f : 1f;
        }

        private void HandleSensitivityChanged(float value)
        {
            if (firstPerson != null) firstPerson.MouseSensitivity = value;
        }

        private void HandleStickInversionChanged(bool invertX, bool invertY)
        {
            if (firstPerson != null) firstPerson.SetStickInversion(invertX, invertY);
        }

        private void HandleFootstep()
        {
            if (audioManager != null) audioManager.PlayFootstep();
        }

        private void HandleTorchPlaced(GameObject torch, TorchPlacementSystem.TorchPlacementType type, Vector3 position)
        {
            if (audioManager != null)
            {
                audioManager.PlayTorchIgnite(position);
                audioManager.AttachTorchCrackle(torch);
            }
            if (progression != null) progression.RecordTorchPlaced();
            RefreshStats();
        }

        private void HandleDiscovered(DiscoveryPoint point, int count, int total)
        {
            if (progression != null)
            {
                progression.RecordDiscoveryTimestamp(point.Title);
                progression.RecordDiscovery(); // includes "Level Exit" so the ending total matches the HUD X / Y and per-level cards
            }
            if (audioManager != null) audioManager.PlayDiscovery();
            if (hud == null) return;
            hud.ShowDiscoveryToast(point.Title, point.Description, count, total);
            hud.SetStats(count, total, torchPlacement != null ? torchPlacement.PlacedTorchCount : 0);
        }

        private void HandleAllRegularDiscovered()
        {
            if (exitDoor != null) exitDoor.Unlock();
            if (audioManager != null) audioManager.PlayDoorUnlock();
            if (hud != null) hud.ShowAllDiscoveredBanner(AllDiscoveredHeadline, AllDiscoveredDetail);
        }

        private void HandleAllDiscovered()
        {
            if (progression != null) progression.StopLevelTimer();
        }

        private void HandleExitActivated()
        {
            if (gameEnded) return;
            // The discovery check is throttled (~5 Hz); force it now so a player who uses the exit the
            // instant the exit prompt appears always discovers and timestamps "Level Exit" first.
            if (discoverySystem != null) discoverySystem.CheckNow();
            progression.StopLevelTimer();
            if (!progression.IsFinalLevel)
            {
                progression.LoadNextLevel();
                return;
            }

            gameEnded = true;
            ApplyFrozen(true);
            AudioListener.pause = false;
            if (hud != null) hud.SetTorchPrompt(null);
            lastPrompt = null;
            if (audioManager != null) audioManager.PlayGameComplete();
            if (hud != null)
            {
                hud.SetExitPrompt(null);
                lastExitPrompt = null;
                hud.ShowEndingScreen(progression.TotalLevels, progression.CumulativeDiscoveries, progression.CumulativeTorchesPlaced);
            }
        }

        private void HandleStartGameRequested()
        {
            if (progression == null || progression.HasStartedGame) return;
            progression.MarkGameStarted();
            if (hud != null) hud.HideTitleScreen();
            if (firstPerson != null)
            {
                firstPerson.IsPaused = false;
                firstPerson.SetCursorLocked(true);
            }
            if (torchPlacement != null) torchPlacement.IsPaused = false;
            if (exitDoor != null) exitDoor.IsPaused = false;
            progression.BeginLevel(levelNumber, levelName);
            if (hud != null)
            {
                hud.SetLevelInfo(levelNumber, progression.TotalLevels, levelName);
                RefreshStats();
            }
        }

        private void HandleRestartRequested()
        {
            if (progression != null) progression.RestartGame();
        }

        private void RefreshStats()
        {
            if (hud == null) return;
            int discovered = discoverySystem != null ? discoverySystem.DiscoveredCount : 0;
            int total = discoverySystem != null ? discoverySystem.TotalCount : 0;
            int torches = torchPlacement != null ? torchPlacement.PlacedTorchCount : 0;
            hud.SetStats(discovered, total, torches);
        }
    }
}
