using System.Collections.Generic;
using UnityEngine;
using CradleOfLight.Core;

namespace CradleOfLight.Player
{
    /// <summary>
    /// SRP module dedicated to the Wisp's Animation and visual rotation (Visuals):
    /// - Listens to events from PlayerMovement, PlayerAbilities, PlayerCombat, and PlayerStats to drive the Animator.
    /// - Rotates visualRoot 360 deg along the Launch direction without needing extra directional sprites.
    /// - Runs Aim animations smoothly in UnscaledTime during Bullet Time and pauses automatically when Paused.
    /// - Safe when Animator is unassigned or only a subset of Parameters exist (no Console warning spam).
    /// </summary>
    public class PlayerAnimator : MonoBehaviour
    {
        // Standard Parameter names used in the Animator Controller
        public const string ParamSpeedX = "SpeedX";
        public const string ParamVelocityY = "VelocityY";
        public const string ParamIsMoving = "IsMoving";
        public const string ParamIsGrounded = "IsGrounded";
        public const string ParamIsDashing = "IsDashing";
        public const string ParamIsAimLaunch = "IsAimLaunch";
        public const string ParamIsLaunching = "IsLaunching";
        public const string ParamIsAiming = "IsAiming";
        public const string ParamIsHitting = "IsHitting";

        public const string TriggerJump = "Jump";
        public const string TriggerLand = "Land";
        public const string TriggerDash = "Dash";
        public const string TriggerLaunch = "Launch";
        public const string TriggerHit = "Hit";
        public const string TriggerRespawn = "Respawn";

        private static readonly int HashSpeedX = Animator.StringToHash(ParamSpeedX);
        private static readonly int HashVelocityY = Animator.StringToHash(ParamVelocityY);
        private static readonly int HashIsMoving = Animator.StringToHash(ParamIsMoving);
        private static readonly int HashIsGrounded = Animator.StringToHash(ParamIsGrounded);
        private static readonly int HashIsDashing = Animator.StringToHash(ParamIsDashing);
        private static readonly int HashIsAimLaunch = Animator.StringToHash(ParamIsAimLaunch);
        private static readonly int HashIsLaunching = Animator.StringToHash(ParamIsLaunching);
        private static readonly int HashIsAiming = Animator.StringToHash(ParamIsAiming);
        private static readonly int HashIsHitting = Animator.StringToHash(ParamIsHitting);

        private static readonly int HashJump = Animator.StringToHash(TriggerJump);
        private static readonly int HashLand = Animator.StringToHash(TriggerLand);
        private static readonly int HashDash = Animator.StringToHash(TriggerDash);
        private static readonly int HashLaunch = Animator.StringToHash(TriggerLaunch);
        private static readonly int HashHit = Animator.StringToHash(TriggerHit);
        private static readonly int HashRespawn = Animator.StringToHash(TriggerRespawn);

        [Header("Visual & Animator References")]
        [SerializeField] private Animator animator;
        [SerializeField] private Transform visualRoot;

        [Header("Player Module References")]
        [SerializeField] private Rigidbody2D rb;
        [SerializeField] private PlayerMovement movement;
        [SerializeField] private PlayerAbilities abilities;
        [SerializeField] private PlayerCombat combat;
        [SerializeField] private PlayerStats stats;

        [Header("Animation Thresholds")]
        [SerializeField, Min(0.01f)] private float moveSpeedThreshold = 0.15f;
        [SerializeField] private bool useUnscaledTimeDuringBulletTime = true;

        [Header("Launch 360 deg Visual Rotation")]
        [SerializeField] private bool rotateVisualOnLaunch = true;
        [SerializeField] private bool followVelocityDuringLaunch = true;
        [Tooltip("Keeps visual rotation and IsLaunching active until Y velocity drops below this threshold (after the 0.35s Launch ends).")]
        [SerializeField] private float launchArcEndVelocityY = -0.01f;
        [SerializeField, Min(60f)] private float launchRotationSpeed = 1080f;
        [SerializeField, Min(60f)] private float resetRotationSpeed = 720f;

