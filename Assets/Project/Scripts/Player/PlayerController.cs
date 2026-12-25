using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using CradleOfLight.Core;
using CradleOfLight.Core.CameraSystem;
using WindZone = CradleOfLight.Environment.Puzzles.WindZone;

namespace CradleOfLight.Player
{
    /// <summary>
    /// Central Mediator for the Wisp under the SRP architecture:
    /// receives events from PlayerInput, dispatches to the 6 sub-modules (Movement, Stats, Abilities,
    /// Combat, Interaction, LightAura), and wires cross-module events.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D), typeof(PlayerMovement))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Player SRP Modules (6 Modules)")]
        [SerializeField] private PlayerMovement movement;
        [SerializeField] private PlayerStats stats;
        [SerializeField] private PlayerAbilities abilities;
        [SerializeField] private PlayerCombat combat;
        [SerializeField] private PlayerInteraction interaction;
        [SerializeField] private PlayerLightAura aura;

        [Header("Input Setup")]
        [SerializeField] private PlayerInput playerInput;
        [SerializeField] private bool bindInputActionsInCode = true;
        [SerializeField] private float dropDownInputThreshold = -0.5f;

        [Header("Respawn Mode")]
        [Tooltip("Off by default: only saves respawn points when passing through a SafeRespawnTrigger (EdgeCollider2D) or CheckpointAltar.")]
        [SerializeField] private bool autoSaveGroundRespawn = false;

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
        private bool isAutoWalking = false;
        private float autoWalkInputX = 0f;

        private readonly List<WindZone> activeWindZones = new List<WindZone>(4);

        public PlayerMovement Movement => movement;
        public PlayerStats Stats => stats;
        public PlayerAbilities Abilities => abilities;
        public PlayerCombat Combat => combat;
        public PlayerInteraction Interaction => interaction;
        public PlayerLightAura Aura => aura;

        public Rigidbody2D Rb => rb;
        public CircleCollider2D Collider => circleCollider;
        public Vector2 CurrentMoveInput => currentMoveInput;
        public bool IsControlEnabled => isControlEnabled;

