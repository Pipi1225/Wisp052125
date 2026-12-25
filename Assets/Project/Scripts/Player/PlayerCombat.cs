using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using CradleOfLight.Core;
using CradleOfLight.Core.Audio;
using CradleOfLight.Environment.Interfaces;
using CradleOfLight.Projectiles;

namespace CradleOfLight.Player
{
    /// <summary>
    /// Controls Left Mouse Button aiming and shooting (Hold >= 0.25s enters 0.1x Bullet Time + mirror bounce preview laser,
    /// Tap < 0.25s spawns a FloatingLightOrb), aim cancel [X], hit-interrupt (0 Mana lost), and Mana regen (2/s -> 25/s).
    /// </summary>
    [RequireComponent(typeof(PlayerStats), typeof(PlayerMovement))]
    public class PlayerCombat : MonoBehaviour
    {
        [Header("Mana & Regen")]
        [SerializeField] private float manaCostPerShot = 20.0f;
        [SerializeField] private float normalRegenRate = 2.0f;
        [SerializeField] private float fastRegenRate = 25.0f;
        [SerializeField] private float fastRegenDelay = 3.0f;

        [Header("Bullet Time & Aiming")]
        [SerializeField] private float aimHoldThreshold = 0.25f;
        [SerializeField] private bool enableTapFloatingOrb = false;
        [SerializeField] private bool orbFireOnRelease = true;
        [SerializeField] private float fallbackBulletTimeScale = 0.1f;
        [SerializeField] private float bulletTimeGravityMultiplier = 0.1f;
        [SerializeField, Min(0f)] private float maxBulletTimeDuration = 5.0f;
        [SerializeField] private float maxAimPreviewDistance = 25.0f;
        [SerializeField] private float laserSkinOffset = 0.02f;

        [Header("Projectile & Prefabs")]
        [SerializeField] private ProjectileDataSO projectileData;
        [SerializeField] private GameObject projectilePrefab;
        [SerializeField] private GameObject floatingOrbPrefab;
        [SerializeField] private Transform firePoint;
        [SerializeField] private Vector3 floatingOrbSpawnOffset = new Vector3(0f, 0.85f, 0f);

        [Header("Aim Trajectory Visual (Prefab Nodes)")]
        [SerializeField] private GameObject aimNodePrefab;
        [SerializeField, Min(0.1f)] private float aimNodeSpacing = 0.45f;
        [SerializeField, Min(1)] private int maxAimNodes = 40;
        [SerializeField] private float aimNodeScrollSpeed = 1.5f;
        [SerializeField] private bool rotateNodesAlongPath = true;
        [SerializeField] private bool scaleDownNearEnd = true;
        [SerializeField, Range(0.2f, 1.0f)] private float minEndNodeScale = 0.45f;

        [Header("Aim Laser Visual (Fallback LineRenderer)")]
        [SerializeField] private LineRenderer aimLaser;
        [SerializeField] private Color normalLaserColor = new Color(1f, 0.96f, 0.75f, 0.85f);
        [SerializeField] private Color hintTargetLaserColor = new Color(0.2f, 1f, 0.85f, 0.95f);
        [SerializeField] private LayerMask laserHitMask;

        [Header("Forge Upgrades")]
        [SerializeField] private bool isEmpoweredLight = false;
        [SerializeField] private bool hasRadiantBurst = false;

        [Header("References & Audio")]
        [SerializeField] private PlayerStats stats;
        [SerializeField] private PlayerMovement movement;
        [SerializeField] private SoundData fireSFX;
        [SerializeField] private SoundData bulletTimeEnterSFX;
        [SerializeField] private SoundData cancelAimSFX;
        [SerializeField] private AudioSource bulletTimeAudioSource;
        [SerializeField, Min(0f)] private float bulletTimeAudioStopFade = 0.05f;

        private bool isHoldingAimButton;
        private bool isAimingHold;
        private bool isBulletTimeActive;
        private bool isHintTier2Active;

        private float aimHoldTimer;
        private float bulletTimeElapsed;
        private float timeSinceLastManaUse;
        private float defaultFixedDeltaTime;

        private int mirrorSurfaceLayer;
        private int mirrorFrameLayer;
        private RoomController activeHintRoom;
        private FloatingLightOrb activeAimingOrb;
        private Coroutine bulletTimeAudioRoutine;