        private readonly HashSet<int> availableParamHashes = new HashSet<int>();
        private RuntimeAnimatorController cachedController;
        private Vector2 activeLaunchDirection = Vector2.right;
        private float launchInitialSpeedX;
        private int launchFacingDirection = 1;
        private bool isInLaunchArc;
        private bool wasAirborne;

        private void Reset()
        {
            ResolveReferences();
        }

        private void Awake()
        {
            ResolveReferences();
            RefreshAnimatorParameters();
        }

        private void OnEnable()
        {
            ResolveReferences();
            RefreshAnimatorParameters();
            BindEvents();
        }

        private void OnDisable()
        {
            UnbindEvents();
            isInLaunchArc = false;
            ResetVisualRotationImmediate();
        }

        private void Update()
        {
            if (animator != null && animator.runtimeAnimatorController != cachedController)
            {
                RefreshAnimatorParameters();
            }

            UpdateAnimatorPlaybackMode();
            SyncContinuousParameters();
        }

        private void LateUpdate()
        {
            UpdateVisualRotation();
        }

        /// <summary>Refreshes the cached list of Parameters in the Animator Controller (call again if swapped at runtime).</summary>
        public void RefreshAnimatorParameters()
        {
            availableParamHashes.Clear();
            cachedController = animator != null ? animator.runtimeAnimatorController : null;

            if (animator == null || cachedController == null || !animator.isActiveAndEnabled) return;

            AnimatorControllerParameter[] parameters = animator.parameters;
            for (int i = 0; i < parameters.Length; i++)
            {
                availableParamHashes.Add(parameters[i].nameHash);
            }
        }

        private void ResolveReferences()
        {
            rb = GetComponent<Rigidbody2D>();
            movement = GetComponent<PlayerMovement>();
            abilities = GetComponent<PlayerAbilities>();
            combat = GetComponent<PlayerCombat>();
            stats = GetComponent<PlayerStats>();
            animator = GetComponentInChildren<Animator>();

            if (visualRoot == null && animator != null && animator.transform != transform)
            {
                visualRoot = animator.transform;
            }
        }

        private void BindEvents()
        {
            if (movement != null)
            {
                movement.OnJumped += HandleJumped;
                movement.OnLanded += HandleLanded;
            }

            if (abilities != null)
            {
                abilities.OnDashStarted += HandleDashStarted;
                abilities.OnLaunchStarted += HandleLaunchStarted;
                abilities.OnLaunchEnded += HandleLaunchEnded;
            }

            if (stats != null)
            {
                stats.OnDamaged += HandleDamaged;
                stats.OnRespawned += HandleRespawned;
            }
        }

        private void UnbindEvents()
        {
            if (movement != null)
            {
                movement.OnJumped -= HandleJumped;
                movement.OnLanded -= HandleLanded;
            }

            if (abilities != null)
            {
                abilities.OnDashStarted -= HandleDashStarted;
                abilities.OnLaunchStarted -= HandleLaunchStarted;
                abilities.OnLaunchEnded -= HandleLaunchEnded;
            }

            if (stats != null)
            {
                stats.OnDamaged -= HandleDamaged;
                stats.OnRespawned -= HandleRespawned;
            }
        }

        private void UpdateAnimatorPlaybackMode()
        {
            if (animator == null) return;

            bool isPaused = GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.Paused;
            if (isPaused)
            {
                animator.speed = 0f;
                return;
            }

            animator.speed = 1f;

            bool isBulletTime = (combat != null && combat.IsBulletTimeActive) ||
                                (abilities != null && abilities.IsLaunchBulletTimeActive);

            if (useUnscaledTimeDuringBulletTime && isBulletTime)
            {
                if (animator.updateMode != AnimatorUpdateMode.UnscaledTime)
                {
                    animator.updateMode = AnimatorUpdateMode.UnscaledTime;
                }
            }
            else if (animator.updateMode != AnimatorUpdateMode.Normal)
            {
                animator.updateMode = AnimatorUpdateMode.Normal;
            }
        }

