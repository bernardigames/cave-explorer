using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CaveExplorer
{
    /// <summary>
    /// Minimal dark-atmospheric runtime HUD and Pause Menu controller.
    /// Renders via resolution-scaled IMGUI (1920x1080 virtual canvas) so it requires zero external
    /// UI packages (com.unity.ugui is not installed in this project) and works seamlessly with
    /// Unity 6's New Input System (Escape to pause, mouse clicks/sliders in Pause Menu).
    /// </summary>
    public class CaveHUDController : MonoBehaviour
    {
        private const float RefWidth = 1920f;
        private const float RefHeight = 1080f;

        private const float MinSensitivity = 0.02f;
        private const float MaxSensitivity = 0.35f;
        private const float SliderThumbWidth = 18f;
        private const float SliderThumbHeight = 20f;
        private const float SliderTrackHeight = 8f;

        [Header("Timing")]
        [SerializeField] private float controlHintHoldSeconds = 12f;
        [SerializeField] private float controlHintFadeSeconds = 2.5f;
        [SerializeField] private float toastFadeInSeconds = 0.55f;
        [SerializeField] private float toastHoldSeconds = 4.5f;
        [SerializeField] private float toastFadeOutSeconds = 1.0f;
        [SerializeField] private float allDiscoveredFadeInSeconds = 0.55f;
        [SerializeField] private float allDiscoveredHoldSeconds = 6.0f;
        [SerializeField] private float allDiscoveredFadeOutSeconds = 1.1f;
        [SerializeField] private float levelArrivalFadeInSeconds = 0.55f;
        [SerializeField] private float levelArrivalHoldSeconds = 2.6f;
        [SerializeField] private float levelArrivalFadeOutSeconds = 1.0f;

        [Header("Cursor Ownership")]
        [SerializeField] private bool lockCursorOnStart = true;

        /// <summary>Fired when pause state changes (true = paused, false = resumed).</summary>
        public event Action<bool> OnPauseChanged;

        /// <summary>Fired when the player adjusts the mouse sensitivity slider (0.02 - 0.35).</summary>
        public event Action<float> OnSensitivityChanged;

        public event Action<bool, bool> OnStickInversionChanged;

        /// <summary>Fired when the player selects Start Over on the Ending Screen.</summary>
        public event Action OnRestartRequested;

        /// <summary>Fired when the player starts the game from the Title Screen.</summary>
        public event Action OnStartGameRequested;

        /// <summary>Whether the game is currently paused.</summary>
        public bool IsPaused => isPaused;

        /// <summary>Whether the Title Screen is currently displayed.</summary>
        public bool IsTitleScreen => isTitleScreen;

        private bool isTitleScreen;
        private bool isPaused;
        private bool isEndingScreen;
        private float mouseSensitivity = 0.10f;
        private bool invertStickX;
        private bool invertStickY = true;
        private string torchPrompt;
        private string exitPrompt;
        private int discoveredCount;
        private int totalDiscoveries = 7;
        private int torchesPlaced;

        // Level indicator & level arrival title state
        private int currentLevelNumber;
        private int currentTotalLevels;
        private string currentLevelName;
        private bool levelArrivalActive;
        private float levelArrivalTimer;

        // Control hint fade timer
        private float elapsedSinceStart;

        // Discovery toast state
        private bool toastActive;
        private string toastTitle;
        private string toastDescription;
        private float toastTimer;

        // All-discovered warm-gold banner state
        private bool allDiscoveredActive;
        private string allDiscoveredHeadline;
        private string allDiscoveredDetail;
        private float allDiscoveredTimer;

        // Upper-right exit compass state (visible only once the Level Exit is unlocked)
        private bool exitCompassVisible;
        private float exitCompassAngle;
        private float exitCompassDistance;

        // Ending screen stats & mouse interaction state
        private int endingLevelsCleared;
        private int endingTotalDiscoveries;
        private int endingTotalTorches;
        private bool hoverStartOver;
        private bool hoverExitGame;
        private float endingScrollY;
        private float endingMaxScrollY;

        // Runtime procedural textures & cached styles
        private Texture2D texDarkBackdrop;
        private Texture2D texTitleBackdrop;
        private Texture2D texEndingBackdrop;
        private Texture2D texPanelBg;
        private Texture2D texCardBg;
        private Texture2D texPanelBorder;
        private Texture2D texAmberAccent;
        private Texture2D texGoldPanelBg;
        private Texture2D texGoldBorder;
        private Texture2D texGoldAccent;
        private Texture2D texPromptBackdrop;
        private Texture2D texReticleDot;
        private Texture2D texBtnNormal;
        private Texture2D texBtnHover;
        private Texture2D texBtnActive;
        private Texture2D texSliderTrack;
        private Texture2D texSliderThumb;
        private Texture2D texCompassNeedle;

        // Title screen mouse interaction state (driven by InputSystem Mouse.current)
        private bool hoverTitleStart;
        private bool hoverTitleExit;

        // Pause menu mouse interaction state (driven by InputSystem Mouse.current)
        private bool hoverResume;
        private bool hoverQuit;
        private bool hoverSlider;
        private bool hoverInvertX;
        private bool hoverInvertY;
        private bool selectInvertY;
        private bool isDraggingSlider;
        private bool mouseLeftPressed;

        // Application.Quit is a no-op in browsers, so Quit/Exit buttons are hidden in WebGL players.
#if UNITY_WEBGL && !UNITY_EDITOR
        private static readonly bool QuitSupported = false;
#else
        private static readonly bool QuitSupported = true;
#endif

        // WebGL: the browser releases Pointer Lock on Escape without Unity seeing the key, so a
        // locked -> unlocked transition while playing is treated as a pause request.
#if UNITY_WEBGL && !UNITY_EDITOR
        private bool cursorWasLocked;
#endif

        private Font runtimeFont;
        private bool stylesInitialized;
        private GUIStyle styleStats;
        private GUIStyle styleLevelLabel;
        private GUIStyle styleLevelArrivalTag;
        private GUIStyle styleLevelArrivalName;
        private GUIStyle styleHint;
        private GUIStyle stylePrompt;
        private GUIStyle styleExitPrompt;
        private GUIStyle styleToastHeader;
        private GUIStyle styleToastBody;
        private GUIStyle styleGoldBannerHeader;
        private GUIStyle styleGoldBannerDetail;
        private GUIStyle stylePauseTitle;
        private GUIStyle stylePauseSubtitle;
        private GUIStyle stylePauseLabel;
        private GUIStyle stylePauseValue;
        private GUIStyle styleButtonLabel;
        private GUIStyle styleEndingTitle;
        private GUIStyle styleEndingSubtitle;
        private GUIStyle styleSummaryLabel;
        private GUIStyle styleSummaryValue;
        private GUIStyle styleCardHeaderLeft;
        private GUIStyle styleCardHeaderRight;
        private GUIStyle styleDiscoveryName;
        private GUIStyle styleDiscoveryTime;
        private GUIStyle styleCompassLabel;
        private GUIStyle styleTitleHeading;
        private GUIStyle styleTitleTagline;
        private GUIStyle styleTitleObjective;
        private GUIStyle styleTitleControls;
        private GUIStyle styleTitleHint;

        private void Awake()
        {
            runtimeFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            CreateTextures();
        }

        private void Start()
        {
            if (lockCursorOnStart && !isPaused && !isTitleScreen && !isEndingScreen)
            {
                ApplyCursorState(false);
            }
        }

        private void Update()
        {
            if (isTitleScreen)
            {
                UpdateTitleScreenInput();
                return;
            }

            if (isEndingScreen)
            {
                UpdateEndingScreenInput();
                return;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            bool cursorLocked = Cursor.lockState == CursorLockMode.Locked;
            if (cursorWasLocked && !cursorLocked && !isPaused)
            {
                SetPaused(true);
                cursorWasLocked = false;
                return;
            }
            cursorWasLocked = Cursor.lockState == CursorLockMode.Locked;
#endif

            if (!isPaused)
            {
                elapsedSinceStart += Time.unscaledDeltaTime;

                if (levelArrivalActive)
                {
                    levelArrivalTimer += Time.unscaledDeltaTime;
                    float totalArrivalDuration = levelArrivalFadeInSeconds + levelArrivalHoldSeconds + levelArrivalFadeOutSeconds;
                    if (levelArrivalTimer >= totalArrivalDuration)
                    {
                        levelArrivalActive = false;
                    }
                }

                if (allDiscoveredActive)
                {
                    allDiscoveredTimer += Time.unscaledDeltaTime;
                    float totalAllDiscoveredDuration = allDiscoveredFadeInSeconds + allDiscoveredHoldSeconds + allDiscoveredFadeOutSeconds;
                    if (allDiscoveredTimer >= totalAllDiscoveredDuration)
                    {
                        allDiscoveredActive = false;
                    }
                }

                if (toastActive)
                {
                    toastTimer += Time.unscaledDeltaTime;
                    float totalToastDuration = toastFadeInSeconds + toastHoldSeconds + toastFadeOutSeconds;
                    if (toastTimer >= totalToastDuration)
                    {
                        toastActive = false;
                    }
                }
            }

            Keyboard kb = Keyboard.current;
            Gamepad gamepad = Gamepad.current;
            if ((kb != null && kb.escapeKey.wasPressedThisFrame)
                || (gamepad != null && gamepad.startButton.wasPressedThisFrame))
            {
                SetPaused(!isPaused);
                return;
            }

            if (isPaused)
            {
                UpdatePauseMenuGamepadInput(gamepad);
                UpdatePauseMenuMouseInput();
            }
            else
            {
                ResetPauseMenuInputState();
            }
        }

        private void OnDestroy()
        {
            DestroyTex(ref texDarkBackdrop);
            DestroyTex(ref texTitleBackdrop);
            DestroyTex(ref texEndingBackdrop);
            DestroyTex(ref texPanelBg);
            DestroyTex(ref texCardBg);
            DestroyTex(ref texPanelBorder);
            DestroyTex(ref texAmberAccent);
            DestroyTex(ref texGoldPanelBg);
            DestroyTex(ref texGoldBorder);
            DestroyTex(ref texGoldAccent);
            DestroyTex(ref texPromptBackdrop);
            DestroyTex(ref texReticleDot);
            DestroyTex(ref texBtnNormal);
            DestroyTex(ref texBtnHover);
            DestroyTex(ref texBtnActive);
            DestroyTex(ref texSliderTrack);
            DestroyTex(ref texSliderThumb);
            DestroyTex(ref texCompassNeedle);
        }

        /// <summary>
        /// Sets the contextual torch placement prompt beneath the reticle.
        /// Pass null or empty string to hide the prompt.
        /// </summary>
        public void SetTorchPrompt(string promptText)
        {
            torchPrompt = string.IsNullOrWhiteSpace(promptText) ? null : promptText;
        }

        /// <summary>
        /// Sets the level exit prompt displayed prominently beneath the center reticle,
        /// taking visual priority over <see cref="SetTorchPrompt"/> when non-empty.
        /// </summary>
        public void SetExitPrompt(string promptText)
        {
            exitPrompt = string.IsNullOrWhiteSpace(promptText) ? null : promptText;
        }

        /// <summary>
        /// Sets the current level indicator shown in the top-left corner and briefly fades in
        /// a clean level arrival title.
        /// </summary>
        public void SetLevelInfo(int levelNumber, int totalLevels, string levelName)
        {
            if (isEndingScreen)
            {
                isEndingScreen = false;
                ResetEndingScreenInputState();
                ApplyCursorState(isPaused);
            }

            currentLevelNumber = Mathf.Max(1, levelNumber);
            currentTotalLevels = Mathf.Max(currentLevelNumber, totalLevels);
            currentLevelName = string.IsNullOrWhiteSpace(levelName) ? string.Empty : levelName.Trim();

            allDiscoveredActive = false;
            exitCompassVisible = false;
            levelArrivalTimer = 0f;
            levelArrivalActive = true;
        }

        /// <summary>
        /// Updates the upper-right Exit Compass shown only once the Level Exit is unlocked.
        /// <paramref name="relativeAngleDegrees"/> is the signed horizontal angle where 0° = ahead (up),
        /// +90° = right, -90° = left, and ±180° = behind (down).
        /// </summary>
        public void SetExitCompass(bool visible, float relativeAngleDegrees, float distanceMeters)
        {
            exitCompassVisible = visible;
            exitCompassAngle = relativeAngleDegrees;
            exitCompassDistance = Mathf.Max(0f, distanceMeters);
        }

        /// <summary>
        /// Updates the subtle top-right HUD counters and Pause Menu progress summary.
        /// </summary>
        public void SetStats(int discovered, int total, int placedTorches)
        {
            discoveredCount = Mathf.Max(0, discovered);
            totalDiscoveries = Mathf.Max(0, total);
            torchesPlaced = Mathf.Max(0, placedTorches);
        }

        /// <summary>
        /// Displays an atmospheric top-center discovery banner and updates the discovery count.
        /// Yields to an active all-discovered banner so the unlock notice is never clobbered.
        /// </summary>
        public void ShowDiscoveryToast(string title, string description, int discovered, int total)
        {
            discoveredCount = Mathf.Max(0, discovered);
            totalDiscoveries = Mathf.Max(0, total);

            if (allDiscoveredActive || isEndingScreen || isTitleScreen)
            {
                return;
            }

            toastTitle = string.IsNullOrWhiteSpace(title) ? "Unknown Cavern" : title.Trim();
            toastDescription = description ?? string.Empty;
            toastTimer = 0f;
            toastActive = true;
        }

        /// <summary>
        /// Displays a distinct warm-gold top-center notification banner informing the player that
        /// all discoveries have been found and the Level Exit is now unlocked.
        /// Takes immediate precedence over any normal discovery toast.
        /// </summary>
        public void ShowAllDiscoveredBanner(string headline, string detail)
        {
            if (isEndingScreen || isTitleScreen)
            {
                return;
            }

            toastActive = false;
            allDiscoveredHeadline = string.IsNullOrWhiteSpace(headline) ? "ALL DISCOVERIES FOUND" : headline.Trim();
            allDiscoveredDetail = detail ?? string.Empty;
            allDiscoveredTimer = 0f;
            allDiscoveredActive = true;
        }

        /// <summary>
        /// Enters Title Screen mode, suppresses the gameplay HUD and Pause Menu / Escape toggle,
        /// and unlocks the cursor so the player can start the expedition over the live cavern backdrop.
        /// </summary>
        public void ShowTitleScreen()
        {
            isTitleScreen = true;
            isPaused = false;
            isEndingScreen = false;

            torchPrompt = null;
            exitPrompt = null;
            toastActive = false;
            allDiscoveredActive = false;
            exitCompassVisible = false;

            ResetPauseMenuInputState();
            ResetEndingScreenInputState();
            ResetTitleScreenInputState();
            ApplyCursorState(true);
#if UNITY_WEBGL && !UNITY_EDITOR
            cursorWasLocked = false;
#endif
        }

        /// <summary>
        /// Exits Title Screen mode and clears title hover state so the gameplay HUD appears immediately.
        /// </summary>
        public void HideTitleScreen()
        {
            isTitleScreen = false;
            elapsedSinceStart = 0f;
            ResetTitleScreenInputState();
            ApplyCursorState(isPaused);
#if UNITY_WEBGL && !UNITY_EDITOR
            cursorWasLocked = Cursor.lockState == CursorLockMode.Locked;
#endif
        }

        /// <summary>
        /// Enters Ending Screen mode, suppresses the Pause Menu / Escape toggle, clears HUD prompts,
        /// and displays the expedition completion summary with Start Over and Exit Game buttons.
        /// </summary>
        public void ShowEndingScreen(int levelsCleared, int totalDiscoveries, int totalTorches)
        {
            isTitleScreen = false;
            isEndingScreen = true;
            isPaused = false;

            endingLevelsCleared = Mathf.Max(0, levelsCleared);
            endingTotalDiscoveries = Mathf.Max(0, totalDiscoveries);
            endingTotalTorches = Mathf.Max(0, totalTorches);

            torchPrompt = null;
            exitPrompt = null;
            toastActive = false;
            allDiscoveredActive = false;
            levelArrivalActive = false;
            exitCompassVisible = false;

            ResetPauseMenuInputState();
            ResetEndingScreenInputState();
            ApplyCursorState(true);
        }

        /// <summary>
        /// Sets the initial mouse sensitivity shown on the Pause Menu slider without firing <see cref="OnSensitivityChanged"/>.
        /// </summary>
        public void SetInitialSensitivity(float value)
        {
            mouseSensitivity = Mathf.Clamp(value, MinSensitivity, MaxSensitivity);
        }

        public void SetInitialStickInversion(bool invertX, bool invertY)
        {
            invertStickX = invertX;
            invertStickY = invertY;
        }

        /// <summary>
        /// Explicitly sets pause state, cursor lock, and raises <see cref="OnPauseChanged"/>.
        /// </summary>
        public void SetPaused(bool paused)
        {
            if ((isEndingScreen || isTitleScreen) && paused)
            {
                return;
            }

            if (isPaused == paused)
            {
                return;
            }

            isPaused = paused;
            selectInvertY = false;
            if (!isPaused)
            {
                ResetPauseMenuInputState();
            }
            ApplyCursorState(isPaused);
            OnPauseChanged?.Invoke(isPaused);
        }

        private void ResetPauseMenuInputState()
        {
            hoverResume = false;
            hoverQuit = false;
            hoverSlider = false;
            hoverInvertX = false;
            hoverInvertY = false;
            isDraggingSlider = false;
            mouseLeftPressed = false;
        }

        private void ResetEndingScreenInputState()
        {
            hoverStartOver = false;
            hoverExitGame = false;
            mouseLeftPressed = false;
            endingScrollY = 0f;
            endingMaxScrollY = 0f;
        }

        private void ResetTitleScreenInputState()
        {
            hoverTitleStart = false;
            hoverTitleExit = false;
            mouseLeftPressed = false;
        }

        private static void GetVirtualCanvas(out float scale, out float virtualWidth, out float virtualHeight)
        {
            scale = Mathf.Min(Screen.width / RefWidth, Screen.height / RefHeight);
            if (scale <= 0.01f) scale = 1f;
            virtualWidth = Screen.width / scale;
            virtualHeight = Screen.height / scale;
        }

        private static void GetPauseMenuRects(
            float vw,
            float vh,
            out Rect panelRect,
            out Rect sliderRect,
            out Rect invertXRect,
            out Rect invertYRect,
            out Rect resumeRect,
            out Rect quitRect)
        {
            const float panelW = 520f;
            const float panelH = 550f;
            float px = (vw - panelW) * 0.5f;
            float py = (vh - panelH) * 0.5f;
            float innerX = px + 44f;
            float innerW = panelW - 88f;

            panelRect = new Rect(px, py, panelW, panelH);
            sliderRect = new Rect(innerX, py + 250f, innerW, 24f);
            const float toggleGap = 12f;
            float toggleWidth = (innerW - toggleGap) * 0.5f;
            invertXRect = new Rect(innerX, py + 298f, toggleWidth, 44f);
            invertYRect = new Rect(invertXRect.xMax + toggleGap, invertXRect.y, toggleWidth, invertXRect.height);
            resumeRect = new Rect(innerX, py + 384f, innerW, 50f);
            quitRect = new Rect(innerX, py + 448f, innerW, 50f);
        }

        private static void GetEndingScreenRects(
            float vw,
            float vh,
            out Rect panelRect,
            out Rect startOverRect,
            out Rect exitGameRect)
        {
            const float panelW = 1360f;
            const float panelH = 920f;
            float px = (vw - panelW) * 0.5f;
            float py = (vh - panelH) * 0.5f;

            const float btnW = 280f;
            const float btnH = 48f;
            const float btnGap = 28f;
            float totalBtnsW = QuitSupported ? (btnW * 2f + btnGap) : btnW;
            float btnStartX = px + (panelW - totalBtnsW) * 0.5f;
            float btnY = py + panelH - btnH - 24f;

            panelRect = new Rect(px, py, panelW, panelH);
            startOverRect = new Rect(btnStartX, btnY, btnW, btnH);
            exitGameRect = new Rect(btnStartX + btnW + btnGap, btnY, btnW, btnH);
        }

        private static void GetTitleScreenRects(
            float vw,
            float vh,
            out Rect panelRect,
            out Rect startRect,
            out Rect exitRect)
        {
            const float panelW = 860f;
            const float panelH = 450f;
            float px = (vw - panelW) * 0.5f;
            float py = (vh - panelH) * 0.5f;

            const float btnW = 280f;
            const float btnH = 54f;
            const float btnGap = 28f;
            float totalBtnsW = QuitSupported ? (btnW * 2f + btnGap) : btnW;
            float btnStartX = px + (panelW - totalBtnsW) * 0.5f;
            float btnY = py + 314f;

            panelRect = new Rect(px, py, panelW, panelH);
            startRect = new Rect(btnStartX, btnY, btnW, btnH);
            exitRect = new Rect(btnStartX + btnW + btnGap, btnY, btnW, btnH);
        }

        private void UpdateTitleScreenInput()
        {
            Keyboard kb = Keyboard.current;
            if ((kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                || (Gamepad.current?.buttonSouth.wasPressedThisFrame ?? false))
            {
                ResetTitleScreenInputState();
                OnStartGameRequested?.Invoke();
                return;
            }

            if (Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                ResetTitleScreenInputState();
                return;
            }

            GetVirtualCanvas(out float scale, out float vw, out float vh);
            Vector2 screenPos = mouse.position.ReadValue();
            Vector2 virtualMouse = new Vector2(
                screenPos.x / scale,
                (Screen.height - screenPos.y) / scale);

            GetTitleScreenRects(vw, vh, out _, out Rect startRect, out Rect exitRect);

            mouseLeftPressed = mouse.leftButton.isPressed;
            hoverTitleStart = startRect.Contains(virtualMouse);
            hoverTitleExit = QuitSupported && exitRect.Contains(virtualMouse);

            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (hoverTitleStart)
                {
                    ResetTitleScreenInputState();
                    OnStartGameRequested?.Invoke();
                }
                else if (hoverTitleExit)
                {
                    QuitToDesktop();
                }
            }
        }

        private void UpdateEndingScreenInput()
        {
            Gamepad gamepad = Gamepad.current;
            if (gamepad != null)
            {
                if (gamepad.buttonSouth.wasPressedThisFrame)
                {
                    RestartFromEndingScreen();
                    return;
                }

                float scroll = gamepad.rightStick.ReadValue().y * 450f * Time.unscaledDeltaTime;
                endingScrollY = Mathf.Clamp(endingScrollY - scroll, 0f, endingMaxScrollY);
            }

            if (Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                hoverStartOver = false;
                hoverExitGame = false;
                mouseLeftPressed = false;
                return;
            }

            GetVirtualCanvas(out float scale, out float vw, out float vh);
            Vector2 screenPos = mouse.position.ReadValue();
            Vector2 virtualMouse = new Vector2(
                screenPos.x / scale,
                (Screen.height - screenPos.y) / scale);

            GetEndingScreenRects(vw, vh, out _, out Rect startOverRect, out Rect exitGameRect);

            if (endingMaxScrollY > 0.5f)
            {
                float scrollDelta = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scrollDelta) > 0.01f)
                {
                    float scrollStep = Mathf.Sign(scrollDelta) * Mathf.Max(28f, Mathf.Abs(scrollDelta) * 0.35f);
                    endingScrollY = Mathf.Clamp(endingScrollY - scrollStep, 0f, endingMaxScrollY);
                }
            }
            else
            {
                endingScrollY = 0f;
            }

            mouseLeftPressed = mouse.leftButton.isPressed;
            hoverStartOver = startOverRect.Contains(virtualMouse);
            hoverExitGame = QuitSupported && exitGameRect.Contains(virtualMouse);

            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (hoverStartOver)
                {
                    RestartFromEndingScreen();
                }
                else if (hoverExitGame)
                {
                    QuitToDesktop();
                }
            }
        }

        private void RestartFromEndingScreen()
        {
            isEndingScreen = false;
            ResetEndingScreenInputState();
            ApplyCursorState(false);
            OnRestartRequested?.Invoke();
        }

        private void UpdatePauseMenuGamepadInput(Gamepad gamepad)
        {
            if (gamepad == null) return;

            if (gamepad.dpad.left.wasPressedThisFrame) selectInvertY = false;
            if (gamepad.dpad.right.wasPressedThisFrame) selectInvertY = true;
            if (gamepad.buttonSouth.wasPressedThisFrame) ToggleStickInversion(selectInvertY);
        }

        private void ToggleStickInversion(bool vertical)
        {
            if (vertical) invertStickY = !invertStickY;
            else invertStickX = !invertStickX;
            OnStickInversionChanged?.Invoke(invertStickX, invertStickY);
        }

        private void UpdatePauseMenuMouseInput()
        {
            if (Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                ResetPauseMenuInputState();
                return;
            }

            GetVirtualCanvas(out float scale, out float vw, out float vh);
            Vector2 screenPos = mouse.position.ReadValue();
            Vector2 virtualMouse = new Vector2(
                screenPos.x / scale,
                (Screen.height - screenPos.y) / scale);

            GetPauseMenuRects(vw, vh, out _, out Rect sliderRect,
                out Rect invertXRect, out Rect invertYRect, out Rect resumeRect, out Rect quitRect);

            mouseLeftPressed = mouse.leftButton.isPressed;
            hoverSlider = sliderRect.Contains(virtualMouse);
            hoverInvertX = !isDraggingSlider && invertXRect.Contains(virtualMouse);
            hoverInvertY = !isDraggingSlider && invertYRect.Contains(virtualMouse);
            hoverResume = !isDraggingSlider && resumeRect.Contains(virtualMouse);
            hoverQuit = QuitSupported && !isDraggingSlider && quitRect.Contains(virtualMouse);

            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (hoverSlider)
                {
                    isDraggingSlider = true;
                    UpdateSensitivityFromSliderX(virtualMouse.x, sliderRect);
                }
                else if (hoverInvertX || hoverInvertY)
                {
                    selectInvertY = hoverInvertY;
                    ToggleStickInversion(selectInvertY);
                }
                else if (hoverResume)
                {
                    SetPaused(false);
                }
                else if (hoverQuit)
                {
                    QuitToDesktop();
                }
            }
            else if (isDraggingSlider)
            {
                if (mouseLeftPressed)
                {
                    UpdateSensitivityFromSliderX(virtualMouse.x, sliderRect);
                }
                else
                {
                    isDraggingSlider = false;
                }
            }
        }

        private void UpdateSensitivityFromSliderX(float mouseX, Rect sliderRect)
        {
            float usableWidth = Mathf.Max(1f, sliderRect.width - SliderThumbWidth);
            float t = Mathf.Clamp01((mouseX - (sliderRect.x + SliderThumbWidth * 0.5f)) / usableWidth);
            float newSensitivity = Mathf.Lerp(MinSensitivity, MaxSensitivity, t);
            if (Mathf.Abs(newSensitivity - mouseSensitivity) > 0.0005f)
            {
                mouseSensitivity = Mathf.Clamp(newSensitivity, MinSensitivity, MaxSensitivity);
                OnSensitivityChanged?.Invoke(mouseSensitivity);
            }
        }

        private void ApplyCursorState(bool unlocked)
        {
            Cursor.lockState = unlocked ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = unlocked;
        }

        private void OnGUI()
        {
            if (Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }

            EnsureStyles();

            // Uniform scale-with-screen-size mapping (1920x1080 reference, height-matched width)
            GetVirtualCanvas(out float scale, out float virtualWidth, out float virtualHeight);

            Matrix4x4 prevMatrix = GUI.matrix;
            Color prevColor = GUI.color;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            if (isTitleScreen)
            {
                DrawTitleScreen(virtualWidth, virtualHeight);
            }
            else if (isEndingScreen)
            {
                DrawEndingScreen(virtualWidth, virtualHeight);
            }
            else
            {
                DrawTopLeftLevelIndicator();
                DrawTopRightStats(virtualWidth);
                DrawBottomLeftControlHint(virtualHeight);

                if (!isPaused)
                {
                    DrawCenterReticleAndPrompt(virtualWidth, virtualHeight);

                    if (exitCompassVisible)
                    {
                        DrawExitCompass(virtualWidth);
                    }

                    if (levelArrivalActive)
                    {
                        DrawLevelArrivalTitle(virtualWidth, virtualHeight);
                    }
                }

                if (allDiscoveredActive)
                {
                    DrawAllDiscoveredBanner(virtualWidth);
                }
                else if (toastActive)
                {
                    DrawDiscoveryToast(virtualWidth);
                }

                if (isPaused)
                {
                    DrawPauseMenu(virtualWidth, virtualHeight);
                }
            }

            GUI.color = prevColor;
            GUI.matrix = prevMatrix;
        }

        private void DrawTopLeftLevelIndicator()
        {
            if (currentLevelNumber <= 0)
            {
                return;
            }

            string label = string.IsNullOrEmpty(currentLevelName)
                ? $"Level {currentLevelNumber} / {currentTotalLevels}"
                : $"Level {currentLevelNumber} / {currentTotalLevels}  \u2014  {currentLevelName}";

            Color textCol = new Color(0.86f, 0.81f, 0.72f, isPaused ? 0.45f : 0.78f);
            DrawShadowedLabel(new Rect(36f, 28f, 760f, 30f), label, styleLevelLabel, textCol);
        }

        private void DrawLevelArrivalTitle(float vw, float vh)
        {
            float alpha;
            if (levelArrivalTimer < levelArrivalFadeInSeconds)
            {
                alpha = Mathf.SmoothStep(0f, 1f, levelArrivalTimer / Mathf.Max(0.05f, levelArrivalFadeInSeconds));
            }
            else if (levelArrivalTimer < levelArrivalFadeInSeconds + levelArrivalHoldSeconds)
            {
                alpha = 1f;
            }
            else
            {
                float outElapsed = levelArrivalTimer - (levelArrivalFadeInSeconds + levelArrivalHoldSeconds);
                alpha = 1f - Mathf.SmoothStep(0f, 1f, outElapsed / Mathf.Max(0.05f, levelArrivalFadeOutSeconds));
            }

            if (alpha <= 0.01f) return;

            float bandW = 760f;
            float x = (vw - bandW) * 0.5f;
            float y = vh * 0.25f + (1f - alpha) * 8f;

            string levelTag = $"LEVEL {currentLevelNumber} OF {currentTotalLevels}";
            DrawShadowedLabel(new Rect(x, y, bandW, 28f), levelTag, styleLevelArrivalTag, new Color(0.92f, 0.76f, 0.46f, alpha * 0.90f));

            GUI.color = new Color(1f, 1f, 1f, alpha * 0.55f);
            GUI.DrawTexture(new Rect((vw - 220f) * 0.5f, y + 32f, 220f, 2f), texAmberAccent);
            GUI.color = Color.white;

            if (!string.IsNullOrEmpty(currentLevelName))
            {
                DrawShadowedLabel(new Rect(x, y + 40f, bandW, 48f), currentLevelName, styleLevelArrivalName, new Color(0.95f, 0.91f, 0.84f, alpha * 0.96f));
            }
        }

        private void DrawCenterReticleAndPrompt(float vw, float vh)
        {
            float cx = vw * 0.5f;
            float cy = vh * 0.5f;
            bool hasExitPrompt = !string.IsNullOrEmpty(exitPrompt);
            bool hasTorchPrompt = !string.IsNullOrEmpty(torchPrompt);
            bool hasPrompt = hasExitPrompt || hasTorchPrompt;

            // Tiny subtle center reticle dot
            float dotSize = hasPrompt ? 8f : 6f;
            GUI.color = hasExitPrompt
                ? new Color(1.0f, 0.85f, 0.48f, 0.94f)
                : (hasTorchPrompt
                    ? new Color(0.92f, 0.78f, 0.55f, 0.85f)
                    : new Color(0.85f, 0.82f, 0.76f, 0.36f));

            if (texReticleDot != null)
            {
                GUI.DrawTexture(new Rect(cx - dotSize * 0.5f, cy - dotSize * 0.5f, dotSize, dotSize), texReticleDot);
            }

            if (hasExitPrompt)
            {
                const float promptW = 760f;
                const float promptH = 42f;
                Rect bgRect = new Rect(cx - promptW * 0.5f, cy + 20f, promptW, promptH);
                if (texPromptBackdrop != null)
                {
                    GUI.color = Color.white;
                    GUI.DrawTexture(bgRect, texPromptBackdrop);
                    GUI.DrawTexture(new Rect(bgRect.x + 24f, bgRect.y, bgRect.width - 48f, 2f), texGoldAccent);
                }

                DrawShadowedLabel(bgRect, exitPrompt, styleExitPrompt, new Color(0.98f, 0.88f, 0.62f, 0.98f));
            }
            else if (hasTorchPrompt)
            {
                Rect promptRect = new Rect(cx - 260f, cy + 20f, 520f, 34f);
                DrawShadowedLabel(promptRect, torchPrompt, stylePrompt, new Color(0.92f, 0.84f, 0.68f, 0.88f));
            }

            GUI.color = Color.white;
        }

        private void DrawTopRightStats(float vw)
        {
            float rightMargin = 36f;
            float topMargin = 28f;
            float boxWidth = 340f;
            float x = vw - boxWidth - rightMargin;

            Color textCol = new Color(0.84f, 0.80f, 0.72f, isPaused ? 0.45f : 0.76f);
            string discoveriesLine = $"Discoveries: {discoveredCount} / {totalDiscoveries}";
            string torchesLine = $"Torches Placed: {torchesPlaced}";

            DrawShadowedLabel(new Rect(x, topMargin, boxWidth, 30f), discoveriesLine, styleStats, textCol);
            DrawShadowedLabel(new Rect(x, topMargin + 30f, boxWidth, 30f), torchesLine, styleStats, new Color(textCol.r, textCol.g, textCol.b, textCol.a * 0.88f));

            GameProgressionManager prog = GameProgressionManager.Instance;
            if (prog != null)
            {
                string timeLine = $"Time: {GameProgressionManager.FormatTime(prog.CurrentLevelElapsed)}";
                Color timeCol = prog.IsLevelTimerRunning
                    ? new Color(textCol.r, textCol.g, textCol.b, textCol.a * 0.84f)
                    : new Color(0.98f, 0.84f, 0.48f, isPaused ? 0.50f : 0.94f);
                DrawShadowedLabel(new Rect(x, topMargin + 60f, boxWidth, 30f), timeLine, styleStats, timeCol);
            }
        }

        private void DrawExitCompass(float vw)
        {
            const float rightMargin = 36f;
            const float dialSize = 78f;
            const float dialY = 132f;

            float dialX = vw - rightMargin - dialSize;
            Rect dialRect = new Rect(dialX, dialY, dialSize, dialSize);
            Vector2 dialCenter = new Vector2(dialX + dialSize * 0.5f, dialY + dialSize * 0.5f);

            if (texCompassNeedle != null)
            {
                Matrix4x4 prevMatrix = GUI.matrix;
                GUI.matrix = prevMatrix
                    * Matrix4x4.Translate(new Vector3(dialCenter.x, dialCenter.y, 0f))
                    * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, exitCompassAngle))
                    * Matrix4x4.Translate(new Vector3(-dialCenter.x, -dialCenter.y, 0f));
                GUI.color = Color.white;
                GUI.DrawTexture(dialRect, texCompassNeedle);
                GUI.matrix = prevMatrix;
            }

            const float labelW = 136f;
            float labelX = Mathf.Min(dialCenter.x - labelW * 0.5f, vw - 20f - labelW);
            string distanceLabel = $"EXIT \u2022 {Mathf.RoundToInt(exitCompassDistance)}m";
            DrawShadowedLabel(
                new Rect(labelX, dialY + dialSize + 4f, labelW, 24f),
                distanceLabel,
                styleCompassLabel,
                new Color(0.76f, 0.94f, 0.72f, 0.94f));

            GUI.color = Color.white;
        }

        private const string GamepadControls = "Left Stick / D-pad Move & Turn  •  Right Stick Look  •  RT / A Place Torch  •  LT / B Use Exit  •  Menu Pause";

        private void DrawBottomLeftControlHint(float vh)
        {
            float alpha = 0.72f;
            if (elapsedSinceStart > controlHintHoldSeconds)
            {
                float fadeProgress = Mathf.Clamp01((elapsedSinceStart - controlHintHoldSeconds) / Mathf.Max(0.1f, controlHintFadeSeconds));
                alpha = Mathf.Lerp(0.72f, 0.25f, fadeProgress);
            }

            if (isPaused)
            {
                alpha *= 0.4f;
            }

            string hintText = Gamepad.current != null
                ? GamepadControls
                : "WASD Move  •  T / LMB Place Torch  •  Space / RMB Enter Exit  •  Esc Pause";
            Rect rect = new Rect(36f, vh - 56f, 960f, 32f);
            DrawShadowedLabel(rect, hintText, styleHint, new Color(0.78f, 0.75f, 0.69f, alpha));
        }

        private void DrawDiscoveryToast(float vw)
        {
            float alpha;
            if (toastTimer < toastFadeInSeconds)
            {
                alpha = Mathf.SmoothStep(0f, 1f, toastTimer / Mathf.Max(0.05f, toastFadeInSeconds));
            }
            else if (toastTimer < toastFadeInSeconds + toastHoldSeconds)
            {
                alpha = 1f;
            }
            else
            {
                float outElapsed = toastTimer - (toastFadeInSeconds + toastHoldSeconds);
                alpha = 1f - Mathf.SmoothStep(0f, 1f, outElapsed / Mathf.Max(0.05f, toastFadeOutSeconds));
            }

            if (alpha <= 0.01f) return;

            float bannerW = 680f;
            float bannerH = string.IsNullOrEmpty(toastDescription) ? 74f : 112f;
            float x = (vw - bannerW) * 0.5f;
            float y = 52f + (1f - alpha) * -10f;

            Rect panelRect = new Rect(x, y, bannerW, bannerH);

            GUI.color = new Color(1f, 1f, 1f, alpha * 0.88f);
            GUI.DrawTexture(panelRect, texPanelBg);

            // Subtle amber top accent rule
            GUI.color = new Color(1f, 1f, 1f, alpha * 0.78f);
            GUI.DrawTexture(new Rect(x + 24f, y, bannerW - 48f, 2f), texAmberAccent);

            string header = $"DISCOVERED: {toastTitle.ToUpperInvariant()}";
            DrawShadowedLabel(new Rect(x + 24f, y + 16f, bannerW - 48f, 36f), header, styleToastHeader, new Color(0.93f, 0.77f, 0.50f, alpha));

            if (!string.IsNullOrEmpty(toastDescription))
            {
                DrawShadowedLabel(new Rect(x + 28f, y + 54f, bannerW - 56f, 48f), toastDescription, styleToastBody, new Color(0.83f, 0.80f, 0.74f, alpha * 0.92f));
            }

            GUI.color = Color.white;
        }

        private void DrawAllDiscoveredBanner(float vw)
        {
            float alpha;
            if (allDiscoveredTimer < allDiscoveredFadeInSeconds)
            {
                alpha = Mathf.SmoothStep(0f, 1f, allDiscoveredTimer / Mathf.Max(0.05f, allDiscoveredFadeInSeconds));
            }
            else if (allDiscoveredTimer < allDiscoveredFadeInSeconds + allDiscoveredHoldSeconds)
            {
                alpha = 1f;
            }
            else
            {
                float outElapsed = allDiscoveredTimer - (allDiscoveredFadeInSeconds + allDiscoveredHoldSeconds);
                alpha = 1f - Mathf.SmoothStep(0f, 1f, outElapsed / Mathf.Max(0.05f, allDiscoveredFadeOutSeconds));
            }

            if (alpha <= 0.01f) return;

            float bannerW = 760f;
            float bannerH = string.IsNullOrEmpty(allDiscoveredDetail) ? 84f : 122f;
            float x = (vw - bannerW) * 0.5f;
            float y = 48f + (1f - alpha) * -10f;

            Rect panelRect = new Rect(x, y, bannerW, bannerH);

            GUI.color = new Color(1f, 1f, 1f, alpha * 0.90f);
            GUI.DrawTexture(new Rect(x - 1f, y - 1f, bannerW + 2f, bannerH + 2f), texGoldBorder);
            GUI.DrawTexture(panelRect, texGoldPanelBg);

            // Warm-gold top & bottom ceremonial accent rules
            GUI.color = new Color(1f, 1f, 1f, alpha * 0.95f);
            GUI.DrawTexture(new Rect(x + 28f, y, bannerW - 56f, 3f), texGoldAccent);
            GUI.DrawTexture(new Rect(x + 64f, y + bannerH - 2f, bannerW - 128f, 2f), texGoldAccent);

            DrawShadowedLabel(
                new Rect(x + 24f, y + 18f, bannerW - 48f, 38f),
                allDiscoveredHeadline.ToUpperInvariant(),
                styleGoldBannerHeader,
                new Color(1.0f, 0.86f, 0.45f, alpha));

            if (!string.IsNullOrEmpty(allDiscoveredDetail))
            {
                DrawShadowedLabel(
                    new Rect(x + 32f, y + 60f, bannerW - 64f, 48f),
                    allDiscoveredDetail,
                    styleGoldBannerDetail,
                    new Color(0.95f, 0.90f, 0.78f, alpha * 0.95f));
            }

            GUI.color = Color.white;
        }

        private void DrawTitleScreen(float vw, float vh)
        {
            // Dark translucent atmospheric backdrop allowing the live flickering cavern to show through
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(0f, 0f, vw, vh), texTitleBackdrop);

            GetTitleScreenRects(vw, vh, out Rect panelRect, out Rect startRect, out Rect exitRect);
            float px = panelRect.x;
            float py = panelRect.y;
            float panelW = panelRect.width;
            float panelH = panelRect.height;

            // Framed obsidian card with warm-gold border & ceremonial top/bottom amber accents
            GUI.DrawTexture(new Rect(px - 1f, py - 1f, panelW + 2f, panelH + 2f), texGoldBorder);
            GUI.DrawTexture(panelRect, texPanelBg);
            GUI.DrawTexture(new Rect(px + 56f, py, panelW - 112f, 3f), texGoldAccent);
            GUI.DrawTexture(new Rect(px + 120f, py + panelH - 2f, panelW - 240f, 2f), texAmberAccent);

            float innerX = px + 48f;
            float innerW = panelW - 96f;

            // Bold centered title with warm pale-parchment / amber glow aesthetic
            DrawShadowedLabel(
                new Rect(innerX, py + 38f, innerW, 64f),
                "CAVE EXPLORER",
                styleTitleHeading,
                new Color(0.98f, 0.87f, 0.62f, 0.98f));

            // Centered amber divider rule
            GUI.color = new Color(1f, 1f, 1f, 0.78f);
            GUI.DrawTexture(new Rect(px + (panelW - 260f) * 0.5f, py + 112f, 260f, 2f), texAmberAccent);
            GUI.color = Color.white;

            // Atmospheric tagline
            DrawShadowedLabel(
                new Rect(innerX, py + 128f, innerW, 32f),
                "Five subterranean depths. One flickering torch.",
                styleTitleTagline,
                new Color(0.94f, 0.83f, 0.60f, 0.94f));

            // Short objective line
            DrawShadowedLabel(
                new Rect(innerX, py + 166f, innerW, 28f),
                "Find every discovery to unlock the exit and descend deeper.",
                styleTitleObjective,
                new Color(0.82f, 0.79f, 0.73f, 0.90f));

            // Compact horizontal controls legend inside a recessed bar
            Rect legendRect = new Rect(innerX, py + 216f, innerW, 46f);
            GUI.DrawTexture(new Rect(legendRect.x - 1f, legendRect.y - 1f, legendRect.width + 2f, legendRect.height + 2f), texPanelBorder);
            GUI.DrawTexture(legendRect, texCardBg);
            DrawShadowedLabel(
                legendRect,
                Gamepad.current != null
                    ? GamepadControls
                    : "WASD Move  •  Mouse Look  •  T / LMB Place Torch  •  Space / RMB Enter Exit  •  Esc Pause",
                styleTitleControls,
                new Color(0.86f, 0.82f, 0.74f, 0.92f));

            // Thin divider above action buttons
            GUI.color = new Color(1f, 1f, 1f, 0.28f);
            GUI.DrawTexture(new Rect(innerX, py + 286f, innerW, 1f), texPanelBorder);
            GUI.color = Color.white;

            // Primary CTA button (warm amber-gold accent) & desktop-only Exit button
            DrawPrimaryButton(startRect, "Enter the Caves", hoverTitleStart, hoverTitleStart && mouseLeftPressed);
            if (QuitSupported)
            {
                DrawPauseButton(exitRect, "Exit Game", hoverTitleExit, hoverTitleExit && mouseLeftPressed);
            }

            // Subtle keyboard shortcut hint
            DrawShadowedLabel(
                new Rect(innerX, py + 382f, innerW, 24f),
                "Press Enter, Space, or A / Cross to begin",
                styleTitleHint,
                new Color(0.70f, 0.66f, 0.59f, 0.72f));
        }

        private void DrawPrimaryButton(Rect rect, string label, bool hovered, bool pressed)
        {
            Texture2D bg = pressed ? texBtnActive : (hovered ? texBtnHover : texGoldPanelBg);
            Texture2D border = (hovered || pressed) ? texGoldAccent : texGoldBorder;
            Color textColor = pressed
                ? new Color(1.0f, 0.94f, 0.76f, 1f)
                : (hovered ? new Color(1.0f, 0.90f, 0.62f, 1f) : new Color(0.96f, 0.85f, 0.58f, 0.98f));

            GUI.DrawTexture(new Rect(rect.x - 1f, rect.y - 1f, rect.width + 2f, rect.height + 2f), border);
            GUI.DrawTexture(rect, bg);
            GUI.color = new Color(1f, 1f, 1f, hovered ? 0.95f : 0.65f);
            GUI.DrawTexture(new Rect(rect.x + 16f, rect.y, rect.width - 32f, 2f), texGoldAccent);
            GUI.color = textColor;
            GUI.Label(rect, label, styleButtonLabel);
            GUI.color = Color.white;
        }

        private void DrawEndingScreen(float vw, float vh)
        {
            // Deep dark atmospheric full-screen overlay
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(0f, 0f, vw, vh), texEndingBackdrop);

            GetEndingScreenRects(vw, vh, out Rect panelRect, out Rect startOverRect, out Rect exitGameRect);
            float px = panelRect.x;
            float py = panelRect.y;
            float panelW = panelRect.width;
            float panelH = panelRect.height;

            // Outer warm-gold border + obsidian card background
            GUI.DrawTexture(new Rect(px - 1f, py - 1f, panelW + 2f, panelH + 2f), texGoldBorder);
            GUI.DrawTexture(panelRect, texPanelBg);
            GUI.DrawTexture(new Rect(px + 48f, py, panelW - 96f, 3f), texGoldAccent);

            float innerX = px + 40f;
            float innerW = panelW - 80f;
            float cursorY = py + 22f;

            // Title & subtitle
            DrawShadowedLabel(
                new Rect(innerX, cursorY, innerW, 42f),
                "EXPEDITION COMPLETE",
                styleEndingTitle,
                new Color(0.98f, 0.85f, 0.50f, 0.98f));
            cursorY += 42f;

            DrawShadowedLabel(
                new Rect(innerX, cursorY, innerW, 24f),
                "You conquered the depths and returned to the surface.",
                styleEndingSubtitle,
                new Color(0.84f, 0.80f, 0.72f, 0.90f));
            cursorY += 32f;

            // Thin divider
            GUI.color = new Color(1f, 1f, 1f, 0.35f);
            GUI.DrawTexture(new Rect(innerX, cursorY, innerW, 1f), texGoldBorder);
            GUI.color = Color.white;
            cursorY += 12f;

            // Top summary bar (4 columns)
            GameProgressionManager prog = GameProgressionManager.Instance;
            string totalTimeText = prog != null
                ? GameProgressionManager.FormatTime(prog.TotalGameTimeSeconds)
                : GameProgressionManager.FormatTime(0f);

            float colW = innerW * 0.25f;
            DrawSummaryCell(innerX, cursorY, colW, "FULL GAME TIME", totalTimeText, new Color(1.0f, 0.86f, 0.46f, 0.98f));
            DrawSummaryCell(innerX + colW, cursorY, colW, "LEVELS CLEARED", $"{endingLevelsCleared} / {endingLevelsCleared}", new Color(0.93f, 0.85f, 0.68f, 0.95f));
            DrawSummaryCell(innerX + colW * 2f, cursorY, colW, "TOTAL DISCOVERIES", endingTotalDiscoveries.ToString(), new Color(0.93f, 0.85f, 0.68f, 0.95f));
            DrawSummaryCell(innerX + colW * 3f, cursorY, colW, "TORCHES PLACED", endingTotalTorches.ToString(), new Color(0.93f, 0.85f, 0.68f, 0.95f));
            cursorY += 54f;

            // Thin divider before level cards
            GUI.color = new Color(1f, 1f, 1f, 0.28f);
            GUI.DrawTexture(new Rect(innerX, cursorY, innerW, 1f), texPanelBorder);
            GUI.color = Color.white;
            cursorY += 14f;

            // Per-level discovery breakdown grid
            float cardsAreaHeight = (startOverRect.y - 18f) - cursorY;
            Rect cardsAreaRect = new Rect(innerX, cursorY, innerW, Mathf.Max(80f, cardsAreaHeight));
            DrawEndingLevelCards(cardsAreaRect, prog != null ? prog.LevelRecords : null);

            // Start Over & Exit Game buttons (driven by InputSystem Mouse.current)
            DrawPauseButton(startOverRect, Gamepad.current != null ? "Start Over (A / Cross)" : "Start Over", hoverStartOver, hoverStartOver && mouseLeftPressed);
            if (QuitSupported)
            {
                DrawPauseButton(exitGameRect, "Exit Game", hoverExitGame, hoverExitGame && mouseLeftPressed);
            }
        }

        private void DrawSummaryCell(float x, float y, float width, string label, string value, Color valueColor)
        {
            DrawShadowedLabel(new Rect(x, y, width, 20f), label, styleSummaryLabel, new Color(0.72f, 0.69f, 0.63f, 0.86f));
            DrawShadowedLabel(new Rect(x, y + 20f, width, 30f), value, styleSummaryValue, valueColor);
        }

        private void DrawEndingLevelCards(Rect areaRect, IReadOnlyList<LevelRunRecord> records)
        {
            if (records == null || records.Count == 0)
            {
                endingMaxScrollY = 0f;
                DrawShadowedLabel(
                    areaRect,
                    "No level timing records available.",
                    styleEndingSubtitle,
                    new Color(0.72f, 0.69f, 0.63f, 0.78f));
                return;
            }

            const int cols = 2;
            const float borderInset = 1f;
            const float colGap = 16f;
            const float rowGap = 10f;
            const float cardHeaderH = 28f;
            const float cardPadTop = 8f;
            const float cardPadBottom = 8f;
            const float discoveryRowH = 19f;
            const float minCardH = 96f;
            const float scrollbarW = 6f;
            const float scrollbarGap = 8f;

            int rowCount = (records.Count + cols - 1) / cols;

            // Compute total content height (including 1px top/bottom border inset)
            float totalContentH = borderInset * 2f;
            for (int row = 0; row < rowCount; row++)
            {
                int leftIdx = row * cols;
                int rightIdx = leftIdx + 1;
                float hLeft = ComputeLevelCardHeight(records[leftIdx], cardHeaderH, cardPadTop, cardPadBottom, discoveryRowH, minCardH);
                float hRight = rightIdx < records.Count
                    ? ComputeLevelCardHeight(records[rightIdx], cardHeaderH, cardPadTop, cardPadBottom, discoveryRowH, minCardH)
                    : 0f;
                float rowH = Mathf.Max(hLeft, hRight);
                totalContentH += rowH;
                if (row < rowCount - 1) totalContentH += rowGap;
            }

            endingMaxScrollY = Mathf.Max(0f, totalContentH - areaRect.height);
            endingScrollY = Mathf.Clamp(endingScrollY, 0f, endingMaxScrollY);

            bool isScrollable = endingMaxScrollY > 0.5f;
            float contentW = areaRect.width - borderInset * 2f - (isScrollable ? (scrollbarW + scrollbarGap) : 0f);
            float cardW = (contentW - colGap) / cols;

            GUI.BeginGroup(areaRect);
            float y = borderInset - endingScrollY;

            for (int row = 0; row < rowCount; row++)
            {
                int leftIdx = row * cols;
                int rightIdx = leftIdx + 1;
                bool hasRight = rightIdx < records.Count;

                float hLeft = ComputeLevelCardHeight(records[leftIdx], cardHeaderH, cardPadTop, cardPadBottom, discoveryRowH, minCardH);
                float hRight = hasRight
                    ? ComputeLevelCardHeight(records[rightIdx], cardHeaderH, cardPadTop, cardPadBottom, discoveryRowH, minCardH)
                    : 0f;
                float rowH = Mathf.Max(hLeft, hRight);

                if (hasRight)
                {
                    DrawLevelRunCard(new Rect(borderInset, y, cardW, rowH), records[leftIdx], cardHeaderH, cardPadTop, discoveryRowH);
                    DrawLevelRunCard(new Rect(borderInset + cardW + colGap, y, cardW, rowH), records[rightIdx], cardHeaderH, cardPadTop, discoveryRowH);
                }
                else
                {
                    // Center the final odd card (e.g. Level 5 in a 5-level run)
                    float centeredX = borderInset + (contentW - cardW) * 0.5f;
                    DrawLevelRunCard(new Rect(centeredX, y, cardW, rowH), records[leftIdx], cardHeaderH, cardPadTop, discoveryRowH);
                }

                y += rowH + rowGap;
            }

            if (isScrollable)
            {
                float trackX = areaRect.width - scrollbarW - borderInset;
                float trackY = borderInset;
                float trackH = Mathf.Max(1f, areaRect.height - borderInset * 2f);

                GUI.color = new Color(1f, 1f, 1f, 0.35f);
                GUI.DrawTexture(new Rect(trackX, trackY, scrollbarW, trackH), texSliderTrack);

                float visibleRatio = Mathf.Clamp01(areaRect.height / Mathf.Max(1f, totalContentH));
                float thumbH = Mathf.Max(28f, trackH * visibleRatio);
                float scrollT = endingScrollY / Mathf.Max(0.01f, endingMaxScrollY);
                float thumbY = trackY + scrollT * (trackH - thumbH);

                GUI.color = new Color(1f, 1f, 1f, 0.70f);
                GUI.DrawTexture(new Rect(trackX, thumbY, scrollbarW, thumbH), texAmberAccent);
                GUI.color = Color.white;
            }

            GUI.EndGroup();
        }

        private static float ComputeLevelCardHeight(
            LevelRunRecord rec,
            float headerH,
            float padTop,
            float padBottom,
            float rowH,
            float minH)
        {
            int count = (rec != null && rec.Discoveries != null && rec.Discoveries.Count > 0)
                ? rec.Discoveries.Count
                : 1;
            float h = padTop + headerH + 6f + count * rowH + padBottom;
            return Mathf.Max(minH, h);
        }

        private void DrawLevelRunCard(
            Rect cardRect,
            LevelRunRecord rec,
            float headerH,
            float padTop,
            float rowH)
        {
            // Card border + background + subtle amber top accent
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(cardRect.x - 1f, cardRect.y - 1f, cardRect.width + 2f, cardRect.height + 2f), texPanelBorder);
            GUI.DrawTexture(cardRect, texCardBg);
            GUI.DrawTexture(new Rect(cardRect.x + 14f, cardRect.y, cardRect.width - 28f, 2f), texAmberAccent);

            float innerX = cardRect.x + 16f;
            float innerW = cardRect.width - 32f;
            float y = cardRect.y + padTop;

            string levelTitle = string.IsNullOrWhiteSpace(rec.LevelName)
                ? $"Level {rec.LevelNumber}"
                : $"Level {rec.LevelNumber} \u2014 {rec.LevelName}";
            string levelTotalText = $"Level Total: {GameProgressionManager.FormatTime(rec.LevelTimeSeconds)}";

            const float totalColW = 195f;
            float titleColW = Mathf.Max(80f, innerW - totalColW - 8f);

            DrawShadowedLabel(
                new Rect(innerX, y, titleColW, headerH),
                levelTitle,
                styleCardHeaderLeft,
                new Color(0.94f, 0.89f, 0.80f, 0.96f));
            DrawShadowedLabel(
                new Rect(innerX + innerW - totalColW, y, totalColW, headerH),
                levelTotalText,
                styleCardHeaderRight,
                new Color(0.98f, 0.84f, 0.48f, 0.96f));

            y += headerH + 2f;

            GUI.color = new Color(1f, 1f, 1f, 0.28f);
            GUI.DrawTexture(new Rect(innerX, y, innerW, 1f), texPanelBorder);
            GUI.color = Color.white;
            y += 4f;

            if (rec.Discoveries == null || rec.Discoveries.Count == 0)
            {
                GUI.color = new Color(0.68f, 0.65f, 0.60f, 0.75f);
                GUI.Label(new Rect(innerX, y, innerW, rowH), "No discoveries recorded", styleDiscoveryName);
                GUI.color = Color.white;
                return;
            }

            const float timeColW = 92f;
            float nameColW = Mathf.Max(80f, innerW - timeColW - 8f);

            for (int i = 0; i < rec.Discoveries.Count; i++)
            {
                DiscoveryTimeRecord d = rec.Discoveries[i];
                string dTitle = string.IsNullOrWhiteSpace(d.Title) ? "Discovery" : d.Title;
                string dTime = GameProgressionManager.FormatTime(d.TimestampSeconds);

                GUI.color = new Color(0.84f, 0.81f, 0.75f, 0.92f);
                GUI.Label(new Rect(innerX, y, nameColW, rowH), dTitle, styleDiscoveryName);

                GUI.color = new Color(0.93f, 0.79f, 0.52f, 0.95f);
                GUI.Label(new Rect(innerX + innerW - timeColW, y, timeColW, rowH), dTime, styleDiscoveryTime);

                y += rowH;
            }

            GUI.color = Color.white;
        }

        private void DrawPauseMenu(float vw, float vh)
        {
            // Dark translucent full-screen backdrop
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(0f, 0f, vw, vh), texDarkBackdrop);

            GetPauseMenuRects(vw, vh, out Rect panelRect, out Rect sliderRect,
                out Rect invertXRect, out Rect invertYRect, out Rect resumeRect, out Rect quitRect);
            float px = panelRect.x;
            float py = panelRect.y;
            float panelW = panelRect.width;
            float panelH = panelRect.height;

            // Outer border + obsidian card background
            GUI.DrawTexture(new Rect(px - 1f, py - 1f, panelW + 2f, panelH + 2f), texPanelBorder);
            GUI.DrawTexture(panelRect, texPanelBg);
            GUI.DrawTexture(new Rect(px + 40f, py, panelW - 80f, 2f), texAmberAccent);

            float innerX = px + 44f;
            float innerW = panelW - 88f;
            float cursorY = py + 36f;

            // Title
            DrawShadowedLabel(new Rect(innerX, cursorY, innerW, 46f), "CAVE EXPLORER", stylePauseTitle, new Color(0.92f, 0.84f, 0.68f, 0.96f));
            cursorY += 46f;
            DrawShadowedLabel(new Rect(innerX, cursorY, innerW, 24f), "PAUSED", stylePauseSubtitle, new Color(0.68f, 0.64f, 0.58f, 0.80f));
            cursorY += 38f;

            // Thin divider
            GUI.color = new Color(1f, 1f, 1f, 0.25f);
            GUI.DrawTexture(new Rect(innerX, cursorY, innerW, 1f), texPanelBorder);
            GUI.color = Color.white;
            cursorY += 20f;

            // Progress summary
            DrawStatRow(innerX, cursorY, innerW, "Discoveries", $"{discoveredCount} / {totalDiscoveries}");
            cursorY += 32f;
            DrawStatRow(innerX, cursorY, innerW, "Torches Placed", torchesPlaced.ToString());
            cursorY += 44f;

            // Mouse Sensitivity slider
            DrawStatRow(innerX, cursorY, innerW, "Mouse Sensitivity", mouseSensitivity.ToString("0.00"));

            DrawPauseSlider(sliderRect, mouseSensitivity, MinSensitivity, MaxSensitivity, hoverSlider || isDraggingSlider);

            bool hasGamepad = Gamepad.current != null;
            DrawPauseButton(invertXRect, invertStickX ? "Invert Stick X · On" : "Invert Stick X · Off",
                hoverInvertX || (hasGamepad && !selectInvertY), hoverInvertX && mouseLeftPressed);
            DrawPauseButton(invertYRect, invertStickY ? "Invert Stick Y · On" : "Invert Stick Y · Off",
                hoverInvertY || (hasGamepad && selectInvertY), hoverInvertY && mouseLeftPressed);
            if (hasGamepad)
            {
                DrawShadowedLabel(new Rect(innerX, invertXRect.yMax + 6f, innerW, 24f),
                    "D-pad Left / Right to select  •  A to toggle", stylePauseSubtitle,
                    new Color(0.78f, 0.75f, 0.69f, 0.9f));
            }

            DrawPauseButton(resumeRect, hasGamepad ? "Resume (Menu)" : "Resume", hoverResume, hoverResume && mouseLeftPressed);
            if (QuitSupported)
            {
                DrawPauseButton(quitRect, "Quit to Desktop", hoverQuit, hoverQuit && mouseLeftPressed);
            }
        }

        private void DrawPauseSlider(Rect rect, float value, float min, float max, bool highlighted)
        {
            float t = Mathf.InverseLerp(min, max, value);
            float trackY = rect.y + (rect.height - SliderTrackHeight) * 0.5f;
            Rect trackRect = new Rect(rect.x, trackY, rect.width, SliderTrackHeight);
            GUI.DrawTexture(trackRect, texSliderTrack);

            float usableWidth = Mathf.Max(1f, rect.width - SliderThumbWidth);
            float thumbX = rect.x + t * usableWidth;
            float thumbY = rect.y + (rect.height - SliderThumbHeight) * 0.5f;

            // Subtle amber fill from left edge to thumb center
            float fillW = Mathf.Clamp((thumbX + SliderThumbWidth * 0.5f) - rect.x, 0f, rect.width);
            if (fillW > 0.5f)
            {
                GUI.color = new Color(1f, 1f, 1f, highlighted ? 0.85f : 0.55f);
                GUI.DrawTexture(new Rect(rect.x, trackY, fillW, SliderTrackHeight), texAmberAccent);
                GUI.color = Color.white;
            }

            Rect thumbRect = new Rect(thumbX, thumbY, SliderThumbWidth, SliderThumbHeight);
            GUI.DrawTexture(thumbRect, highlighted ? texAmberAccent : texSliderThumb);
        }

        private void DrawPauseButton(Rect rect, string label, bool hovered, bool pressed)
        {
            Texture2D bg = pressed ? texBtnActive : (hovered ? texBtnHover : texBtnNormal);
            Color textColor = pressed
                ? new Color(1f, 0.92f, 0.72f, 1f)
                : (hovered ? new Color(0.98f, 0.87f, 0.64f, 1f) : new Color(0.88f, 0.84f, 0.77f, 1f));

            GUI.DrawTexture(new Rect(rect.x - 1f, rect.y - 1f, rect.width + 2f, rect.height + 2f), hovered ? texAmberAccent : texPanelBorder);
            GUI.DrawTexture(rect, bg);
            GUI.color = textColor;
            GUI.Label(rect, label, styleButtonLabel);
            GUI.color = Color.white;
        }

        private void DrawStatRow(float x, float y, float width, string label, string value)
        {
            GUI.color = new Color(0.76f, 0.73f, 0.67f, 0.90f);
            GUI.Label(new Rect(x, y, width * 0.65f, 28f), label, stylePauseLabel);
            GUI.color = new Color(0.93f, 0.82f, 0.60f, 0.95f);
            GUI.Label(new Rect(x + width * 0.65f, y, width * 0.35f, 28f), value, stylePauseValue);
            GUI.color = Color.white;
        }

        private static void DrawShadowedLabel(Rect rect, string text, GUIStyle style, Color color)
        {
            Color prev = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, color.a * 0.70f);
            GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), text, style);
            GUI.color = color;
            GUI.Label(rect, text, style);
            GUI.color = prev;
        }

        private static void QuitToDesktop()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void EnsureStyles()
        {
            if (stylesInitialized) return;
            stylesInitialized = true;

            Font font = runtimeFont != null ? runtimeFont : GUI.skin.font;

            styleStats = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 21,
                alignment = TextAnchor.MiddleRight,
                richText = false
            };
            styleStats.normal.textColor = Color.white;

            styleLevelLabel = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 21,
                alignment = TextAnchor.MiddleLeft,
                richText = false
            };
            styleLevelLabel.normal.textColor = Color.white;

            styleLevelArrivalTag = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            styleLevelArrivalTag.normal.textColor = Color.white;

            styleLevelArrivalName = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 36,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            styleLevelArrivalName.normal.textColor = Color.white;

            styleHint = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 18,
                alignment = TextAnchor.MiddleLeft
            };
            styleHint.normal.textColor = Color.white;

            stylePrompt = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 20,
                alignment = TextAnchor.UpperCenter
            };
            stylePrompt.normal.textColor = Color.white;

            styleExitPrompt = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            styleExitPrompt.normal.textColor = Color.white;

            styleToastHeader = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            styleToastHeader.normal.textColor = Color.white;

            styleToastBody = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 18,
                fontStyle = FontStyle.Italic,
                alignment = TextAnchor.UpperCenter,
                wordWrap = true
            };
            styleToastBody.normal.textColor = Color.white;

            styleGoldBannerHeader = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 26,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            styleGoldBannerHeader.normal.textColor = Color.white;

            styleGoldBannerDetail = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 19,
                alignment = TextAnchor.UpperCenter,
                wordWrap = true
            };
            styleGoldBannerDetail.normal.textColor = Color.white;

            stylePauseTitle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 34,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            stylePauseTitle.normal.textColor = Color.white;

            stylePauseSubtitle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 16,
                alignment = TextAnchor.MiddleCenter
            };
            stylePauseSubtitle.normal.textColor = Color.white;

            stylePauseLabel = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 20,
                alignment = TextAnchor.MiddleLeft
            };
            stylePauseLabel.normal.textColor = Color.white;

            stylePauseValue = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 20,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight
            };
            stylePauseValue.normal.textColor = Color.white;

            styleButtonLabel = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 21,
                alignment = TextAnchor.MiddleCenter
            };
            styleButtonLabel.normal.textColor = Color.white;

            styleEndingTitle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 36,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            styleEndingTitle.normal.textColor = Color.white;

            styleEndingSubtitle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 19,
                fontStyle = FontStyle.Italic,
                alignment = TextAnchor.MiddleCenter
            };
            styleEndingSubtitle.normal.textColor = Color.white;

            styleSummaryLabel = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            styleSummaryLabel.normal.textColor = Color.white;

            styleSummaryValue = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            styleSummaryValue.normal.textColor = Color.white;

            styleCardHeaderLeft = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };
            styleCardHeaderLeft.normal.textColor = Color.white;

            styleCardHeaderRight = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight
            };
            styleCardHeaderRight.normal.textColor = Color.white;

            styleDiscoveryName = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 16,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };
            styleDiscoveryName.normal.textColor = Color.white;

            styleDiscoveryTime = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight
            };
            styleDiscoveryTime.normal.textColor = Color.white;

            styleCompassLabel = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.UpperCenter,
                richText = false
            };
            styleCompassLabel.normal.textColor = Color.white;

            styleTitleHeading = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 54,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            styleTitleHeading.normal.textColor = Color.white;

            styleTitleTagline = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 22,
                fontStyle = FontStyle.Italic,
                alignment = TextAnchor.MiddleCenter
            };
            styleTitleTagline.normal.textColor = Color.white;

            styleTitleObjective = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 18,
                alignment = TextAnchor.MiddleCenter
            };
            styleTitleObjective.normal.textColor = Color.white;

            styleTitleControls = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 16,
                alignment = TextAnchor.MiddleCenter
            };
            styleTitleControls.normal.textColor = Color.white;

            styleTitleHint = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 14,
                alignment = TextAnchor.MiddleCenter
            };
            styleTitleHint.normal.textColor = Color.white;
        }

        private void CreateTextures()
        {
            texDarkBackdrop = MakeSolidTexture(new Color(0.02f, 0.025f, 0.03f, 0.68f));
            texTitleBackdrop = MakeSolidTexture(new Color(6f / 255f, 8f / 255f, 12f / 255f, 0.72f));
            texEndingBackdrop = MakeSolidTexture(new Color(0.015f, 0.018f, 0.024f, 0.84f));
            texPanelBg = MakeSolidTexture(new Color(0.055f, 0.06f, 0.07f, 0.90f));
            texCardBg = MakeSolidTexture(new Color(0.085f, 0.09f, 0.105f, 0.92f));
            texPanelBorder = MakeSolidTexture(new Color(0.32f, 0.28f, 0.22f, 0.75f));
            texAmberAccent = MakeSolidTexture(new Color(0.85f, 0.60f, 0.28f, 0.90f));
            texGoldPanelBg = MakeSolidTexture(new Color(0.09f, 0.075f, 0.045f, 0.94f));
            texGoldBorder = MakeSolidTexture(new Color(0.76f, 0.58f, 0.24f, 0.88f));
            texGoldAccent = MakeSolidTexture(new Color(0.98f, 0.78f, 0.34f, 0.96f));
            texPromptBackdrop = MakeSolidTexture(new Color(0.04f, 0.045f, 0.055f, 0.76f));
            texBtnNormal = MakeSolidTexture(new Color(0.11f, 0.12f, 0.14f, 0.92f));
            texBtnHover = MakeSolidTexture(new Color(0.19f, 0.17f, 0.14f, 0.96f));
            texBtnActive = MakeSolidTexture(new Color(0.28f, 0.22f, 0.14f, 0.98f));
            texSliderTrack = MakeSolidTexture(new Color(0.18f, 0.19f, 0.21f, 0.95f));
            texSliderThumb = MakeSolidTexture(new Color(0.78f, 0.66f, 0.45f, 1f));
            texReticleDot = MakeCircleTexture(16);
            texCompassNeedle = MakeCompassNeedleTexture(128);
        }

        private static Texture2D MakeCompassNeedleTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            float half = (size - 1) * 0.5f;
            float tipY = size * 0.42f;       // +Y is UP in Unity Texture2D when drawn via GUI.DrawTexture
            float wingY = -size * 0.26f;
            float notchY = -size * 0.10f;
            float halfWingW = size * 0.24f;
            float borderW = size * 0.025f;
            float glowPad = size * 0.06f;

            Color tipEmerald = new Color(0.46f, 1.00f, 0.72f, 1.0f);
            Color midEmerald = new Color(0.22f, 0.86f, 0.56f, 0.98f);
            Color baseEmerald = new Color(0.10f, 0.58f, 0.38f, 0.96f);
            Color outlineCol = new Color(0.03f, 0.08f, 0.06f, 0.82f);
            Color glowCol = new Color(0.36f, 0.96f, 0.66f, 0.30f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - half;
                    float dy = y - half;
                    float absX = Mathf.Abs(dx);

                    Color px = Color.clear;

                    // Arrowhead polygon:
                    //   Outer edges: from (0, tipY) to (±halfWingW, wingY)
                    //   Inner notch: from (0, notchY) to (±halfWingW, wingY)
                    float tOuter = (tipY - dy) / Mathf.Max(1f, tipY - wingY);
                    float outerHalfW = halfWingW * tOuter;
                    float notchLineY = Mathf.Lerp(notchY, wingY, Mathf.Clamp01(absX / Mathf.Max(1f, halfWingW)));

                    // Signed distance approximation to arrowhead interior (positive inside)
                    float distFromOuter = outerHalfW - absX;
                    float distFromTip = tipY - dy;
                    float distFromNotch = dy - notchLineY;
                    float distFromBottom = dy - wingY;
                    float insideDist = Mathf.Min(Mathf.Min(distFromOuter, distFromTip), Mathf.Min(distFromNotch, distFromBottom));

                    // Soft emerald outer glow
                    if (insideDist > -glowPad && insideDist < 0f)
                    {
                        float g = 1f - (-insideDist / glowPad);
                        px = BlendOver(px, new Color(glowCol.r, glowCol.g, glowCol.b, glowCol.a * g * g));
                    }

                    // Crisp dark outline for readability against any background
                    float outlineAlpha = Mathf.Clamp01(insideDist + borderW + 0.8f);
                    if (outlineAlpha > 0.001f)
                    {
                        px = BlendOver(px, new Color(outlineCol.r, outlineCol.g, outlineCol.b, outlineCol.a * outlineAlpha));
                    }

                    // Emerald arrowhead body
                    float bodyAlpha = Mathf.Clamp01(insideDist + 0.8f);
                    if (bodyAlpha > 0.001f)
                    {
                        float v = Mathf.Clamp01((dy - wingY) / Mathf.Max(1f, tipY - wingY));
                        Color body = v > 0.45f
                            ? Color.Lerp(midEmerald, tipEmerald, Mathf.SmoothStep(0.45f, 1f, v))
                            : Color.Lerp(baseEmerald, midEmerald, Mathf.SmoothStep(0f, 0.45f, v));

                        // Faceted center ridge (slightly brighter on left facet, crisp center highlight)
                        float ridge = Mathf.Clamp01(1f - absX / Mathf.Max(1.5f, outerHalfW * 0.28f));
                        float facetShade = dx < 0f ? 0.08f : -0.06f;
                        body = new Color(
                            Mathf.Clamp01(body.r + facetShade),
                            Mathf.Clamp01(body.g + facetShade),
                            Mathf.Clamp01(body.b + facetShade),
                            body.a);
                        body = Color.Lerp(body, Color.white, ridge * 0.28f);

                        px = BlendOver(px, new Color(body.r, body.g, body.b, body.a * bodyAlpha));
                    }

                    tex.SetPixel(x, y, px);
                }
            }

            tex.Apply();
            return tex;
        }

        private static Color BlendOver(Color dst, Color src)
        {
            float outA = src.a + dst.a * (1f - src.a);
            if (outA <= 0.0001f) return Color.clear;
            float r = (src.r * src.a + dst.r * dst.a * (1f - src.a)) / outA;
            float g = (src.g * src.a + dst.g * dst.a * (1f - src.a)) / outA;
            float b = (src.b * src.a + dst.b * dst.a * (1f - src.a)) / outA;
            return new Color(r, g, b, outA);
        }

        private static Texture2D MakeSolidTexture(Color color)
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeCircleTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear
            };
            float half = (size - 1) * 0.5f;
            float radius = size * 0.45f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), new Vector2(half, half));
                    float a = Mathf.Clamp01(radius - dist + 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            return tex;
        }

        private static void DestroyTex(ref Texture2D tex)
        {
            if (tex != null)
            {
                Destroy(tex);
                tex = null;
            }
        }
    }
}