        private struct AimNodeEntry
        {
            public GameObject GameObject;
            public Transform Transform;
            public SpriteRenderer Renderer;
            public Vector3 BaseScale;
        }

        private readonly List<Vector3> laserPoints = new List<Vector3>(8);
        private readonly RaycastHit2D[] previewHits = new RaycastHit2D[8];
        private readonly List<AimNodeEntry> aimNodePool = new List<AimNodeEntry>(40);
        private Transform aimNodeContainer;

        public bool IsAiming => isAimingHold || activeAimingOrb != null;
        public bool IsBulletTimeActive => isBulletTimeActive;
        public float MaxBulletTimeDuration => maxBulletTimeDuration;
        public float BulletTimeRemaining =>
            (isBulletTimeActive && maxBulletTimeDuration > 0f)
                ? Mathf.Max(0f, maxBulletTimeDuration - bulletTimeElapsed)
                : 0f;
        public float ManaCostPerShot => manaCostPerShot;
        public bool IsEmpoweredLight => isEmpoweredLight;
        public bool HasRadiantBurst => hasRadiantBurst;

        public event Action OnAimStarted;
        public event Action OnAimEnded;
        public event Action<Vector2> OnShotFired;

        private void Awake()
        {
            if (stats == null) stats = GetComponent<PlayerStats>();
            if (movement == null) movement = GetComponent<PlayerMovement>();
            if (firePoint == null) firePoint = transform;

            defaultFixedDeltaTime = Time.fixedDeltaTime;
            mirrorSurfaceLayer = LayerMask.NameToLayer("MirrorSurface");
            mirrorFrameLayer = LayerMask.NameToLayer("MirrorFrame");

            if (laserHitMask.value == 0)
            {
                laserHitMask = LayerMask.GetMask(
                    "Default",
                    "Ground",
                    "Enemy",
                    "EnemyProjectile",
                    "MirrorSurface",
                    "MirrorFrame",
                    "Interactable"
                );
            }

            if (aimLaser != null)
            {
                aimLaser.enabled = false;
            }

            EnsureBulletTimeAudioSource();
        }

        private void OnEnable()
        {
            RoomController.OnHintTier2Changed += HandleHintTier2Changed;
            LightProjectile.OnProjectileMissed += HandleProjectileMissed;
        }

        private void OnDisable()
        {
            RoomController.OnHintTier2Changed -= HandleHintTier2Changed;
            LightProjectile.OnProjectileMissed -= HandleProjectileMissed;

            if (isAimingHold || isBulletTimeActive)
            {
                ForceInterruptAim();
            }
            else
            {
                HideAimLaser();
            }

            StopBulletTimeSFX(immediate: true);
        }

        private void OnDestroy()
        {
            if (aimNodeContainer != null)
            {
                Destroy(aimNodeContainer.gameObject);
            }
        }

        private void Update()
        {
            UpdateManaRegen();

            if (isHoldingAimButton && !isAimingHold)
            {
                aimHoldTimer += Time.unscaledDeltaTime;
                if (aimHoldTimer >= aimHoldThreshold)
                {
                    StartAimHold();
                }
            }

            if (isBulletTimeActive && maxBulletTimeDuration > 0f && !IsGameplayBlocked())
            {
                bulletTimeElapsed += Time.unscaledDeltaTime;
                if (bulletTimeElapsed >= maxBulletTimeDuration)
                {
                    AutoFireOnBulletTimeTimeout();
                }
            }

            if (isAimingHold)
            {
                UpdateAimLaser(firePoint.position);
            }
            else if (activeAimingOrb != null)
            {
                UpdateAimLaser(activeAimingOrb.transform.position);
            }

            SyncBulletTimeAudioVolume();
        }

        /// <summary>Called when the player starts pressing Left Mouse Button (AimFire.started).</summary>
        public void HandleAimFirePressed()
        {
            if (IsGameplayBlocked() || stats == null || stats.IsDead) return;

            if (enableTapFloatingOrb)
            {
                // If currently aiming from a FloatingLightOrb -> 2nd click fires from the orb (no extra Mana cost)
                if (activeAimingOrb != null)
                {
                    activeAimingOrb.OnOrbClicked();
                    return;
                }

                // Check if the player clicked on a hovering FloatingLightOrb (1st click)
                FloatingLightOrb clickedOrb = FindOrbUnderMouse();
                if (clickedOrb != null)
                {
                    clickedOrb.OnOrbClicked();
                    return;
                }
            }

            if (isHoldingAimButton || isAimingHold) return;

            if (stats.CurrentMana < manaCostPerShot)
            {
                stats.NotifyInsufficientMana();
                return;
            }

            isHoldingAimButton = true;
            aimHoldTimer = 0f;
        }

