using System.Collections.Generic;
using UnityEngine;
using CradleOfLight.Core;

namespace CradleOfLight.Player
{
    /// <summary>
    /// Module SRP chuyên phụ trách Animation & hướng xoay hình ảnh (Visuals) của Tinh linh:
    /// - Lắng nghe các event từ PlayerMovement, PlayerAbilities, PlayerCombat, PlayerStats để điều khiển Animator.
    /// - Xoay visualRoot 360 độ theo hướng Launch (mà không cần vẽ thêm sprite hướng khác).
    /// - Chạy mượt Aim animation theo UnscaledTime trong Bullet Time và tự dừng khi Pause.
    /// - An toàn khi chưa gán Animator hoặc mới tạo một phần Parameter (không spam warning Console).
    /// </summary>
    public class PlayerAnimator : MonoBehaviour
    {
        // Tên Parameter chuẩn dùng trong Animator Controller
        public const string ParamSpeedX = "SpeedX";
        public const string ParamVelocityY = "VelocityY";
        public const string ParamIsMoving = "IsMoving";
        public const string ParamIsGrounded = "IsGrounded";
        public const string ParamIsDashing = "IsDashing";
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

        [Header("Launch 360° Visual Rotation")]
        [SerializeField] private bool rotateVisualOnLaunch = true;
        [SerializeField] private bool followVelocityDuringLaunch = true;
        [SerializeField, Min(60f)] private float launchRotationSpeed = 1080f;
        [SerializeField, Min(60f)] private float resetRotationSpeed = 720f;

        private readonly HashSet<int> availableParamHashes = new HashSet<int>();
        private RuntimeAnimatorController cachedController;
        private Vector2 activeLaunchDirection = Vector2.right;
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

        /// <summary>Làm mới danh sách Parameter hiện có trong Animator Controller (gọi lại nếu đổi Controller lúc runtime).</summary>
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

            if (useUnscaledTimeDuringBulletTime && combat != null && combat.IsBulletTimeActive)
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
            bool isLaunching = abilities != null && abilities.IsLaunching;
            bool isAiming = combat != null && combat.IsAiming;
            bool isHitting = stats != null && stats.IsKnockedBack;
            bool isMoving = isGrounded && !isDashing && !isLaunching && !isAiming && !isHitting && speedX > moveSpeedThreshold;

            SetFloatSafe(HashSpeedX, speedX);
            SetFloatSafe(HashVelocityY, velocityY);
            SetBoolSafe(HashIsMoving, isMoving);
            SetBoolSafe(HashIsGrounded, isGrounded);
            SetBoolSafe(HashIsDashing, isDashing);
            SetBoolSafe(HashIsLaunching, isLaunching);
            SetBoolSafe(HashIsAiming, isAiming);
            SetBoolSafe(HashIsHitting, isHitting);
        }

        private void UpdateVisualRotation()
        {
            if (visualRoot == null || visualRoot == transform) return;

            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            if (rotateVisualOnLaunch && abilities != null && abilities.IsLaunching)
            {
                Vector2 dir = activeLaunchDirection;
                if (followVelocityDuringLaunch && rb != null && rb.linearVelocity.sqrMagnitude > 0.25f)
                {
                    dir = rb.linearVelocity.normalized;
                }

                ApplyLaunchOrientation(dir, instant: false, dt: dt);
                return;
            }

            // Trả mượt góc xoay về 0 độ sau khi kết thúc Launch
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
            wasAirborne = true;

            if (rotateVisualOnLaunch)
            {
                ApplyLaunchOrientation(activeLaunchDirection, instant: true, dt: 0f);
            }

            SetTriggerSafe(HashLaunch);
        }

        private void HandleLaunchEnded()
        {
            // LateUpdate sẽ tự trả mượt visualRoot về 0 độ
        }

        private void HandleDamaged()
        {
            ResetVisualRotationImmediate();
            SetBoolSafe(HashIsHitting, true);
            SetTriggerSafe(HashHit);
        }

        private void HandleRespawned()
        {
            wasAirborne = false;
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
