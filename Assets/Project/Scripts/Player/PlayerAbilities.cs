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
    /// Manages the Wisp's mobility abilities via an extensible Ability ID system:
    /// Ground Dash (Ctrl - P0-M1), along with Launch and Air Dash (P0-M2).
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
        [Tooltip("Keeps movement input (A/D, Jump) locked and IsLaunching true until past the parabolic apex (vy < threshold) or grounded.")]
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

        /// <summary>Checks whether the player has unlocked the ability matching the given Ability ID.</summary>
        public bool HasAbility(string abilityID)
        {
            return !string.IsNullOrEmpty(abilityID) && unlockedAbilities.Contains(abilityID);
        }

        /// <summary>Unlocks a new ability and syncs it to GameSaveData.unlockedAbilityIDs.</summary>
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
            Debug.Log($"[PlayerAbilities] Unlocked ability: {abilityID}");
        }

        /// <summary>
        /// Executes Ground Dash when grounded (0.6s cooldown, 13 u/s for 0.2s)
        /// or Air Dash mid-air if Ability_AirDash is unlocked and still available.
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

            // Air Dash (P0-M2): once per jump, can chain as a combo after Launch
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
        /// Starts charging Launch when holding Right Mouse Button: stops movement and shows the aim arrow following the cursor.
        /// If useChargeLaunch is disabled, launches immediately in legacy mode.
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

        /// <summary>Updates the aim arrow angle, Bullet Time, and auto-launches when max hold duration is exceeded.</summary>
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

        /// <summary>Releases Right Mouse Button: exits Bullet Time and launches with charged force if past the minimum threshold, otherwise cancels.</summary>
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

        /// <summary>Cancels Launch charge (when pressing [X], taking damage, dashing, or leaving the ground).</summary>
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
        /// Immediately launches the body toward the mouse cursor (used when useChargeLaunch is disabled or for direct testing).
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

            // Sync FacingDirection to the mouse launch direction so Air Dash / Dash / Camera do not snap back to the old key direction
            if (Mathf.Abs(dir.x) > 0.01f)
            {
                movement.SetFacingDirection(dir.x > 0f ? 1 : -1);
            }

            launchRoutine = StartCoroutine(LaunchRoutine(dir, launchSpeed));
        }

        /// <summary>Restores the single Air Dash charge when the Wisp lands (wired to movement.OnLanded).</summary>
        public void ResetAirDash()
        {
            canAirDash = true;
        }

        /// <summary>Interrupts active Dash/Launch/Charge when damaged or when controls are locked.</summary>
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

            // Phase 1: straight-line flight ignoring gravity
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

            // Phase 2: smoothly blend gravity back in to form a parabolic arc
            float blendElapsed = 0f;
            while (blendElapsed < launchGravityBlendDuration)
            {
                blendElapsed += Time.fixedDeltaTime;
                float t = Mathf.Clamp01(blendElapsed / launchGravityBlendDuration);
                movement.SetGravityMultiplier(t);
                yield return new WaitForFixedUpdate();
            }

            movement.ResetGravityMultiplier();

            // Phase 3: keep movement locked and IsLaunching true until past the parabolic apex (vy < launchApexVelocityY) or grounded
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