        /// <summary>Called when the player releases Left Mouse Button (AimFire.canceled).</summary>
        public void HandleAimFireReleased()
        {
            // Hold-aim-release mode for FloatingLightOrb: fires immediately from the orb center on mouse release
            if (enableTapFloatingOrb && activeAimingOrb != null && orbFireOnRelease)
            {
                activeAimingOrb.OnOrbClicked();
                return;
            }

            if (!isHoldingAimButton) return;
            isHoldingAimButton = false;

            if (isAimingHold)
            {
                ReleaseAimFire();
            }
            else if (enableTapFloatingOrb)
            {
                ExecuteTapAim();
            }
        }

        /// <summary>Hold LMB (>= 0.25s): enables Bullet Time, locks A/D movement, reduces gravity by 90%, and shows the aim laser.</summary>
        public void StartAimHold()
        {
            if (isAimingHold || stats == null || stats.CurrentMana < manaCostPerShot) return;

            isAimingHold = true;
            EnterBulletTime();

            UpdateAimLaser(firePoint.position);
            OnAimStarted?.Invoke();
        }

        /// <summary>Releases LMB while Hold-aiming: consumes 20 Mana, fires LightProjectile, and exits Bullet Time.</summary>
        public void ReleaseAimFire()
        {
            if (!isAimingHold) return;

            Vector2 fireDir = GetAimDirectionFromOrigin(firePoint.position);
            isAimingHold = false;
            HideAimLaser();
            ExitBulletTime();

            if (stats != null && stats.ConsumeMana(manaCostPerShot))
            {
                timeSinceLastManaUse = 0f;
                SpawnLightProjectile(firePoint.position, fireDir);
            }

            OnAimEnded?.Invoke();
        }

        /// <summary>Tap LMB (< 0.25s): immediately consumes 20 Mana and spawns a FloatingLightOrb hovering for 8.0s (M04.03).</summary>
        public void ExecuteTapAim()
        {
            if (!enableTapFloatingOrb) return;

            if (floatingOrbPrefab == null)
            {
                Debug.Log("[PlayerCombat] Tap Aim requires FloatingLightOrb Prefab to be assigned (M04.03).");
                return;
            }

            if (stats == null || !stats.ConsumeMana(manaCostPerShot)) return;

            timeSinceLastManaUse = 0f;
            GameObject orbObj = Instantiate(floatingOrbPrefab, transform.position + floatingOrbSpawnOffset, Quaternion.identity);
            if (orbObj.TryGetComponent<FloatingLightOrb>(out var orb))
            {
                orb.Initialize(this, transform, floatingOrbSpawnOffset);
            }
        }

        /// <summary>Called by FloatingLightOrb on 1st click: enables Bullet Time and AimNode trajectory from the orb center.</summary>
        public void EnterOrbAimMode(FloatingLightOrb orb)
        {
            if (!enableTapFloatingOrb || orb == null) return;

            if (isAimingHold)
            {
                isAimingHold = false;
            }

            activeAimingOrb = orb;
            EnterBulletTime();
            UpdateAimLaser(orb.transform.position);
            OnAimStarted?.Invoke();
        }

        /// <summary>Called by FloatingLightOrb on 2nd click: fires LightProjectile from the orb center and exits Bullet Time.</summary>
        public void FireFromOrb(FloatingLightOrb orb, Vector2 origin, Vector2 direction)
        {
            if (activeAimingOrb == orb)
            {
                activeAimingOrb = null;
            }

            HideAimLaser();
            ExitBulletTime();
            SpawnLightProjectile(origin, direction);
            OnAimEnded?.Invoke();
        }

        /// <summary>Called by FloatingLightOrb when aiming is cancelled via [X] or when the orb dissipates mid-aim.</summary>
        public void NotifyOrbAimEnded(FloatingLightOrb orb)
        {
            if (activeAimingOrb != orb) return;

            activeAimingOrb = null;
            HideAimLaser();
            ExitBulletTime();
            OnAimEnded?.Invoke();
        }