        // Input events for external systems (UI / Map / Pause) or additional listeners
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
            ResolveComponents();
        }

        private void Awake()
        {
            ResolveComponents();

            if (GameManager.TryConsumePendingPortalSpawn(out Vector3 portalPos, out int portalFacing))
            {
                transform.position = portalPos;
                movement?.SetFacingDirection(portalFacing);
                stats?.SetSafeGroundedPos(portalPos);
            }
        }

        private void OnEnable()
        {
            BindModuleEvents();
            WindZone.OnPlayerWindZoneStateChanged += HandleWindZoneStateChanged;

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
            UnbindModuleEvents();
            WindZone.OnPlayerWindZoneStateChanged -= HandleWindZoneStateChanged;
            UnsubscribeInputActions();

            activeWindZones.Clear();
            movement?.SetWindSpeedMultiplier(1.0f);
            movement?.SetWindPushVelocityX(0f);
        }

        private void Update()
        {
            if (movement == null) return;

            if (isAutoWalking)
            {
                movement.Move(new Vector2(autoWalkInputX, 0f));
                UpdateActiveWindMultiplier();
                return;
            }

            if (!isControlEnabled) return;

            if (bindInputActionsInCode && moveAction != null)
            {
                currentMoveInput = moveAction.ReadValue<Vector2>();
                movement.Move(currentMoveInput);
            }

            if (abilities != null && abilities.IsChargingLaunch)
            {
                abilities.UpdateLaunchChargeAim(GetMouseWorldPosition());
            }

            UpdateActiveWindMultiplier();
        }

        /// <summary>
        /// Disables player input while keeping physics active so the Wisp walks smoothly horizontally
        /// (used for Metroidvania-style walk-in/walk-out scene transitions).
        /// </summary>
        public void SetAutoWalk(bool active, float horizontalInput = 0f)
        {
            if (active)
            {
                isAutoWalking = true;
                isControlEnabled = false;
                autoWalkInputX = Mathf.Clamp(horizontalInput, -1f, 1f);

                combat?.ForceInterruptAim();
                abilities?.CancelActiveMobility();
                interaction?.EndInteractInput();

                if (rb != null)
                {
                    rb.simulated = true;
                }

                if (movement != null)
                {
                    movement.SetMovementLock(false);
                    if (Mathf.Abs(autoWalkInputX) > 0.01f)
                    {
                        movement.SetFacingDirection(autoWalkInputX > 0f ? 1 : -1);
                    }
                    movement.Move(new Vector2(autoWalkInputX, 0f));
                }
            }
            else
            {
                isAutoWalking = false;
                autoWalkInputX = 0f;
                isControlEnabled = true;

                if (rb != null)
                {
                    rb.simulated = true;
                }

                if (movement != null)
                {
                    movement.SetMovementLock(false);
                    InputAction liveMoveAction = moveAction ?? (playerInput != null && playerInput.actions != null
                        ? (playerInput.actions.FindAction("Movement") ?? playerInput.actions.FindAction("Move"))
                        : null);
                    if (liveMoveAction != null)
                    {
                        currentMoveInput = liveMoveAction.ReadValue<Vector2>();
                    }
                    movement.Move(currentMoveInput);
                }
            }
        }

        /// <summary>
        /// Locks/unlocks Wisp Input (and optionally freezes Physics).
        /// Pass freezePhysics = false for grounded cutscenes (e.g., Boss Intro) so gravity still lands the Wisp naturally.
        /// </summary>
        public void SetControlEnabled(bool enabled, bool freezePhysics = true)
        {
            isAutoWalking = false;
            autoWalkInputX = 0f;
            isControlEnabled = enabled;

            if (!enabled)
            {
                combat?.ForceInterruptAim();
                abilities?.CancelActiveMobility();
                interaction?.EndInteractInput();

                if (movement != null)
                {
                    movement.Move(Vector2.zero);
                    movement.SetMovementLock(true);
                    movement.StopHorizontalVelocity();
                }

                if (rb != null)
                {
                    if (freezePhysics)
                    {
                        rb.linearVelocity = Vector2.zero;
                        rb.simulated = false;
                    }
                    else
                    {
                        rb.simulated = true;
                    }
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
                    InputAction liveMoveAction = moveAction ?? (playerInput != null && playerInput.actions != null
                        ? (playerInput.actions.FindAction("Movement") ?? playerInput.actions.FindAction("Move"))
                        : null);
                    if (liveMoveAction != null)
                    {
                        currentMoveInput = liveMoveAction.ReadValue<Vector2>();
                    }
                    movement.Move(currentMoveInput);
                }
            }
        }

        // =====================================================================
        // Public Input Callbacks (supports both C# binding and Inspector UnityEvents)
        // =====================================================================

        public void OnMove(InputAction.CallbackContext context)
        {
            currentMoveInput = context.ReadValue<Vector2>();
            if (!isControlEnabled || movement == null) return;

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
            abilities?.TryExecuteDash();
            OnDashPressed?.Invoke();
        }

        public void OnAimFire(InputAction.CallbackContext context)
        {
            if (!isControlEnabled) return;
            if (abilities != null && abilities.IsChargingLaunch) return;

            if (context.started)
            {
                combat?.HandleAimFirePressed();
                OnAimFireStarted?.Invoke();
            }
            else if (context.canceled)
            {
                combat?.HandleAimFireReleased();
                OnAimFireCanceled?.Invoke();
            }
        }

        public void OnLaunch(InputAction.CallbackContext context)
        {
            if (!isControlEnabled || abilities == null) return;

            if (context.started)
            {
                Vector2 mouseWorldPos = GetMouseWorldPosition();
                bool isAiming = combat != null && combat.IsAiming;
                abilities.BeginLaunchCharge(mouseWorldPos, isAiming);
                OnLaunchPressed?.Invoke();
            }
            else if (context.canceled)
            {
                abilities.ReleaseLaunchCharge(GetMouseWorldPosition());
            }
        }

        public void OnInteract(InputAction.CallbackContext context)
        {
            if (!isControlEnabled) return;

            if (context.started)
            {
                interaction?.BeginInteractInput();
                OnInteractStarted?.Invoke();
            }
            else if (context.performed)
            {
                OnInteractPerformed?.Invoke();
            }
            else if (context.canceled)
            {
                interaction?.EndInteractInput();
                OnInteractCanceled?.Invoke();
            }
        }

        public void OnCancelAim(InputAction.CallbackContext context)
        {
            if (!isControlEnabled || !context.performed) return;

            if (abilities != null && abilities.IsChargingLaunch)
            {
                abilities.CancelLaunchCharge();
                return;
            }

            combat?.CancelAim();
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
        // Mediator Cross-Module Wiring
        // =====================================================================

        private void BindModuleEvents()
        {
            if (movement != null)
            {
                if (abilities != null) movement.OnLanded += abilities.ResetAirDash;
                if (autoSaveGroundRespawn && stats != null) movement.OnSafeGroundUpdated += stats.SetSafeGroundedPos;
            }

            if (stats != null)
            {
                stats.OnDamaged += HandlePlayerDamaged;
            }

            if (combat != null)
            {
                combat.OnAimStarted += HandleAimStartedForCamera;
                combat.OnAimEnded += HandleAimEndedForCamera;
            }
        }

        private void UnbindModuleEvents()
        {
            if (movement != null)
            {
                if (abilities != null) movement.OnLanded -= abilities.ResetAirDash;
                if (stats != null) movement.OnSafeGroundUpdated -= stats.SetSafeGroundedPos;
            }

            if (stats != null)
            {
                stats.OnDamaged -= HandlePlayerDamaged;
            }

            if (combat != null)
            {
                combat.OnAimStarted -= HandleAimStartedForCamera;
                combat.OnAimEnded -= HandleAimEndedForCamera;
            }
        }

        private void HandlePlayerDamaged()
        {
            combat?.ForceInterruptAim();
            abilities?.CancelActiveMobility();
            aura?.TriggerDamageFlicker();
            CameraFollow2D.Instance?.TriggerShake(0.22f, 0.2f);
        }

        private void HandleAimStartedForCamera()
        {
            // In standalone test scenes without a GameManager, still trigger +10% zoom
            if (GameManager.Instance == null)
            {
                CameraZoomController.Instance?.ZoomBulletTime(true);
            }
        }

        private void HandleAimEndedForCamera()
        {
            if (GameManager.Instance == null)
            {
                CameraZoomController.Instance?.ZoomBulletTime(false);
            }
        }

        private void HandleWindZoneStateChanged(GameObject playerObj, WindZone zone, bool isInside)
        {
            if (playerObj != gameObject || zone == null) return;

            if (isInside)
            {
                if (!activeWindZones.Contains(zone))
                {
                    activeWindZones.Add(zone);
                }
            }
            else
            {
                activeWindZones.Remove(zone);
            }

            if (activeWindZones.Count == 0)
            {
                movement?.SetWindSpeedMultiplier(1.0f);
                movement?.SetWindPushVelocityX(0f);
            }
        }

        private void UpdateActiveWindMultiplier()
        {
            if (activeWindZones.Count == 0 || movement == null) return;

            bool hasZephyrResistance = abilities != null && abilities.HasAbility(PlayerAbilities.AbilityZephyrResistance);
            float combinedMult = 1.0f;
            float combinedPushX = 0f;

            for (int i = activeWindZones.Count - 1; i >= 0; i--)
            {
                WindZone zone = activeWindZones[i];
                if (zone == null)
                {
                    activeWindZones.RemoveAt(i);
                    continue;
                }

                float zoneMult = zone.GetHorizontalSpeedMultiplier(currentMoveInput.x, hasZephyrResistance);
                if (!Mathf.Approximately(zoneMult, 1.0f))
                {
                    combinedMult = zoneMult;
                }

                combinedPushX += zone.GetHorizontalPushVelocityX(hasZephyrResistance);
            }

            movement.SetWindSpeedMultiplier(combinedMult);
            movement.SetWindPushVelocityX(combinedPushX);
        }

        private Vector2 GetMouseWorldPosition()
        {
            UnityEngine.Camera mainCam = UnityEngine.Camera.main;
            if (mainCam == null || Mouse.current == null)
            {
                int facing = movement != null ? movement.FacingDirection : 1;
                return (Vector2)transform.position + new Vector2(facing, 0f);
            }

            Vector2 screenPos = Mouse.current.position.ReadValue();
            return mainCam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, Mathf.Abs(mainCam.transform.position.z - transform.position.z)));
        }

        // =====================================================================
        // Internal Setup & Input Binding
        // =====================================================================

        private void ResolveComponents()
        {
            rb = GetComponent<Rigidbody2D>();
            circleCollider = GetComponent<CircleCollider2D>();

            if (movement == null) movement = GetComponent<PlayerMovement>();
            if (stats == null) stats = GetComponent<PlayerStats>();
            if (abilities == null) abilities = GetComponent<PlayerAbilities>();
            if (combat == null) combat = GetComponent<PlayerCombat>();
            if (interaction == null) interaction = GetComponent<PlayerInteraction>();
            if (aura == null) aura = GetComponent<PlayerLightAura>();
            if (playerInput == null) playerInput = GetComponent<PlayerInput>();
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

            moveAction = actions.FindAction("Movement") ?? actions.FindAction("Move");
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

            if (launchAction != null)
            {
                launchAction.started += OnLaunch;
                launchAction.canceled += OnLaunch;
            }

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

            if (launchAction != null)
            {
                launchAction.started -= OnLaunch;
                launchAction.canceled -= OnLaunch;
            }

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