        private void SyncContinuousParameters()
        {
            bool isGrounded = movement != null && movement.IsGrounded;
            if (!isGrounded)
            {
                wasAirborne = true;
            }

            if (animator == null || cachedController == null) return;

            float speedX = rb != null ? Mathf.Abs(rb.linearVelocity.x) : 0f;
            float velocityY = rb != null ? rb.linearVelocity.y : 0f;
            bool isDashing = abilities != null && abilities.IsDashing;
            bool isAimLaunch = abilities != null && abilities.IsAimingLaunch;
            bool isAbilityLaunching = abilities != null && abilities.IsLaunching;
            bool isAiming = combat != null && combat.IsAiming;
            bool isHitting = stats != null && stats.IsKnockedBack;

            UpdateLaunchArcState(isGrounded, isAbilityLaunching, isDashing, isAiming, isHitting, velocityY);

            bool isMoving = isGrounded && !isDashing && !isAimLaunch && !isInLaunchArc && !isAiming && !isHitting && speedX > moveSpeedThreshold;

            SetFloatSafe(HashSpeedX, speedX);
            SetFloatSafe(HashVelocityY, velocityY);
            SetBoolSafe(HashIsMoving, isMoving);
            SetBoolSafe(HashIsGrounded, isGrounded);
            SetBoolSafe(HashIsDashing, isDashing);
            SetBoolSafe(HashIsAimLaunch, isAimLaunch);
            SetBoolSafe(HashIsLaunching, isInLaunchArc);
            SetBoolSafe(HashIsAiming, isAiming);
            SetBoolSafe(HashIsHitting, isHitting);
        }

        private void UpdateLaunchArcState(bool isGrounded, bool isAbilityLaunching, bool isDashing, bool isAiming, bool isHitting, float velocityY)
        {
            if (isAbilityLaunching)
            {
                isInLaunchArc = true;
                return;
            }

            if (isInLaunchArc && (isGrounded || isDashing || isAiming || isHitting || velocityY < launchArcEndVelocityY))
            {
                isInLaunchArc = false;
            }
        }

        private void UpdateVisualRotation()
        {
            if (visualRoot == null || visualRoot == transform) return;

            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            if (rotateVisualOnLaunch && isInLaunchArc)
            {
                Vector2 dir = activeLaunchDirection;
                if (followVelocityDuringLaunch && rb != null)
                {
                    Vector2 vel = rb.linearVelocity;
                    if (vel.x * launchFacingDirection < -0.25f)
                    {
                        launchFacingDirection = vel.x > 0f ? 1 : -1;
                        movement?.SetFacingDirection(launchFacingDirection);
                    }

                    // Preserve a minimum X component based on initial Launch horizontal speed so horizontal braking does not snap Atan2 straight to 90 deg
                    float effectiveX = Mathf.Max(Mathf.Abs(vel.x), launchInitialSpeedX);
                    Vector2 curvedDir = new Vector2(launchFacingDirection * effectiveX, vel.y);
                    if (curvedDir.sqrMagnitude > 0.0001f)
                    {
                        dir = curvedDir.normalized;
                        activeLaunchDirection = dir;
                    }
                }

                ApplyLaunchOrientation(dir, instant: false, dt: dt);
                return;
            }

            // Smoothly return visual rotation to 0 deg after Launch ends
            if (Quaternion.Angle(visualRoot.localRotation, Quaternion.identity) > 0.1f)
            {
                visualRoot.localRotation = Quaternion.RotateTowards(
                    visualRoot.localRotation,
                    Quaternion.identity,
                    resetRotationSpeed * dt
                );
            }
            else if (visualRoot.localRotation != Quaternion.identity)
            {
                visualRoot.localRotation = Quaternion.identity;
            }
        }

