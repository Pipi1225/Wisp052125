using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.Core.SaveSystem;

namespace CradleOfLight.Player
{
    /// <summary>
    /// Quản lý năng lực cơ động của Tinh linh theo hệ thống Ability ID mở rộng:
    /// Ground Dash (Ctrl — P0-M1), cùng khung sẵn sàng cho Launch & Air Dash (P0-M2).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(PlayerMovement))]
    public class PlayerAbilities : MonoBehaviour
    {
        public const string AbilityLaunch = "Ability_Launch";
        public const string AbilityAirDash = "Ability_AirDash";
        public const string AbilityZephyrResistance = "Ability_ZephyrResistance";

        [Header("Initial Unlocked Abilities (Debug / Test)")]
        [SerializeField] private List<string> initialAbilities = new List<string>();

        [Header("Dash Settings")]
        [SerializeField] private float dashSpeed = 13.0f;
        [SerializeField] private float dashDuration = 0.2f;
        [SerializeField] private float groundDashCooldown = 0.6f;

        [Header("Launch Settings")]
        [SerializeField] private float launchSpeed = 20.0f;
        [SerializeField] private float launchStraightDuration = 0.2f;
        [SerializeField] private float launchGravityBlendDuration = 0.15f;

        [Header("References & Audio")]
        [SerializeField] private PlayerMovement movement;
        [SerializeField] private SoundData dashSFX;
        [SerializeField] private SoundData launchSFX;
        [SerializeField] private SoundData actionBlockedSFX;

        private Rigidbody2D rb;
        private readonly HashSet<string> unlockedAbilities = new HashSet<string>();

        private bool canAirDash = true;
        private bool isDashing;
        private bool isLaunching;
        private float groundDashCooldownTimer;
        private Coroutine dashRoutine;
        private Coroutine launchRoutine;

        public bool CanAirDash => canAirDash;
        public bool IsDashing => isDashing;
        public bool IsLaunching => isLaunching;
        public float GroundDashCooldownRemaining => groundDashCooldownTimer;

        public event Action<string> OnAbilityUnlocked;
        public event Action<bool> OnDashStarted; // true = Air Dash, false = Ground Dash
        public event Action OnDashEnded;
        public event Action<Vector2> OnLaunchStarted;
        public event Action OnLaunchEnded;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            if (movement == null) movement = GetComponent<PlayerMovement>();