        /// <summary>[X] key: cancels Bullet Time aim. Hold -> 0 Mana spent; Tap Orb -> no Mana refund (orb keeps hovering).</summary>
        public void CancelAim()
        {
            if (activeAimingOrb != null)
            {
                activeAimingOrb.CancelOrbAim();
                AudioManager.Instance?.PlaySFX(cancelAimSFX, transform.position);
                return;
            }

            if (!isAimingHold && !isHoldingAimButton) return;

            isHoldingAimButton = false;
            if (!isAimingHold) return;

            isAimingHold = false;
            HideAimLaser();
            ExitBulletTime();

            AudioManager.Instance?.PlaySFX(cancelAimSFX, transform.position);
            OnAimEnded?.Invoke();
        }

        /// <summary>Called when taking damage while aiming (wired to stats.OnDamaged): interrupts Bullet Time with 0 Mana lost.</summary>
        public void ForceInterruptAim()
        {
            isHoldingAimButton = false;

            if (activeAimingOrb != null)
            {
                activeAimingOrb.CancelOrbAim();
                return;
            }

            if (!isAimingHold && !isBulletTimeActive) return;

            isAimingHold = false;
            HideAimLaser();
            ExitBulletTime();
            OnAimEnded?.Invoke();
        }

        public void EnterBulletTime()
        {
            if (isBulletTimeActive) return;
            isBulletTimeActive = true;
            bulletTimeElapsed = 0f;

            if (GameManager.Instance != null)
            {
                GameManager.Instance.SetBulletTime(true);
            }
            else
            {
                Time.timeScale = fallbackBulletTimeScale;
                Time.fixedDeltaTime = defaultFixedDeltaTime * Time.timeScale;
            }

            if (movement != null)
            {
                movement.SetMovementLock(true);
                movement.StopHorizontalVelocity();
                movement.SetGravityMultiplier(bulletTimeGravityMultiplier);
            }

            PlayBulletTimeSFX();
        }

        public void ExitBulletTime()
        {
            if (!isBulletTimeActive) return;
            isBulletTimeActive = false;
            bulletTimeElapsed = 0f;

            StopBulletTimeSFX();

            if (GameManager.Instance != null)
            {
                GameManager.Instance.SetBulletTime(false);
            }
            else
            {
                Time.timeScale = 1f;
                Time.fixedDeltaTime = defaultFixedDeltaTime;
            }

            if (movement != null)
            {
                movement.ResetGravityMultiplier();
                movement.SetMovementLock(false);
            }
        }

        private void AutoFireOnBulletTimeTimeout()
        {
            isHoldingAimButton = false;

            if (isAimingHold)
            {
                ReleaseAimFire();
            }
            else if (activeAimingOrb != null)
            {
                activeAimingOrb.OnOrbClicked();
            }
            else
            {
                ExitBulletTime();
            }
        }

        private void EnsureBulletTimeAudioSource()
        {
            if (bulletTimeAudioSource != null) return;

            bulletTimeAudioSource = gameObject.AddComponent<AudioSource>();
            bulletTimeAudioSource.playOnAwake = false;
            bulletTimeAudioSource.loop = false;
            bulletTimeAudioSource.spatialBlend = 0f;
            bulletTimeAudioSource.bypassEffects = true;
        }

        private void PlayBulletTimeSFX()
        {
            if (bulletTimeEnterSFX == null || bulletTimeEnterSFX.clip == null) return;

            EnsureBulletTimeAudioSource();

            if (bulletTimeAudioRoutine != null)
            {
                StopCoroutine(bulletTimeAudioRoutine);
                bulletTimeAudioRoutine = null;
            }

            float effectiveVolume = AudioManager.Instance != null ? AudioManager.Instance.EffectiveSFXVolume : 1f;
            float targetVolume = bulletTimeEnterSFX.volume * effectiveVolume;
            if (targetVolume <= 0.0001f)
            {
                bulletTimeAudioSource.Stop();
                return;
            }

            float clipLen = bulletTimeEnterSFX.clip.length;
            float startSec = Mathf.Clamp(bulletTimeEnterSFX.startTime, 0f, Mathf.Max(0f, clipLen - 0.05f));

            bulletTimeAudioSource.clip = bulletTimeEnterSFX.clip;
            bulletTimeAudioSource.pitch = bulletTimeEnterSFX.pitch;
            bulletTimeAudioSource.loop = bulletTimeEnterSFX.isLooping;
            bulletTimeAudioSource.volume = targetVolume;
            bulletTimeAudioSource.time = startSec;
            bulletTimeAudioSource.Play();

            if (!bulletTimeEnterSFX.isLooping && bulletTimeEnterSFX.maxDuration > 0f && isActiveAndEnabled)
            {
                bulletTimeAudioRoutine = StartCoroutine(BulletTimeTrimmedRoutine(bulletTimeEnterSFX, startSec));
            }
        }