        private void ApplyLaunchOrientation(Vector2 dir, bool instant, float dt)
        {
            if (visualRoot == null || visualRoot == transform || dir.sqrMagnitude < 0.0001f) return;

            int fallbackFacing = movement != null ? movement.FacingDirection : (visualRoot.localScale.x < 0f ? -1 : 1);
            int facing = dir.x < -0.01f ? -1 : (dir.x > 0.01f ? 1 : fallbackFacing);

            if (movement != null)
            {
                movement.SetVisualFacing(facing);
            }
            else
            {
                Vector3 scale = visualRoot.localScale;
                scale.x = Mathf.Abs(scale.x) * facing;
                visualRoot.localScale = scale;
            }

            float pitchAngle = Mathf.Atan2(dir.y, Mathf.Abs(dir.x)) * Mathf.Rad2Deg;
            float zRot = facing >= 0 ? pitchAngle : -pitchAngle;
            Quaternion targetRot = Quaternion.Euler(0f, 0f, zRot);

            if (instant)
            {
                visualRoot.localRotation = targetRot;
            }
            else
            {
                visualRoot.localRotation = Quaternion.RotateTowards(
                    visualRoot.localRotation,
                    targetRot,
                    launchRotationSpeed * dt
                );
            }
        }

        private void ResetVisualRotationImmediate()
        {
            if (visualRoot != null && visualRoot != transform)
            {
                visualRoot.localRotation = Quaternion.identity;
            }
        }

        // =====================================================================
        // Event Handlers
        // =====================================================================

        private void HandleJumped()
        {
            wasAirborne = true;
            SetTriggerSafe(HashJump);
        }

        private void HandleLanded()
        {
            if (!wasAirborne) return;
            wasAirborne = false;
            SetTriggerSafe(HashLand);
        }

        private void HandleDashStarted(bool isAirDash)
        {
            isInLaunchArc = false;
            ResetVisualRotationImmediate();
            if (movement != null)
            {
                movement.SetVisualFacing(movement.FacingDirection);
            }
            SetTriggerSafe(HashDash);
        }

        private void HandleLaunchStarted(Vector2 launchDir)
        {
            activeLaunchDirection = launchDir.sqrMagnitude > 0.0001f ? launchDir.normalized : Vector2.right;
            int fallbackFacing = movement != null ? movement.FacingDirection : 1;
            launchFacingDirection = activeLaunchDirection.x < -0.01f ? -1 : (activeLaunchDirection.x > 0.01f ? 1 : fallbackFacing);
            float launchSpd = abilities != null ? abilities.LaunchSpeed : 20f;
            launchInitialSpeedX = Mathf.Abs(activeLaunchDirection.x) * launchSpd;

            isInLaunchArc = true;
            wasAirborne = true;

            if (rotateVisualOnLaunch)
            {
                ApplyLaunchOrientation(activeLaunchDirection, instant: true, dt: 0f);
            }

            SetTriggerSafe(HashLaunch);
        }

        private void HandleLaunchEnded()
        {
            // Keep isInLaunchArc active until VelocityY < launchArcEndVelocityY (parabolic apex), then LateUpdate smoothly resets rotation to 0 deg
        }

        private void HandleDamaged()
        {
            isInLaunchArc = false;
            ResetVisualRotationImmediate();
            SetBoolSafe(HashIsHitting, true);
            SetTriggerSafe(HashHit);
        }

        private void HandleRespawned()
        {
            wasAirborne = false;
            isInLaunchArc = false;
            ResetVisualRotationImmediate();
            SetBoolSafe(HashIsHitting, false);
            SetTriggerSafe(HashRespawn);
        }

        // =====================================================================
        // Safe Animator Parameter Helpers
        // =====================================================================

        private void SetFloatSafe(int hash, float value)
        {
            if (availableParamHashes.Contains(hash))
            {
                animator.SetFloat(hash, value);
            }
        }

        private void SetBoolSafe(int hash, bool value)
        {
            if (availableParamHashes.Contains(hash))
            {
                animator.SetBool(hash, value);
            }
        }

        private void SetTriggerSafe(int hash)
        {
            if (animator != null && cachedController != null && availableParamHashes.Contains(hash))
            {
                animator.SetTrigger(hash);
            }
        }
    }
}