            for (int i = 0; i < initialAbilities.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(initialAbilities[i]))
                {
                    unlockedAbilities.Add(initialAbilities[i]);
                }
            }
        }

        private void Start()
        {
            LoadAbilitiesFromSave();
        }

        private void Update()
        {
            if (groundDashCooldownTimer > 0f)
            {
                groundDashCooldownTimer = Mathf.Max(0f, groundDashCooldownTimer - Time.deltaTime);
            }
        }

        private void OnDisable()
        {
            CancelActiveMobility();
        }

        /// <summary>Kiểm tra người chơi đã mở khóa kỹ năng theo mã Ability ID hay chưa.</summary>
        public bool HasAbility(string abilityID)
        {
            return !string.IsNullOrEmpty(abilityID) && unlockedAbilities.Contains(abilityID);
        }

        /// <summary>Mở khóa kỹ năng mới và đồng bộ vào GameSaveData.unlockedAbilityIDs.</summary>
        public void UnlockAbility(string abilityID)
        {
            if (string.IsNullOrWhiteSpace(abilityID)) return;
            if (!unlockedAbilities.Add(abilityID)) return;

            if (SaveManager.Instance != null && SaveManager.Instance.CurrentData != null)
            {
                var savedList = SaveManager.Instance.CurrentData.unlockedAbilityIDs;
                if (!savedList.Contains(abilityID))
                {
                    savedList.Add(abilityID);
                }
            }

            OnAbilityUnlocked?.Invoke(abilityID);
            Debug.Log($"[PlayerAbilities] Đã mở khóa kỹ năng: {abilityID}");
        }

        /// <summary>
        /// Thực thi Ground Dash khi chạm đất (cooldown 0.6s, 13 u/s trong 0.2s)
        /// hoặc Air Dash trên không nếu đã mở khóa Ability_AirDash và còn lượt.
        /// </summary>
        public void TryExecuteDash()
        {
            if (isDashing || movement == null || movement.IsMovementLocked) return;

            bool isOnGroundOrCoyote = movement.IsGrounded || movement.CoyoteTimer > 0f;

            if (isOnGroundOrCoyote)
            {
                if (groundDashCooldownTimer > 0f) return;

                groundDashCooldownTimer = groundDashCooldown;
                StartDash(isAirDash: false);
                return;
            }

            // Air Dash (P0-M2): 1 lần mỗi lượt nhảy, có thể nối combo sau Launch
            if (HasAbility(AbilityAirDash) && canAirDash)
            {
                if (isLaunching)
                {
                    CancelLaunchOnly();
                }

                canAirDash = false;
                StartDash(isAirDash: true);
            }
        }

        /// <summary>
        /// Phóng thân thể theo hướng con trỏ chuột (P0-M2): yêu cầu có Ability_Launch,
        /// đang chạm đất (hoặc Coyote Time 0.1s) và không trong trạng thái ngắm bắn.
        /// </summary>
        public void TryExecuteLaunch(Vector2 mouseWorldPos, bool isAiming = false)
        {
            if (isDashing || isLaunching || movement == null) return;

            bool isOnGroundOrCoyote = movement.IsGrounded || movement.CoyoteTimer > 0f;
            if (!HasAbility(AbilityLaunch) || !isOnGroundOrCoyote || isAiming || movement.IsMovementLocked)
            {
                AudioManager.Instance?.PlaySFX(actionBlockedSFX, transform.position);
                return;
            }

            Vector2 dir = (mouseWorldPos - (Vector2)transform.position).normalized;
            if (dir.sqrMagnitude < 0.001f)
            {
                dir = new Vector2(movement.FacingDirection, 0f);
            }

            launchRoutine = StartCoroutine(LaunchRoutine(dir));
        }

        /// <summary>Hồi lượt Air Dash duy nhất khi Tinh linh chạm đất (nối với movement.OnLanded).</summary>
        public void ResetAirDash()
        {
            canAirDash = true;
        }

        /// <summary>Hủy ngang Dash/Launch khi bị trúng đòn hoặc khóa điều khiển.</summary>
        public void CancelActiveMobility()
        {
            if (dashRoutine != null)
            {
                StopCoroutine(dashRoutine);
                dashRoutine = null;
            }

            CancelLaunchOnly();

            if (isDashing)
            {
                isDashing = false;
                movement?.ResetGravityMultiplier();
                movement?.SetMovementLock(false);
                OnDashEnded?.Invoke();
            }
        }

        private void StartDash(bool isAirDash)
        {
            if (dashRoutine != null) StopCoroutine(dashRoutine);
            dashRoutine = StartCoroutine(DashRoutine(isAirDash));
        }

        private IEnumerator DashRoutine(bool isAirDash)
        {
            isDashing = true;
            int dirX = movement.FacingDirection != 0 ? movement.FacingDirection : 1;

            movement.SetMovementLock(true);
            movement.SetGravityMultiplier(0f);

            AudioManager.Instance?.PlaySFX(dashSFX, transform.position);
            OnDashStarted?.Invoke(isAirDash);

            float elapsed = 0f;
            while (elapsed < dashDuration)
            {
                if (rb != null)
                {
                    rb.linearVelocity = new Vector2(dirX * dashSpeed, 0f);
                }

                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
            }

            isDashing = false;
            movement.ResetGravityMultiplier();
            movement.SetMovementLock(false);
            dashRoutine = null;

            OnDashEnded?.Invoke();
        }

        private IEnumerator LaunchRoutine(Vector2 direction)
        {
            isLaunching = true;
            movement.SetMovementLock(true);
            movement.SetGravityMultiplier(0f);

            AudioManager.Instance?.PlaySFX(launchSFX, transform.position);
            OnLaunchStarted?.Invoke(direction);

            // Pha 1: 0.2s bay thẳng tắp bỏ qua trọng lực
            float elapsed = 0f;
            while (elapsed < launchStraightDuration)
            {
                if (rb != null)
                {
                    rb.linearVelocity = direction * launchSpeed;
                }

                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
            }

            // Pha 2: 0.15s kéo dần trọng lực thành quỹ đạo parabol
            float blendElapsed = 0f;
            while (blendElapsed < launchGravityBlendDuration)
            {
                blendElapsed += Time.fixedDeltaTime;
                float t = Mathf.Clamp01(blendElapsed / launchGravityBlendDuration);
                movement.SetGravityMultiplier(t);
                yield return new WaitForFixedUpdate();
            }

            isLaunching = false;
            movement.ResetGravityMultiplier();
            movement.SetMovementLock(false);
            launchRoutine = null;

            OnLaunchEnded?.Invoke();
        }

        private void CancelLaunchOnly()
        {
            if (launchRoutine != null)
            {
                StopCoroutine(launchRoutine);
                launchRoutine = null;
            }

            if (isLaunching)
            {
                isLaunching = false;
                movement?.ResetGravityMultiplier();
                movement?.SetMovementLock(false);
                OnLaunchEnded?.Invoke();
            }
        }

        private void LoadAbilitiesFromSave()
        {
            if (SaveManager.Instance == null || SaveManager.Instance.CurrentData == null) return;

            var savedList = SaveManager.Instance.CurrentData.unlockedAbilityIDs;
            if (savedList == null) return;

            for (int i = 0; i < savedList.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(savedList[i]))
                {
                    unlockedAbilities.Add(savedList[i]);
                }
            }
        }
    }
}