        private void StopBulletTimeSFX(bool immediate = false)
        {
            if (bulletTimeAudioRoutine != null)
            {
                StopCoroutine(bulletTimeAudioRoutine);
                bulletTimeAudioRoutine = null;
            }

            if (bulletTimeAudioSource == null || !bulletTimeAudioSource.isPlaying) return;

            if (immediate || bulletTimeAudioStopFade <= 0.001f || !isActiveAndEnabled)
            {
                bulletTimeAudioSource.Stop();
                return;
            }

            bulletTimeAudioRoutine = StartCoroutine(FadeOutBulletTimeAudioRoutine(bulletTimeAudioStopFade));
        }

        private void SyncBulletTimeAudioVolume()
        {
            if (!isBulletTimeActive || bulletTimeEnterSFX == null) return;
            if (bulletTimeAudioSource == null || !bulletTimeAudioSource.isPlaying || bulletTimeAudioRoutine != null) return;

            float effectiveVolume = AudioManager.Instance != null ? AudioManager.Instance.EffectiveSFXVolume : 1f;
            bulletTimeAudioSource.volume = bulletTimeEnterSFX.volume * effectiveVolume;
        }

        private IEnumerator BulletTimeTrimmedRoutine(SoundData data, float startSec)
        {
            float remaining = data.clip.length - startSec;
            float playDur = Mathf.Min(data.maxDuration, remaining);
            if (playDur <= 0.02f)
            {
                if (bulletTimeAudioSource != null) bulletTimeAudioSource.Stop();
                bulletTimeAudioRoutine = null;
                yield break;
            }

            float realPlayDur = playDur / Mathf.Max(0.1f, Mathf.Abs(data.pitch));
            float fadeDur = Mathf.Clamp(data.fadeOutDuration, 0f, realPlayDur * 0.5f);
            float holdDur = Mathf.Max(0f, realPlayDur - fadeDur);

            if (holdDur > 0f)
            {
                yield return new WaitForSecondsRealtime(holdDur);
            }

            if (fadeDur > 0f && bulletTimeAudioSource != null && bulletTimeAudioSource.isPlaying)
            {
                float currentStartVol = bulletTimeAudioSource.volume;
                float elapsed = 0f;
                while (elapsed < fadeDur && bulletTimeAudioSource != null && bulletTimeAudioSource.isPlaying)
                {
                    elapsed += Time.unscaledDeltaTime;
                    bulletTimeAudioSource.volume = Mathf.Lerp(currentStartVol, 0f, Mathf.Clamp01(elapsed / fadeDur));
                    yield return null;
                }
            }

            if (bulletTimeAudioSource != null) bulletTimeAudioSource.Stop();
            bulletTimeAudioRoutine = null;
        }

