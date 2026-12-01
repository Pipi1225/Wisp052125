using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CradleOfLight.Player
{
    /// <summary>
    /// Bộ điều phối trung tâm của Tinh linh theo mô hình SRP:
    /// chuẩn hóa CircleCollider2D (đường kính 0.8 units), tiếp nhận sự kiện từ PlayerInput
    /// và phân phát tới các module con (Movement, Stats, Abilities, Combat, Interaction, LightAura).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D), typeof(PlayerMovement))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Core Components")]
        [SerializeField] private PlayerMovement movement;
        [SerializeField] private PlayerInput playerInput;

        [Header("Collider Configuration")]
        [SerializeField] private float colliderDiameter = 0.8f;

        [Header("Input Binding")]
        [SerializeField] private bool bindInputActionsInCode = true;
        [SerializeField] private float dropDownInputThreshold = -0.5f;

        private Rigidbody2D rb;
        private CircleCollider2D circleCollider;
        private InputActionAsset boundAsset;
        private bool isSubscribed;

        private InputAction moveAction;
        private InputAction jumpAction;
        private InputAction dropDownAction;
        private InputAction dashAction;
        private InputAction aimFireAction;
        private InputAction launchAction;
        private InputAction interactAction;
        private InputAction cancelAimAction;
        private InputAction toggleMapAction;
        private InputAction pauseAction;

        private Vector2 currentMoveInput;
        private bool isControlEnabled = true;

        public PlayerMovement Movement => movement;
        public Rigidbody2D Rb => rb;
        public CircleCollider2D Collider => circleCollider;
        public Vector2 CurrentMoveInput => currentMoveInput;
        public bool IsControlEnabled => isControlEnabled;

        // Sự kiện Input để các module Phase 1B/Mốc 2 (PlayerAbilities, PlayerCombat, PlayerInteraction, UI) đăng ký
        public event Action OnDashPressed;
        public event Action OnAimFireStarted;
        public event Action OnAimFireCanceled;
        public event Action OnLaunchPressed;
        public event Action OnInteractStarted;
        public event Action OnInteractPerformed;
        public event Action OnInteractCanceled;
        public event Action OnCancelAimPressed;
        public event Action OnToggleMapPressed;
        public event Action OnPausePressed;

        private void Reset()
        {
            ConfigureBodyAndCollider();
            movement = GetComponent<PlayerMovement>();
            playerInput = GetComponent<PlayerInput>();
        }

        private void Awake()
        {
            ConfigureBodyAndCollider();

            if (movement == null) movement = GetComponent<PlayerMovement>();
            if (playerInput == null) playerInput = GetComponent<PlayerInput>();
        }

        private void OnEnable()
        {
            if (bindInputActionsInCode)
            {
                EnsureInputBound();
            }
        }

        private void Start()
        {
            if (bindInputActionsInCode)
            {
                EnsureInputBound();
            }
        }

        private void OnDisable()
        {
            UnsubscribeInputActions();
        }

        private void Update()
        {
            if (!isControlEnabled || movement == null) return;

            if (bindInputActionsInCode && moveAction != null)
            {
                currentMoveInput = moveAction.ReadValue<Vector2>();
                movement.Move(currentMoveInput);
            }
        }

        /// <summary>
        /// Khóa/mở toàn bộ Input và Physics của Tinh linh (dùng cho Cutscene, TravelCannon, DialogueUI, CannonSelectUI).
        /// </summary>
        public void SetControlEnabled(bool enabled)
        {
            isControlEnabled = enabled;

            if (!enabled)
            {
                currentMoveInput = Vector2.zero;
                if (movement != null)
                {
                    movement.Move(Vector2.zero);
                    movement.SetMovementLock(true);
                    movement.StopHorizontalVelocity();
                }

                if (rb != null)
                {
                    rb.linearVelocity = Vector2.zero;
                    rb.simulated = false;
                }
            }
            else
            {
                if (rb != null)
                {
                    rb.simulated = true;
                }

                if (movement != null)
                {
                    movement.SetMovementLock(false);
                }
            }
        }

        // =====================================================================
        // Public Callbacks
        // =====================================================================

        public void OnMove(InputAction.CallbackContext context)
        {
            if (!isControlEnabled || movement == null) return;

            currentMoveInput = context.ReadValue<Vector2>();
            movement.Move(currentMoveInput);
        }

        public void OnJump(InputAction.CallbackContext context)
        {
            if (!isControlEnabled || !context.performed || movement == null) return;

            if (currentMoveInput.y <= dropDownInputThreshold && movement.IsOnOneWayPlatform)
            {
                movement.DropThroughPlatform();
                return;
            }

            movement.Jump();
        }

        public void OnDropDown(InputAction.CallbackContext context)
        {
            if (!isControlEnabled || !context.performed || movement == null) return;
            movement.DropThroughPlatform();
        }

        public void OnDash(InputAction.CallbackContext context)
        {
            if (!isControlEnabled || !context.performed) return;
            OnDashPressed?.Invoke();
        }

        public void OnAimFire(InputAction.CallbackContext context)
        {
            if (!isControlEnabled) return;

            if (context.started)
            {
                OnAimFireStarted?.Invoke();
            }
            else if (context.canceled)
            {
                OnAimFireCanceled?.Invoke();
            }
        }

        public void OnLaunch(InputAction.CallbackContext context)
        {
            if (!isControlEnabled || !context.performed) return;
            OnLaunchPressed?.Invoke();
        }

        public void OnInteract(InputAction.CallbackContext context)
        {
            if (!isControlEnabled) return;

            if (context.started)
            {
                OnInteractStarted?.Invoke();
            }
            else if (context.performed)
            {
                OnInteractPerformed?.Invoke();
            }
            else if (context.canceled)
            {
                OnInteractCanceled?.Invoke();
            }
        }

        public void OnCancelAim(InputAction.CallbackContext context)
        {
            if (!isControlEnabled || !context.performed) return;
            OnCancelAimPressed?.Invoke();
        }

        public void OnToggleMap(InputAction.CallbackContext context)
        {
            if (!isControlEnabled || !context.performed) return;
            OnToggleMapPressed?.Invoke();
        }

        public void OnPause(InputAction.CallbackContext context)
        {
            if (!context.performed) return;
            OnPausePressed?.Invoke();
        }

        // =====================================================================
        // Internal Setup & Input Binding
        // =====================================================================

        private void ConfigureBodyAndCollider()
        {
            rb = GetComponent<Rigidbody2D>();
            circleCollider = GetComponent<CircleCollider2D>();
        }

        private void EnsureInputBound()
        {
            if (playerInput == null || playerInput.actions == null) return;

            if (isSubscribed && boundAsset == playerInput.actions) return;

            UnsubscribeInputActions();
            boundAsset = playerInput.actions;
            CacheInputActions(boundAsset);
            SubscribeInputActions();
        }

        private void CacheInputActions(InputActionAsset actions)
        {
            if (actions == null) return;

            moveAction = actions.FindAction("Movement");
            jumpAction = actions.FindAction("Jump");
            dropDownAction = actions.FindAction("DropDown");
            dashAction = actions.FindAction("Dash");
            aimFireAction = actions.FindAction("AimFire");
            launchAction = actions.FindAction("Launch");
            interactAction = actions.FindAction("Interact");
            cancelAimAction = actions.FindAction("CancelAim");
            toggleMapAction = actions.FindAction("ToggleMap");
            pauseAction = actions.FindAction("Pause");
        }

        private void SubscribeInputActions()
        {
            if (isSubscribed) return;

            if (jumpAction != null) jumpAction.performed += OnJump;
            if (dropDownAction != null) dropDownAction.performed += OnDropDown;
            if (dashAction != null) dashAction.performed += OnDash;

            if (aimFireAction != null)
            {
                aimFireAction.started += OnAimFire;
                aimFireAction.canceled += OnAimFire;
            }

            if (launchAction != null) launchAction.performed += OnLaunch;

            if (interactAction != null)
            {
                interactAction.started += OnInteract;
                interactAction.performed += OnInteract;
                interactAction.canceled += OnInteract;
            }

            if (cancelAimAction != null) cancelAimAction.performed += OnCancelAim;
            if (toggleMapAction != null) toggleMapAction.performed += OnToggleMap;
            if (pauseAction != null) pauseAction.performed += OnPause;

            isSubscribed = true;
        }

        private void UnsubscribeInputActions()
        {
            if (!isSubscribed) return;

            if (jumpAction != null) jumpAction.performed -= OnJump;
            if (dropDownAction != null) dropDownAction.performed -= OnDropDown;
            if (dashAction != null) dashAction.performed -= OnDash;

            if (aimFireAction != null)
            {
                aimFireAction.started -= OnAimFire;
                aimFireAction.canceled -= OnAimFire;
            }

            if (launchAction != null) launchAction.performed -= OnLaunch;

            if (interactAction != null)
            {
                interactAction.started -= OnInteract;
                interactAction.performed -= OnInteract;
                interactAction.canceled -= OnInteract;
            }

            if (cancelAimAction != null) cancelAimAction.performed -= OnCancelAim;
            if (toggleMapAction != null) toggleMapAction.performed -= OnToggleMap;
            if (pauseAction != null) pauseAction.performed -= OnPause;

            isSubscribed = false;
        }
    }
}
