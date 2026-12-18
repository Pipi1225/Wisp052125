using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using CradleOfLight.Core;
using CradleOfLight.Core.Audio;
using CradleOfLight.Core.CameraSystem;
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
        [SerializeField, Min(1f)] private float minLaunchSpeed = 11.0f;
        [SerializeField] private float launchStraightDuration = 0.2f;
        [SerializeField] private float launchGravityBlendDuration = 0.15f;
        [Tooltip("Giữ khóa input di chuyển (A/D, Jump) và IsLaunching cho tới khi qua đỉnh parabol (vy < ngưỡng) hoặc chạm đất.")]
        [SerializeField] private bool lockMovementUntilApex = true;
        [SerializeField] private float launchApexVelocityY = -0.01f;
        [SerializeField, Min(0.1f)] private float maxLaunchCoastDuration = 1.0f;

        [Header("Launch Charge & Direction Arrow")]
        [SerializeField] private bool useChargeLaunch = true;
        [SerializeField, Min(0f)] private float minLaunchChargeTime = 0.12f;
        [SerializeField, Min(0.05f)] private float maxLaunchChargeTime = 0.35f;
        [SerializeField] private bool enableLaunchBulletTime = true;
        [SerializeField, Min(0f)] private float maxLaunchChargeHoldDuration = 3.0f;
        [SerializeField, Range(0f, 45f)] private float minGroundLaunchAngle = 10f;
        [SerializeField] private Transform launchArrowRoot;
        [SerializeField, Min(0f)] private float launchArrowOffset = 0.8f;
        [SerializeField] private Vector2 launchArrowScaleRange = new Vector2(0.65f, 1.2f);

        [Header("References & Audio")]
        [SerializeField] private PlayerMovement movement;
        [SerializeField] private SoundData dashSFX;
        [SerializeField] private SoundData launchAimSFX;
        [SerializeField] private SoundData launchSFX;
        [SerializeField] private SoundData actionBlockedSFX;
        [SerializeField, Min(0f)] private float launchAimAudioStopFade = 0.05f;

        private Rigidbody2D rb;
        private readonly HashSet<string> unlockedAbilities = new HashSet<string>();

        private bool canAirDash = true;
        private bool isDashing;
        private bool isLaunching;
        private bool isChargingLaunch;
        private bool isAimingLaunch;
        private bool isLaunchBulletTimeActive;
        private float launchChargeTimer;
        private float activeLaunchSpeed;
        private float defaultFixedDeltaTime;
        private Vector2 currentLaunchChargeDir = Vector2.right;
        private Vector3 launchArrowBaseScale = Vector3.one;
        private float groundDashCooldownTimer;
        private AudioSource launchAimAudioSource;
        private Coroutine launchAimAudioRoutine;
        private Coroutine dashRoutine;
        private Coroutine launchRoutine;

        public bool CanAirDash => canAirDash;
        public bool IsDashing => isDashing;
        public bool IsLaunching => isLaunching;
        public bool IsChargingLaunch => isChargingLaunch;
        public bool IsAimingLaunch => isAimingLaunch;
        public bool IsLaunchBulletTimeActive => isLaunchBulletTimeActive;
        public float LaunchChargeNormalized
        {
            get
            {
                if (launchChargeTimer < minLaunchChargeTime) return 0f;
                float span = maxLaunchChargeTime - minLaunchChargeTime;
                return span > 0.001f ? Mathf.Clamp01((launchChargeTimer - minLaunchChargeTime) / span) : 1f;
            }
        }
        public float LaunchSpeed => activeLaunchSpeed > 0f ? activeLaunchSpeed : launchSpeed;
        public float GroundDashCooldownRemaining => groundDashCooldownTimer;

        public event Action<string> OnAbilityUnlocked;
        public event Action<bool> OnDashStarted; // true = Air Dash, false = Ground Dash
        public event Action OnDashEnded;
        public event Action OnLaunchChargeStarted;
        public event Action OnLaunchChargeEnded;
        public event Action<Vector2> OnLaunchStarted;
        public event Action OnLaunchEnded;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            if (movement == null) movement = GetComponent<PlayerMovement>();
            defaultFixedDeltaTime = Time.fixedDeltaTime;

            if (launchArrowRoot != null)
            {
                launchArrowBaseScale = launchArrowRoot.localScale;
                launchArrowRoot.gameObject.SetActive(false);
            }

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
            StopLaunchAimSFX(immediate: true);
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
            if (isDashing || movement == null) return;
            if (movement.IsMovementLocked && !isLaunching && !isChargingLaunch) return;

            if (isChargingLaunch)
            {
                CancelLaunchCharge();
            }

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
        /// Bắt đầu tụ lực Launch khi nhấn giữ Chuột phải: dừng di chuyển và hiện mũi tên xoay theo chuột.
        /// Nếu tắt useChargeLaunch sẽ phóng ngay lập tức như chế độ cũ.
        /// </summary>
        public void BeginLaunchCharge(Vector2 mouseWorldPos, bool isAiming = false)
        {
            if (IsGameplayBlocked()) return;

            if (!useChargeLaunch)
            {
                TryExecuteLaunch(mouseWorldPos, isAiming);
                return;
            }

            if (isDashing || isLaunching || isChargingLaunch || movement == null) return;

            bool isOnGroundOrCoyote = movement.IsGrounded || movement.CoyoteTimer > 0f;
            if (!HasAbility(AbilityLaunch) || !isOnGroundOrCoyote || isAiming || movement.IsMovementLocked)
            {
                AudioManager.Instance?.PlaySFX(actionBlockedSFX, transform.position);
                return;
            }

            isChargingLaunch = true;
            launchChargeTimer = 0f;
            movement.SetMovementLock(true);
            movement.StopHorizontalVelocity();

            currentLaunchChargeDir = ComputeClampedLaunchDirection(mouseWorldPos);
            if (Mathf.Abs(currentLaunchChargeDir.x) > 0.01f)
            {
                movement.SetFacingDirection(currentLaunchChargeDir.x > 0f ? 1 : -1);
            }

            if (minLaunchChargeTime <= 0.001f)
            {
                EnterLaunchAimPhase();
            }
            else
            {
                HideLaunchArrow();
            }

            OnLaunchChargeStarted?.Invoke();
        }

        /// <summary>Cập nhật góc mũi tên chỉ hướng, Bullet Time và tự động phóng khi quá thời gian tối đa.</summary>
        public void UpdateLaunchChargeAim(Vector2 mouseWorldPos)
        {
            if (!isChargingLaunch || movement == null || IsGameplayBlocked()) return;

            if (!movement.IsGrounded && movement.CoyoteTimer <= 0f)
            {
                CancelLaunchCharge();
                return;
            }

            launchChargeTimer += Time.unscaledDeltaTime;

            currentLaunchChargeDir = ComputeClampedLaunchDirection(mouseWorldPos);

            if (Mathf.Abs(currentLaunchChargeDir.x) > 0.01f)
            {
                movement.SetFacingDirection(currentLaunchChargeDir.x > 0f ? 1 : -1);
            }

            if (launchChargeTimer >= minLaunchChargeTime)
            {
                if (!isAimingLaunch)
                {
                    EnterLaunchAimPhase();
                }

                UpdateLaunchArrowVisual(currentLaunchChargeDir, LaunchChargeNormalized);
                SyncLaunchAimAudioVolume();
            }

            if (maxLaunchChargeHoldDuration > 0f && launchChargeTimer >= maxLaunchChargeHoldDuration)
            {
                ReleaseLaunchCharge(mouseWorldPos);
            }
        }

        /// <summary>Thả Chuột phải: nếu tụ đủ ngưỡng tối thiểu sẽ thoát Bullet Time và phóng đi theo lực tụ, ngược lại hủy.</summary>
        public void ReleaseLaunchCharge(Vector2 mouseWorldPos)
        {
            if (!isChargingLaunch) return;

            currentLaunchChargeDir = ComputeClampedLaunchDirection(mouseWorldPos);
            float heldTime = launchChargeTimer;
            float chargeT = LaunchChargeNormalized;
            Vector2 dir = currentLaunchChargeDir;

            isChargingLaunch = false;
            isAimingLaunch = false;
            launchChargeTimer = 0f;
            HideLaunchArrow();
            StopLaunchAimSFX();
            ExitLaunchBulletTime();
            OnLaunchChargeEnded?.Invoke();

            if (heldTime < minLaunchChargeTime)
            {
                movement?.SetMovementLock(false);
                return;
            }

            if (Mathf.Abs(dir.x) > 0.01f)
            {
                movement?.SetFacingDirection(dir.x > 0f ? 1 : -1);
            }

            float clampedMinSpeed = Mathf.Min(minLaunchSpeed, launchSpeed);
            float effectiveSpeed = Mathf.Lerp(clampedMinSpeed, launchSpeed, chargeT);
            launchRoutine = StartCoroutine(LaunchRoutine(dir, effectiveSpeed));
        }

        /// <summary>Hủy tụ lực Launch (khi bấm [X], bị trúng đòn, Dash hoặc rời mặt đất).</summary>
        public void CancelLaunchCharge()
        {
            if (!isChargingLaunch) return;

            isChargingLaunch = false;
            isAimingLaunch = false;
            launchChargeTimer = 0f;
            HideLaunchArrow();
            StopLaunchAimSFX();
            ExitLaunchBulletTime();
            movement?.SetMovementLock(false);
            OnLaunchChargeEnded?.Invoke();
        }

        /// <summary>
        /// Phóng thân thể tức thì theo hướng con trỏ chuột (dùng khi tắt useChargeLaunch hoặc gọi test trực tiếp).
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

            Vector2 dir = ComputeClampedLaunchDirection(mouseWorldPos);

            // Đồng bộ luôn FacingDirection theo hướng phóng chuột để Air Dash / Dash / Camera không bị giật ngược về hướng bấm phím cũ
            if (Mathf.Abs(dir.x) > 0.01f)
            {
                movement.SetFacingDirection(dir.x > 0f ? 1 : -1);
            }

            launchRoutine = StartCoroutine(LaunchRoutine(dir, launchSpeed));
        }

        /// <summary>Hồi lượt Air Dash duy nhất khi Tinh linh chạm đất (nối với movement.OnLanded).</summary>
        public void ResetAirDash()
        {
            canAirDash = true;
        }

        /// <summary>Hủy ngang Dash/Launch/Charge khi bị trúng đòn hoặc khóa điều khiển.</summary>
        public void CancelActiveMobility()
        {
            CancelLaunchCharge();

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

        private Vector2 ComputeClampedLaunchDirection(Vector2 mouseWorldPos)
        {
            Vector2 raw = mouseWorldPos - (Vector2)transform.position;
            float fallbackFacing = movement != null && movement.FacingDirection != 0 ? movement.FacingDirection : 1f;

            if (raw.sqrMagnitude < 0.0001f)
            {
                raw = new Vector2(fallbackFacing, 0f);
            }

            float signX = raw.x < -0.001f ? -1f : (raw.x > 0.001f ? 1f : fallbackFacing);
            float pitchDeg = Mathf.Atan2(raw.y, Mathf.Abs(raw.x)) * Mathf.Rad2Deg;

            if (pitchDeg < minGroundLaunchAngle)
            {
                pitchDeg = minGroundLaunchAngle;
            }

            float rad = pitchDeg * Mathf.Deg2Rad;
            return new Vector2(signX * Mathf.Cos(rad), Mathf.Sin(rad)).normalized;
        }

        private void UpdateLaunchArrowVisual(Vector2 dir, float chargeT)
        {
            if (launchArrowRoot == null) return;

            float scaleMult = Mathf.Lerp(launchArrowScaleRange.x, launchArrowScaleRange.y, chargeT);
            float zAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

            launchArrowRoot.position = (Vector2)transform.position + dir * launchArrowOffset;
            launchArrowRoot.rotation = Quaternion.Euler(0f, 0f, zAngle);
            launchArrowRoot.localScale = launchArrowBaseScale * scaleMult;
        }

        private void EnterLaunchAimPhase()
        {
            if (isAimingLaunch) return;
            isAimingLaunch = true;

            UpdateLaunchArrowVisual(currentLaunchChargeDir, LaunchChargeNormalized);
            if (launchArrowRoot != null && !launchArrowRoot.gameObject.activeSelf)
            {
                launchArrowRoot.gameObject.SetActive(true);
            }

            if (enableLaunchBulletTime)
            {
                EnterLaunchBulletTime();
            }

            PlayLaunchAimSFX();
        }

        private void HideLaunchArrow()
        {
            if (launchArrowRoot != null && launchArrowRoot.gameObject.activeSelf)
            {
                launchArrowRoot.gameObject.SetActive(false);
            }
        }

        private void EnsureLaunchAimAudioSource()
        {
            if (launchAimAudioSource != null) return;

            launchAimAudioSource = gameObject.AddComponent<AudioSource>();
            launchAimAudioSource.playOnAwake = false;
            launchAimAudioSource.loop = false;
            launchAimAudioSource.spatialBlend = 0f;
            launchAimAudioSource.bypassEffects = true;
        }

        private void PlayLaunchAimSFX()
        {
            if (launchAimSFX == null || launchAimSFX.clip == null) return;

            EnsureLaunchAimAudioSource();

            if (launchAimAudioRoutine != null)
            {
                StopCoroutine(launchAimAudioRoutine);
                launchAimAudioRoutine = null;
            }

            float effectiveVolume = AudioManager.Instance != null ? AudioManager.Instance.EffectiveSFXVolume : 1f;
            float targetVolume = launchAimSFX.volume * effectiveVolume;
            if (targetVolume <= 0.0001f)
            {
                launchAimAudioSource.Stop();
                return;
            }

            float clipLen = launchAimSFX.clip.length;
            float startSec = Mathf.Clamp(launchAimSFX.startTime, 0f, Mathf.Max(0f, clipLen - 0.05f));

            launchAimAudioSource.clip = launchAimSFX.clip;
            launchAimAudioSource.pitch = launchAimSFX.pitch;
            launchAimAudioSource.loop = launchAimSFX.isLooping;
            launchAimAudioSource.volume = targetVolume;
            launchAimAudioSource.time = startSec;
            launchAimAudioSource.Play();

            if (!launchAimSFX.isLooping && launchAimSFX.maxDuration > 0f && isActiveAndEnabled)
            {
                launchAimAudioRoutine = StartCoroutine(LaunchAimTrimmedRoutine(launchAimSFX, startSec));
            }
        }

        private void StopLaunchAimSFX(bool immediate = false)
        {
            if (launchAimAudioRoutine != null)
            {
                StopCoroutine(launchAimAudioRoutine);
                launchAimAudioRoutine = null;
            }

            if (launchAimAudioSource == null || !launchAimAudioSource.isPlaying) return;

            if (immediate || launchAimAudioStopFade <= 0.001f || !isActiveAndEnabled)
            {
                launchAimAudioSource.Stop();
                return;
            }

            launchAimAudioRoutine = StartCoroutine(FadeOutLaunchAimAudioRoutine(launchAimAudioStopFade));
        }

        private void SyncLaunchAimAudioVolume()
        {
            if (!isAimingLaunch || launchAimSFX == null) return;
            if (launchAimAudioSource == null || !launchAimAudioSource.isPlaying || launchAimAudioRoutine != null) return;

            float effectiveVolume = AudioManager.Instance != null ? AudioManager.Instance.EffectiveSFXVolume : 1f;
            launchAimAudioSource.volume = launchAimSFX.volume * effectiveVolume;
        }

        private IEnumerator LaunchAimTrimmedRoutine(SoundData data, float startSec)
        {
            float remaining = data.clip.length - startSec;
            float playDur = Mathf.Min(data.maxDuration, remaining);
            if (playDur <= 0.02f)
            {
                if (launchAimAudioSource != null) launchAimAudioSource.Stop();
                launchAimAudioRoutine = null;
                yield break;
            }

            float realPlayDur = playDur / Mathf.Max(0.1f, Mathf.Abs(data.pitch));
            float fadeDur = Mathf.Clamp(data.fadeOutDuration, 0f, realPlayDur * 0.5f);
            float holdDur = Mathf.Max(0f, realPlayDur - fadeDur);

            if (holdDur > 0f)
            {
                yield return new WaitForSecondsRealtime(holdDur);
            }

            if (fadeDur > 0f && launchAimAudioSource != null && launchAimAudioSource.isPlaying)
            {
                float currentStartVol = launchAimAudioSource.volume;
                float elapsed = 0f;
                while (elapsed < fadeDur && launchAimAudioSource != null && launchAimAudioSource.isPlaying)
                {
                    elapsed += Time.unscaledDeltaTime;
                    launchAimAudioSource.volume = Mathf.Lerp(currentStartVol, 0f, Mathf.Clamp01(elapsed / fadeDur));
                    yield return null;
                }
            }

            if (launchAimAudioSource != null) launchAimAudioSource.Stop();
            launchAimAudioRoutine = null;
        }

        private IEnumerator FadeOutLaunchAimAudioRoutine(float duration)
        {
            float startVol = launchAimAudioSource != null ? launchAimAudioSource.volume : 0f;
            float elapsed = 0f;
            while (elapsed < duration && launchAimAudioSource != null && launchAimAudioSource.isPlaying)
            {
                elapsed += Time.unscaledDeltaTime;
                launchAimAudioSource.volume = Mathf.Lerp(startVol, 0f, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }

            if (launchAimAudioSource != null)
            {
                launchAimAudioSource.Stop();
            }

            launchAimAudioRoutine = null;
        }

        private void EnterLaunchBulletTime()
        {
            if (isLaunchBulletTimeActive) return;
            isLaunchBulletTimeActive = true;

            if (GameManager.Instance != null)
            {
                GameManager.Instance.SetBulletTime(true);
            }
            else
            {
                Time.timeScale = 0.1f;
                Time.fixedDeltaTime = defaultFixedDeltaTime * Time.timeScale;
                CameraZoomController.Instance?.ZoomBulletTime(true);
            }
        }

        private void ExitLaunchBulletTime()
        {
            if (!isLaunchBulletTimeActive) return;
            isLaunchBulletTimeActive = false;

            if (GameManager.Instance != null)
            {
                GameManager.Instance.SetBulletTime(false);
            }
            else
            {
                Time.timeScale = 1f;
                Time.fixedDeltaTime = defaultFixedDeltaTime;
                CameraZoomController.Instance?.ZoomBulletTime(false);
            }
        }

        private bool IsGameplayBlocked()
        {
            if (GameManager.Instance == null) return false;
            GameState state = GameManager.Instance.CurrentState;
            return state == GameState.Paused ||
                   state == GameState.Cutscene ||
                   state == GameState.GameOver ||
                   state == GameState.Victory;
        }

        private IEnumerator LaunchRoutine(Vector2 direction, float speed)
        {
            isLaunching = true;
            activeLaunchSpeed = Mathf.Max(1f, speed);
            movement.SetMovementLock(true);
            movement.SetGravityMultiplier(0f);

            AudioManager.Instance?.PlaySFX(launchSFX, transform.position);
            OnLaunchStarted?.Invoke(direction);

            // Pha 1: bay thẳng tắp bỏ qua trọng lực
            float elapsed = 0f;
            while (elapsed < launchStraightDuration)
            {
                if (rb != null)
                {
                    rb.linearVelocity = direction * activeLaunchSpeed;
                }

                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
            }

            // Pha 2: kéo dần trọng lực thành quỹ đạo parabol
            float blendElapsed = 0f;
            while (blendElapsed < launchGravityBlendDuration)
            {
                blendElapsed += Time.fixedDeltaTime;
                float t = Mathf.Clamp01(blendElapsed / launchGravityBlendDuration);
                movement.SetGravityMultiplier(t);
                yield return new WaitForFixedUpdate();
            }

            movement.ResetGravityMultiplier();

            // Pha 3: Giữ khóa di chuyển & IsLaunching cho tới khi qua đỉnh parabol (vy < launchApexVelocityY) hoặc chạm đất
            if (lockMovementUntilApex && rb != null)
            {
                float coastElapsed = 0f;
                while (coastElapsed < maxLaunchCoastDuration &&
                       rb.linearVelocity.y >= launchApexVelocityY &&
                       !movement.IsGrounded)
                {
                    yield return new WaitForFixedUpdate();
                    coastElapsed += Time.fixedDeltaTime;
                }
            }

            isLaunching = false;
            activeLaunchSpeed = 0f;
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
                activeLaunchSpeed = 0f;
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