        private IEnumerator FadeOutBulletTimeAudioRoutine(float duration)
        {
            float startVol = bulletTimeAudioSource != null ? bulletTimeAudioSource.volume : 0f;
            float elapsed = 0f;
            while (elapsed < duration && bulletTimeAudioSource != null && bulletTimeAudioSource.isPlaying)
            {
                elapsed += Time.unscaledDeltaTime;
                bulletTimeAudioSource.volume = Mathf.Lerp(startVol, 0f, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }

            if (bulletTimeAudioSource != null)
            {
                bulletTimeAudioSource.Stop();
            }

            bulletTimeAudioRoutine = null;
        }

        /// <summary>Regenerates Mana in Game Time (Time.deltaTime -> slows 90% in Bullet Time): 2/s, ramping to 25/s after 3s idle.</summary>
        public void UpdateManaRegen()
        {
            if (stats == null || stats.IsDead) return;

            timeSinceLastManaUse += Time.deltaTime;
            if (stats.CurrentMana >= stats.MaxMana) return;

            float regenRate = (timeSinceLastManaUse >= fastRegenDelay) ? fastRegenRate : normalRegenRate;
            stats.RestoreMana(regenRate * Time.deltaTime);
        }

        /// <summary>Spawns a LightProjectile in the specified direction (shared by Hold Aim and FloatingLightOrb).</summary>
        public LightProjectile SpawnLightProjectile(Vector2 origin, Vector2 direction)
        {
            if (projectilePrefab == null)
            {
                Debug.LogWarning("[PlayerCombat] Projectile Prefab is not assigned in the Inspector!", this);
                return null;
            }

            GameObject obj = Instantiate(projectilePrefab, origin, Quaternion.identity);
            LightProjectile proj = obj.GetComponent<LightProjectile>();
            if (proj != null)
            {
                proj.Initialize(direction, projectileData, isEmpoweredLight, hasRadiantBurst);
            }

            AudioManager.Instance?.PlaySFX(fireSFX, origin);
            OnShotFired?.Invoke(direction);
            return proj;
        }

        // Upgrade hooks for UpgradeManager (P0-M2)
        public void SetNormalRegenRate(float rate) => normalRegenRate = Mathf.Max(0.1f, rate);
        public void SetFastRegenDelay(float delay) => fastRegenDelay = Mathf.Max(0.1f, delay);
        public void SetEmpoweredLight(bool enabled) => isEmpoweredLight = enabled;
        public void SetRadiantBurst(bool enabled) => hasRadiantBurst = enabled;

        private void UpdateAimLaser(Vector2 origin)
        {
            if (aimNodePrefab == null && aimLaser == null) return;

            Vector2 dir = GetAimDirectionFromOrigin(origin);
            float castRadius = projectileData != null ? projectileData.circleCastRadius : 0.1f;
            int maxBounces = projectileData != null ? projectileData.maxBounceLimit : 3;

            ContactFilter2D filter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = laserHitMask,
                useTriggers = true
            };

            laserPoints.Clear();
            laserPoints.Add(origin);

            bool hitsTargetWithHint = false;
            int bouncesUsed = 0;
            Vector2 currentOrigin = origin;
            Vector2 currentDir = dir;

            for (int seg = 0; seg <= maxBounces; seg++)
            {
                int hitCount = Physics2D.CircleCast(currentOrigin, castRadius, currentDir, filter, previewHits, maxAimPreviewDistance);
                RaycastHit2D hit = FindFirstPreviewHit(hitCount);

                if (hit.collider == null)
                {
                    laserPoints.Add(currentOrigin + currentDir * maxAimPreviewDistance);
                    break;
                }

                laserPoints.Add(hit.point);

                int hitLayer = hit.collider.gameObject.layer;

                // Mirror frame blocks the aim ray
                if (mirrorFrameLayer >= 0 && hitLayer == mirrorFrameLayer)
                {
                    break;
                }

                if (mirrorSurfaceLayer >= 0 && hitLayer == mirrorSurfaceLayer)
                {
                    if (bouncesUsed >= maxBounces)
                    {
                        break;
                    }

                    bouncesUsed++;
                    currentDir = Vector2.Reflect(currentDir, hit.normal).normalized;
                    currentOrigin = hit.point + hit.normal * (castRadius + laserSkinOffset);
                    continue;
                }

                if (hit.collider.GetComponent<IDamageable>() != null || hit.collider.GetComponentInParent<IDamageable>() != null)
                {
                    hitsTargetWithHint = true;
                }

                break;
            }

            Color laserColor = (isHintTier2Active && hitsTargetWithHint) ? hintTargetLaserColor : normalLaserColor;

            // Prefer displaying the aim path with chained visual prefab nodes if aimNodePrefab is assigned
            if (aimNodePrefab != null)
            {
                if (aimLaser != null && aimLaser.enabled)
                {
                    aimLaser.enabled = false;
                }

                UpdateAimNodeTrail(laserColor);
            }
            else if (aimLaser != null)
            {
                aimLaser.enabled = true;
                aimLaser.positionCount = laserPoints.Count;
                for (int i = 0; i < laserPoints.Count; i++)
                {
                    aimLaser.SetPosition(i, laserPoints[i]);
                }

                aimLaser.startColor = laserColor;
                aimLaser.endColor = laserColor;
            }
        }

