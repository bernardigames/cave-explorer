using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CaveExplorer
{
    /// <summary>
    /// First-person controller: keyboard and gamepad movement relative to look direction,
    /// mouse and gamepad look (yaw on the body, clamped pitch on the camera), gravity,
    /// footstep events and a gentle head-bob.
    /// Cursor/pause ownership: this component never unlocks the cursor on Escape —
    /// the pause UI owns Escape and drives <see cref="IsPaused"/> / <see cref="SetCursorLocked"/>.
    /// Reads devices directly from the New Input System and tolerates missing devices.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        private const string InvertStickXKey = "CaveExplorer.InvertStickX";
        private const string InvertStickYKey = "CaveExplorer.InvertStickY";

        [Header("References")]
        [Tooltip("Camera transform that pitches up/down. Defaults to the first child Camera.")]
        [SerializeField] private Transform cameraTransform;

        [Header("Movement")]
        [SerializeField] private float walkSpeed = 4.5f;
        [SerializeField] private float gravity = -20f;
        [Tooltip("Small downward velocity applied while grounded so the controller stays snapped to the floor.")]
        [SerializeField] private float groundedStickVelocity = -2f;

        [Header("Look")]
        [Tooltip("Degrees per pixel of mouse delta.")]
        [SerializeField] private float mouseSensitivity = 0.1f;
        [Tooltip("Degrees per second at full stick deflection when looking or turning.")]
        [SerializeField] private float gamepadLookSpeed = 150f;
        [SerializeField] private float minPitch = -85f;
        [SerializeField] private float maxPitch = 85f;

        [Header("Footsteps")]
        [SerializeField] private float walkStepInterval = 0.52f;
        [Tooltip("Minimum horizontal speed (m/s) considered 'moving'.")]
        [SerializeField] private float minMoveSpeed = 0.5f;

        [Header("Head Bob")]
        [SerializeField] private bool enableHeadBob = true;
        [SerializeField] private float bobAmplitude = 0.035f;
        [Tooltip("Sideways sway as a fraction of vertical amplitude.")]
        [SerializeField] private float bobLateralFactor = 0.5f;
        [SerializeField] private float bobReturnSpeed = 6f;

        /// <summary>Raised when a foot lands.</summary>
        public event Action OnFootstep;

        private CharacterController controller;
        private float pitch;
        private float verticalVelocity;
        private float stepTimer;
        private float bobPhase;
        private float bobWeight;
        private Vector3 cameraRestLocalPos;

        public float WalkSpeed => walkSpeed;

        /// <summary>When true, movement and look are skipped and the cursor is never auto-relocked.</summary>
        public bool IsPaused { get; set; }

        /// <summary>Degrees per pixel of mouse delta; safe to change live (e.g. from a settings slider).</summary>
        public float MouseSensitivity
        {
            get => mouseSensitivity;
            set => mouseSensitivity = Mathf.Max(0.001f, value);
        }

        public bool InvertStickX { get; private set; }
        public bool InvertStickY { get; private set; } = true;

        public void SetStickInversion(bool invertX, bool invertY)
        {
            InvertStickX = invertX;
            InvertStickY = invertY;
            PlayerPrefs.SetInt(InvertStickXKey, invertX ? 1 : 0);
            PlayerPrefs.SetInt(InvertStickYKey, invertY ? 1 : 0);
            PlayerPrefs.Save();
        }

        public bool IsGrounded => controller != null && controller.isGrounded;
        public bool IsMoving { get; private set; }
        public Transform CameraTransform => cameraTransform;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            InvertStickX = PlayerPrefs.GetInt(InvertStickXKey, 0) != 0;
            InvertStickY = PlayerPrefs.GetInt(InvertStickYKey, 1) != 0;
            if (cameraTransform == null)
            {
                Camera cam = GetComponentInChildren<Camera>();
                if (cam != null)
                {
                    cameraTransform = cam.transform;
                }
            }

            if (cameraTransform != null)
            {
                pitch = NormalizeAngle(cameraTransform.localEulerAngles.x);
                cameraRestLocalPos = cameraTransform.localPosition;
            }
        }

        private void Start()
        {
            if (!IsPaused) SetCursorLocked(true);
        }

        private void OnDisable()
        {
            SetCursorLocked(false);
        }

        private void Update()
        {
            if (IsPaused)
            {
                IsMoving = false;
                return;
            }

            Gamepad gamepad = Gamepad.current;
            Vector2 moveAndTurn = gamepad != null
                ? Vector2.ClampMagnitude(gamepad.leftStick.ReadValue() + gamepad.dpad.ReadValue(), 1f)
                : Vector2.zero;

            HandleCursor();
            HandleLook(gamepad, moveAndTurn.x);
            HandleMovement(moveAndTurn.y);
        }

        /// <summary>Locks/hides (true) or frees/shows (false) the cursor.</summary>
        public void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void HandleCursor()
        {
            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            {
                SetCursorLocked(true);
            }
        }

        private void HandleLook(Gamepad gamepad, float turnInput)
        {
            Vector2 stickLook = gamepad != null ? gamepad.rightStick.ReadValue() : Vector2.zero;
            if (InvertStickX) stickLook.x = -stickLook.x;
            if (InvertStickY) stickLook.y = -stickLook.y;

            stickLook.x += turnInput;
            Vector2 delta = stickLook * (gamepadLookSpeed * Time.deltaTime);

            Mouse mouse = Mouse.current;
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                delta += mouse.delta.ReadValue() * mouseSensitivity;
            }

            if (delta == Vector2.zero) return;

            transform.Rotate(0f, delta.x, 0f, Space.Self);

            pitch = Mathf.Clamp(pitch - delta.y, minPitch, maxPitch);
            if (cameraTransform != null)
            {
                cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
        }

        private void HandleMovement(float forwardInput)
        {
            Vector2 input = new Vector2(0f, forwardInput);

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed) input.y += 1f;
                if (keyboard.sKey.isPressed) input.y -= 1f;
                if (keyboard.dKey.isPressed) input.x += 1f;
                if (keyboard.aKey.isPressed) input.x -= 1f;
            }

            input = Vector2.ClampMagnitude(input, 1f);
            Vector3 horizontal = (transform.right * input.x + transform.forward * input.y) * walkSpeed;

            if (controller.isGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = groundedStickVelocity;
            }
            verticalVelocity += gravity * Time.deltaTime;

            Vector3 velocity = horizontal + Vector3.up * verticalVelocity;
            controller.Move(velocity * Time.deltaTime);

            Vector3 actual = controller.velocity;
            actual.y = 0f;
            float horizontalSpeed = actual.magnitude;
            bool grounded = controller.isGrounded;

            IsMoving = grounded && horizontalSpeed > minMoveSpeed && input.sqrMagnitude > 0.01f;

            UpdateFootsteps();
            UpdateHeadBob();
        }

        private void UpdateFootsteps()
        {
            if (!IsMoving)
            {
                // Prime the timer so the first step lands shortly after starting to move.
                stepTimer = Mathf.Min(stepTimer, 0.15f);
                return;
            }

            float interval = walkStepInterval;
            stepTimer -= Time.deltaTime;
            if (stepTimer <= 0f)
            {
                stepTimer += interval;
                if (stepTimer < 0f) stepTimer = interval;
                OnFootstep?.Invoke();
            }
        }

        private void UpdateHeadBob()
        {
            if (cameraTransform == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            float targetWeight = enableHeadBob && IsMoving ? 1f : 0f;
            bobWeight = Mathf.MoveTowards(bobWeight, targetWeight, dt * (targetWeight > bobWeight ? 4f : bobReturnSpeed));

            if (IsMoving)
            {
                // One full vertical cycle per footstep, lateral cycle every two steps.
                bobPhase += dt * Mathf.PI / walkStepInterval;
                if (bobPhase > Mathf.PI * 4f) bobPhase -= Mathf.PI * 4f;
            }

            float amp = bobAmplitude * bobWeight;
            float vertical = -Mathf.Abs(Mathf.Sin(bobPhase)) * amp + amp * 0.5f;
            float lateral = Mathf.Sin(bobPhase * 0.5f) * amp * bobLateralFactor;
            Vector3 target = cameraRestLocalPos + new Vector3(lateral, vertical, 0f);

            cameraTransform.localPosition = Vector3.Lerp(cameraTransform.localPosition, target, 1f - Mathf.Exp(-18f * dt));
        }

        private static float NormalizeAngle(float angle)
        {
            angle %= 360f;
            return angle > 180f ? angle - 360f : angle;
        }
    }
}