        private void UpdateAimNodeTrail(Color nodeColor)
        {
            if (laserPoints.Count < 2)
            {
                HideAimNodes();
                return;
            }

            float spacing = Mathf.Max(0.1f, aimNodeSpacing);
            float scrollOffset = aimNodeScrollSpeed > 0f
                ? Mathf.Repeat(Time.unscaledTime * aimNodeScrollSpeed, spacing)
                : 0f;

            // Compute total aim path length to taper node size near the end (if scaleDownNearEnd is enabled)
            float totalLength = 0f;
            for (int i = 0; i < laserPoints.Count - 1; i++)
            {
                totalLength += Vector3.Distance(laserPoints[i], laserPoints[i + 1]);
            }

            if (totalLength <= 0.001f)
            {
                HideAimNodes();
                return;
            }

            int usedCount = 0;
            float nextSpawnDist = scrollOffset > 0.001f ? scrollOffset : spacing * 0.5f;
            float walkedDist = 0f;

            for (int seg = 0; seg < laserPoints.Count - 1 && usedCount < maxAimNodes; seg++)
            {
                Vector3 segStart = laserPoints[seg];
                Vector3 segEnd = laserPoints[seg + 1];
                Vector3 segVec = segEnd - segStart;
                float segLen = segVec.magnitude;
                if (segLen <= 0.0001f) continue;

                Vector3 segDir = segVec / segLen;
                float segAngle = Mathf.Atan2(segDir.y, segDir.x) * Mathf.Rad2Deg;

                while (nextSpawnDist <= walkedDist + segLen && usedCount < maxAimNodes)
                {
                    float localDist = nextSpawnDist - walkedDist;
                    Vector3 nodePos = segStart + segDir * localDist;

                    AimNodeEntry node = GetOrCreateAimNode(usedCount);
                    if (!node.GameObject.activeSelf) node.GameObject.SetActive(true);

                    node.Transform.position = nodePos;
                    node.Transform.rotation = rotateNodesAlongPath
                        ? Quaternion.Euler(0f, 0f, segAngle)
                        : Quaternion.identity;

                    if (scaleDownNearEnd)
                    {
                        float progress = Mathf.Clamp01(nextSpawnDist / totalLength);
                        float scaleFactor = Mathf.Lerp(1f, minEndNodeScale, progress);
                        node.Transform.localScale = node.BaseScale * scaleFactor;
                    }
                    else
                    {
                        node.Transform.localScale = node.BaseScale;
                    }

                    if (node.Renderer != null)
                    {
                        node.Renderer.color = nodeColor;
                    }

                    usedCount++;
                    nextSpawnDist += spacing;
                }

                walkedDist += segLen;
            }

            for (int i = usedCount; i < aimNodePool.Count; i++)
            {
                if (aimNodePool[i].GameObject != null && aimNodePool[i].GameObject.activeSelf)
                {
                    aimNodePool[i].GameObject.SetActive(false);
                }
            }
        }

        private AimNodeEntry GetOrCreateAimNode(int index)
        {
            if (index < aimNodePool.Count && aimNodePool[index].GameObject != null)
            {
                return aimNodePool[index];
            }

            if (aimNodeContainer == null)
            {
                GameObject containerObj = new GameObject("AimTrajectoryPool");
                aimNodeContainer = containerObj.transform;
            }

            GameObject obj = Instantiate(aimNodePrefab, aimNodeContainer);
            AimNodeEntry entry = new AimNodeEntry
            {
                GameObject = obj,
                Transform = obj.transform,
                Renderer = obj.GetComponentInChildren<SpriteRenderer>(),
                BaseScale = obj.transform.localScale
            };

            if (index < aimNodePool.Count)
            {
                aimNodePool[index] = entry;
            }
            else
            {
                aimNodePool.Add(entry);
            }

            return entry;
        }

        private void HideAimNodes()
        {
            for (int i = 0; i < aimNodePool.Count; i++)
            {
                if (aimNodePool[i].GameObject != null && aimNodePool[i].GameObject.activeSelf)
                {
                    aimNodePool[i].GameObject.SetActive(false);
                }
            }
        }

        private RaycastHit2D FindFirstPreviewHit(int hitCount)
        {
            int bestIndex = -1;
            float bestDist = float.MaxValue;

            for (int i = 0; i < hitCount; i++)
            {
                Collider2D col = previewHits[i].collider;
                if (col == null || col.gameObject == gameObject || col.CompareTag("Player")) continue;

                if (col.isTrigger)
                {
                    int layer = col.gameObject.layer;
                    bool isRelevantTrigger =
                        (mirrorSurfaceLayer >= 0 && layer == mirrorSurfaceLayer) ||
                        (mirrorFrameLayer >= 0 && layer == mirrorFrameLayer) ||
                        col.GetComponent<IDamageable>() != null ||
                        col.GetComponentInParent<IDamageable>() != null;

                    if (!isRelevantTrigger) continue;
                }

                if (previewHits[i].distance < bestDist)
                {
                    bestDist = previewHits[i].distance;
                    bestIndex = i;
                }
            }

            return bestIndex >= 0 ? previewHits[bestIndex] : default;
        }

        public Vector2 GetAimDirectionFromOrigin(Vector2 origin)
        {
            if (!TryGetMouseWorldPosition(transform.position.z, out Vector2 worldPos))
            {
                int facing = movement != null ? movement.FacingDirection : 1;
                return new Vector2(facing, 0f);
            }

            Vector2 dir = worldPos - origin;
            if (dir.sqrMagnitude < 0.0001f)
            {
                int facing = movement != null ? movement.FacingDirection : 1;
                return new Vector2(facing, 0f);
            }

            return dir.normalized;
        }

        private FloatingLightOrb FindOrbUnderMouse()
        {
            if (FloatingLightOrb.ActiveOrbs.Count == 0) return null;
            if (!TryGetMouseWorldPosition(transform.position.z, out Vector2 mouseWorld)) return null;

            FloatingLightOrb closest = null;
            float bestSqrDist = float.MaxValue;

            for (int i = 0; i < FloatingLightOrb.ActiveOrbs.Count; i++)
            {
                FloatingLightOrb orb = FloatingLightOrb.ActiveOrbs[i];
                if (orb == null || !orb.ContainsWorldPoint(mouseWorld)) continue;

                float sqrDist = ((Vector2)orb.transform.position - mouseWorld).sqrMagnitude;
                if (sqrDist < bestSqrDist)
                {
                    bestSqrDist = sqrDist;
                    closest = orb;
                }
            }

            return closest;
        }

        private bool TryGetMouseWorldPosition(float targetZ, out Vector2 worldPos)
        {
            UnityEngine.Camera mainCam = UnityEngine.Camera.main;
            if (mainCam == null || Mouse.current == null)
            {
                worldPos = Vector2.zero;
                return false;
            }

            Vector2 screenPos = Mouse.current.position.ReadValue();
            Vector3 world = mainCam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, Mathf.Abs(mainCam.transform.position.z - targetZ)));
            worldPos = world;
            return true;
        }

        private void HideAimLaser()
        {
            if (aimLaser != null)
            {
                aimLaser.enabled = false;
                aimLaser.positionCount = 0;
            }

            HideAimNodes();
        }

        private void HandleHintTier2Changed(RoomController room, bool active)
        {
            activeHintRoom = active ? room : null;
            isHintTier2Active = active;
        }

        private void HandleProjectileMissed(LightProjectile proj)
        {
            if (activeHintRoom != null)
            {
                activeHintRoom.RegisterMissedShot();
                return;
            }

            RoomController[] rooms = FindObjectsByType<RoomController>();
            for (int i = 0; i < rooms.Length; i++)
            {
                if (rooms[i] != null && !rooms[i].IsCleared &&
                    rooms[i].TryGetComponent<BoxCollider2D>(out var roomBounds) &&
                    roomBounds.OverlapPoint(transform.position))
                {
                    rooms[i].RegisterMissedShot();
                    break;
                }
            }
        }

        private bool IsGameplayBlocked()
        {
            if (GameManager.Instance == null) return false;

            GameState state = GameManager.Instance.CurrentState;
            return state == GameState.Paused
                || state == GameState.Cutscene
                || state == GameState.MainMenu
                || state == GameState.GameOver
                || state == GameState.Victory;
        }
    }
}
