using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using CradleOfLight.Core;
using CradleOfLight.Core.Audio;
using CradleOfLight.Core.CameraSystem;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Enemies.Base;
using CradleOfLight.Environment.Puzzles;
using CradleOfLight.Player;
using CradleOfLight.Projectiles;
using CradleOfLight.UI;
using WindZone = CradleOfLight.Environment.Puzzles.WindZone;

namespace CradleOfLight.Enemies.Bosses
{
    /// <summary>
    /// Final Boss of the Wind Region in LVL-03 Room 4 (M06.05): Ancient Wind Core (6 HP).
    /// - Phase 1 (Phase1_Shockwaves, HP 6 -> 4): Direct damage allowed; emits periodic shockwave rings.
    /// - Phase 2 (Phase2_VortexStorm, HP 3 -> 1): Activates reversing WindZone storm (bossVortex) and closes Wind Armor.
    ///   After a storm volley, calls ExposeCoreWeakpoint() -> Vulnerable_Exposed for 4.0s (use mirrors + Bullet Time to strike).
    /// - On Defeat: Disables storm, purifies "AREA_Wind", unlocks Ability_AirDash & Ability_ZephyrResistance,
    ///   opens SealGate_LVL03_AFTER_BOSS, and triggers Autosave.
    /// </summary>
    public class WindCoreBoss : BossBase
    {
        [Header("Arena & Activation")]
        [SerializeField, Min(0f)] private float arenaDetectRadius = 14.0f;
        [SerializeField] private bool zoomCameraInArena = true;
        [SerializeField] private WindZone bossVortex;
        [SerializeField] private ReflectionMirror[] arenaMirrors;

        [Header("Phase Progression & Rewards")]
        [Tooltip("Boss transitions from Phase 1 into Phase 2 (Vortex Storm) when HP drops to or below this value.")]
        [SerializeField, Min(1)] private int phase2HealthThreshold = 3;
        [Tooltip("Additional ability unlocked alongside BossBase.rewardAbilityID (Ability_AirDash) upon defeat.")]
        [SerializeField] private string secondaryRewardAbilityID = PlayerAbilities.AbilityZephyrResistance;
        [SerializeField] private string victoryNotificationText = "Wind Region Purified! Unlocked: Air Dash & Zephyr Resistance";

        [Header("Phase 1: Shockwaves")]
        [SerializeField, Min(0.5f)] private float phase1ShockwaveInterval = 3.0f;
        [SerializeField, Min(1f)] private float phase1ShockwaveMaxRadius = 9.0f;
        [SerializeField, Min(1f)] private float phase1ShockwaveSpeed = 7.5f;

        [Header("Phase 2: Vortex Storm & Exposed Weakpoint")]
        [SerializeField, Min(0.5f)] private float phase2ShockwaveInterval = 2.2f;
        [SerializeField, Min(1f)] private float phase2ShockwaveMaxRadius = 11.0f;
        [SerializeField, Min(1f)] private float phase2ShockwaveSpeed = 9.5f;
        [Tooltip("Number of shockwave attacks in Phase2_VortexStorm before opening the weakpoint.")]
        [SerializeField, Min(1)] private int attacksBeforeExpose = 2;
        [Tooltip("Duration (seconds) the core weakpoint stays exposed and vulnerable.")]
        [SerializeField, Min(1f)] private float exposedDuration = 4.0f;
        [Tooltip("Optional hit cap per expose window (0 = unlimited hits during the 4.0s window).")]
        [SerializeField, Min(0)] private int maxHitsPerExpose = 2;
        [Tooltip("Optional radial projectiles fired during Phase 2 shockwave bursts.")]
        [SerializeField] private GameObject windProjectilePrefab;
        [SerializeField, Min(0)] private int phase2ProjectileCount = 0;
        [SerializeField, Min(1f)] private float phase2ProjectileSpeed = 6.5f;

        [Header("Shared Damage Settings")]
        [SerializeField, Min(0.1f)] private float shockwaveBandThickness = 0.55f;
        [SerializeField, Min(1)] private int shockwaveDamage = 1;
        [SerializeField, Min(1)] private int contactDamage = 1;
        [SerializeField, Min(0.1f)] private float contactDamageCooldown = 0.6f;

        [Header("Animation")]
        [SerializeField] private Animator coreAnimator;
        [SerializeField] private string telegraphTriggerName = "Telegraph";
        [SerializeField] private string shatterTriggerName = "Shatter";
        [SerializeField] private string isPhase2BoolName = "IsPhase2";
        [SerializeField] private string isArmoredBoolName = "IsArmored";
        [SerializeField] private string isExposedBoolName = "IsExposed";
        [Tooltip("Fallback telegraph delay if no Animator Controller / Telegraph trigger is wired yet.")]
        [SerializeField, Min(0.1f)] private float fallbackTelegraphDelay = 0.6f;
        [SerializeField, Min(0f)] private float shatterVisualDuration = 1.2f;
        [SerializeField] private bool playShatterSFXByAnimationEvent = true;

        [Header("Room Purification (On Boss Defeat)")]
        [SerializeField] private RoomController linkedRoomController;
        [SerializeField] private Light2D arenaAmbientLight;
        [SerializeField] private float purifiedLightIntensity = 1.0f;
        [SerializeField] private ParticleSystem purificationWaveVFX;

        [Header("Visuals, VFX & Audio")]
        [Tooltip("Optional wind armor visual enabled while armored in Phase2_VortexStorm.")]
        [SerializeField] private GameObject armorVisual;
        [Tooltip("Optional core weakpoint Light2D enabled while in Vulnerable_Exposed.")]
        [SerializeField] private Light2D exposedCoreLight;
        [Tooltip("Pixel Art shockwave ring SpriteRenderer.")]
        [SerializeField] private SpriteRenderer shockwaveSpriteRenderer;
        [SerializeField, Range(0.2f, 1.0f)] private float shockwaveSpriteRadiusRatio = 0.875f;
        [SerializeField] private float shockwaveRotateSpeed = 110f;
        [SerializeField] private ParticleSystem shockwaveVFX;
        [SerializeField] private ParticleSystem armorBlockVFX;
        [SerializeField] private SoundData telegraphSFX;
        [SerializeField] private SoundData shockwaveSFX;
        [SerializeField] private SoundData phase2RoarSFX;
        [SerializeField] private SoundData exposeSFX;
        [SerializeField] private SoundData armorBlockSFX;
        [SerializeField] private SoundData coreShatterSFX;

        private Transform playerTransform;
        private PlayerStats playerStats;
        private Color shockwaveSpriteBaseColor = Color.white;

        private bool isEncounterActive;
        private bool isArmored;
        private bool isTelegraphing;
        private float attackTimer;
        private float exposedTimer;
        private float nextContactDamageTime;
        private int phase2AttacksCompleted;
        private int hitsTakenThisExpose;

        private Coroutine shockwaveRoutine;
        private Coroutine fallbackTelegraphRoutine;

        public bool IsArmored => isArmored;
        public bool IsExposed => currentPhase == BossPhase.Vulnerable_Exposed;
        public ReflectionMirror[] ArenaMirrors => arenaMirrors;

        private void Reset()
        {
            maxHealth = 6;
            currentHealth = 6;
            hasShadowShield = false;
            areaID = "AREA_Wind";
            rewardAbilityID = PlayerAbilities.AbilityAirDash;
            currentPhase = BossPhase.Phase1_Shockwaves;
        }

        protected override void Awake()
        {
            maxHealth = Mathf.Max(1, maxHealth);
            hasShadowShield = false;
            base.Awake();

            if (coreAnimator == null) coreAnimator = GetComponentInChildren<Animator>();

            if (shockwaveSpriteRenderer != null)
            {
                shockwaveSpriteBaseColor = shockwaveSpriteRenderer.color;
            }

            HideShockwaveRing();
            SetArmorState(false);
            SetExposedVisualState(false);
            SyncAnimatorPhaseBools();
        }

        protected override void Start()
        {
            base.Start();
            if (isDead) return;

            ResolvePlayer();

            // Keep the arena vortex calm until Phase 2 begins
            if (bossVortex != null)
            {
                bossVortex.SetZoneEnabled(false);
            }
        }

        protected override void OnAlreadyDefeatedOnLoad()
        {
            if (bossVortex != null)
            {
                bossVortex.SetZoneEnabled(false);
            }

            if (arenaAmbientLight != null)
            {
                arenaAmbientLight.intensity = purifiedLightIntensity;
            }

            base.OnAlreadyDefeatedOnLoad();
        }

        private void OnDisable()
        {
            if (isEncounterActive && zoomCameraInArena)
            {
                CameraZoomController.Instance?.ZoomBossArena(false);
                isEncounterActive = false;
            }
        }

        private void Update()
        {
            if (isDead || isStunned) return;

            if (playerTransform == null)
            {
                ResolvePlayer();
                if (playerTransform == null) return;
            }

            if (!isEncounterActive)
            {
                if (arenaDetectRadius > 0f)
                {
                    float distToPlayer = Vector2.Distance(transform.position, playerTransform.position);
                    if (distToPlayer <= arenaDetectRadius)
                    {
                        StartEncounter();
                    }
                }
                return;
            }

            switch (currentPhase)
            {
                case BossPhase.Phase1_Shockwaves:
                    UpdatePhase1Shockwaves();
                    break;

                case BossPhase.Phase2_VortexStorm:
                    UpdatePhase2VortexStorm();
                    break;

                case BossPhase.Vulnerable_Exposed:
                    UpdateVulnerableExposed();
                    break;
            }
        }

        public override void TakeDamage(int amount)
        {
            if (isDead) return;

            if (!isEncounterActive)
            {
                StartEncounter();
            }

            if (isArmored)
            {
                AudioManager.Instance?.PlaySFX(armorBlockSFX, transform.position);
                if (armorBlockVFX != null) armorBlockVFX.Play();
                CameraFollow2D.Instance?.TriggerShake(0.10f, 0.10f);
                return;
            }

            CameraFollow2D.Instance?.TriggerShake(0.24f, 0.18f);
            base.TakeDamage(amount);

            if (isDead) return;

            if (currentPhase == BossPhase.Phase1_Shockwaves && currentHealth <= phase2HealthThreshold)
            {
                EnterPhase2VortexStorm();
                return;
            }

            if (currentPhase == BossPhase.Vulnerable_Exposed && maxHitsPerExpose > 0)
            {
                hitsTakenThisExpose++;
                if (hitsTakenThisExpose >= maxHitsPerExpose)
                {
                    ResumeVortexStorm();
                }
            }
        }

        /// <summary>
        /// Opens the Wind Core weakpoint for exposedDuration seconds (GDD / schema_design.md 2.7.3).
        /// </summary>
        public void ExposeCoreWeakpoint()
        {
            if (isDead) return;

            CancelActiveTelegraph();
            SetArmorState(false);
            SetExposedVisualState(true);

            exposedTimer = exposedDuration;
            hitsTakenThisExpose = 0;
            phase2AttacksCompleted = 0;

            SetPhase(BossPhase.Vulnerable_Exposed);
            SyncAnimatorPhaseBools();

            AudioManager.Instance?.PlaySFX(exposeSFX, transform.position);
            CameraFollow2D.Instance?.TriggerShake(0.18f, 0.16f);
        }

        /// <summary>
        /// Called by an Animation Event on the exact wave release frame of the Telegraph clip.
        /// </summary>
        public void TriggerShockwave()
        {
            if (isDead || isStunned) return;

            bool isPhase2 = currentPhase == BossPhase.Phase2_VortexStorm;
            float maxRadius = isPhase2 ? phase2ShockwaveMaxRadius : phase1ShockwaveMaxRadius;
            float expandSpeed = isPhase2 ? phase2ShockwaveSpeed : phase1ShockwaveSpeed;

            if (shockwaveRoutine != null)
            {
                StopCoroutine(shockwaveRoutine);
            }
            shockwaveRoutine = StartCoroutine(ExpandShockwaveRoutine(maxRadius, expandSpeed));

            if (isPhase2 && windProjectilePrefab != null && phase2ProjectileCount > 0)
            {
                SpawnRadialWindProjectiles();
            }
        }

        /// <summary>
        /// Called by an Animation Event on the final frame of the Telegraph clip to finish the attack cycle.
        /// </summary>
        public void EndTelegraph()
        {
            isTelegraphing = false;
            attackTimer = 0f;

            if (currentPhase == BossPhase.Phase2_VortexStorm)
            {
                phase2AttacksCompleted++;
            }
        }

        /// <summary>
        /// Called by an Animation Event on the crystal shatter frame of the Shatter clip.
        /// </summary>
        public void PlayShatterSFX()
        {
            AudioManager.Instance?.PlaySFX(coreShatterSFX, transform.position);
            CameraFollow2D.Instance?.TriggerShake(0.40f, 0.40f);
        }

        protected override void Die()
        {
            if (isDead) return;

            CancelActiveTelegraph();
            if (shockwaveRoutine != null)
            {
                StopCoroutine(shockwaveRoutine);
                shockwaveRoutine = null;
            }

            HideShockwaveRing();
            SetArmorState(false);
            SetExposedVisualState(false);

            if (bossVortex != null)
            {
                bossVortex.SetZoneEnabled(false);
            }

            if (zoomCameraInArena)
            {
                CameraZoomController.Instance?.ZoomBossArena(false);
            }
            isEncounterActive = false;

            bool detachedShatterStarted = PlayDetachedShatterAnimation();
            if (!playShatterSFXByAnimationEvent || !detachedShatterStarted)
            {
                AudioManager.Instance?.PlaySFX(coreShatterSFX, transform.position);
                CameraFollow2D.Instance?.TriggerShake(0.40f, 0.40f);
            }

            if (purificationWaveVFX != null)
            {
                purificationWaveVFX.transform.SetParent(null, true);
                purificationWaveVFX.Play();
            }

            if (arenaAmbientLight != null)
            {
                arenaAmbientLight.intensity = purifiedLightIntensity;
            }

            UnlockSecondaryAbility();

            if (!string.IsNullOrWhiteSpace(victoryNotificationText))
            {
                DialogueUI.Instance?.ShowNotification(victoryNotificationText);
            }

            linkedRoomController?.ClearRoom();

            // BossBase.Die() purifies areaID ("AREA_Wind"), unlocks rewardAbilityID ("Ability_AirDash"),
            // activates onDefeatTargets (SealGate_LVL03_AFTER_BOSS), fires OnBossDefeated, and triggers Autosave.
            base.Die();
        }

        private void StartEncounter()
        {
            isEncounterActive = true;
            attackTimer = phase1ShockwaveInterval * 0.5f;
            SetPhase(BossPhase.Phase1_Shockwaves);
            SyncAnimatorPhaseBools();

            if (zoomCameraInArena)
            {
                CameraZoomController.Instance?.ZoomBossArena(true);
            }

            Debug.Log($"[WindCoreBoss] Encounter started with {name} (HP: {currentHealth}/{maxHealth})!");
        }

        private void UpdatePhase1Shockwaves()
        {
            if (!isTelegraphing && shockwaveRoutine == null)
            {
                attackTimer += Time.deltaTime;
                if (attackTimer >= phase1ShockwaveInterval)
                {
                    StartTelegraph();
                }
            }
        }

        private void EnterPhase2VortexStorm()
        {
            CancelActiveTelegraph();
            phase2AttacksCompleted = 0;
            attackTimer = phase2ShockwaveInterval * 0.5f;

            SetArmorState(true);
            SetExposedVisualState(false);
            SetPhase(BossPhase.Phase2_VortexStorm);
            SyncAnimatorPhaseBools();

            if (bossVortex != null)
            {
                bossVortex.SetZoneEnabled(true);
            }

            AudioManager.Instance?.PlaySFX(phase2RoarSFX, transform.position);
            CameraFollow2D.Instance?.TriggerShake(0.30f, 0.25f);
        }

        private void UpdatePhase2VortexStorm()
        {
            if (isTelegraphing || shockwaveRoutine != null) return;

            if (phase2AttacksCompleted >= attacksBeforeExpose)
            {
                ExposeCoreWeakpoint();
                return;
            }

            attackTimer += Time.deltaTime;
            if (attackTimer >= phase2ShockwaveInterval)
            {
                StartTelegraph();
            }
        }

        private void UpdateVulnerableExposed()
        {
            exposedTimer -= Time.deltaTime;
            if (exposedTimer <= 0f)
            {
                ResumeVortexStorm();
            }
        }

        private void ResumeVortexStorm()
        {
            if (isDead) return;

            phase2AttacksCompleted = 0;
            attackTimer = phase2ShockwaveInterval * 0.4f;

            SetExposedVisualState(false);
            SetArmorState(true);
            SetPhase(BossPhase.Phase2_VortexStorm);
            SyncAnimatorPhaseBools();
        }

        private void StartTelegraph()
        {
            isTelegraphing = true;
            attackTimer = 0f;
            AudioManager.Instance?.PlaySFX(telegraphSFX, transform.position);

            if (HasAnimatorParameter(telegraphTriggerName, AnimatorControllerParameterType.Trigger))
            {
                coreAnimator.SetTrigger(telegraphTriggerName);
            }
            else
            {
                if (fallbackTelegraphRoutine != null) StopCoroutine(fallbackTelegraphRoutine);
                fallbackTelegraphRoutine = StartCoroutine(FallbackTelegraphRoutine());
            }
        }

        private IEnumerator FallbackTelegraphRoutine()
        {
            yield return new WaitForSeconds(fallbackTelegraphDelay);
            if (!isDead && !isStunned && currentPhase != BossPhase.Vulnerable_Exposed)
            {
                TriggerShockwave();
                EndTelegraph();
            }
            fallbackTelegraphRoutine = null;
        }

        private void CancelActiveTelegraph()
        {
            isTelegraphing = false;
            if (fallbackTelegraphRoutine != null)
            {
                StopCoroutine(fallbackTelegraphRoutine);
                fallbackTelegraphRoutine = null;
            }
            ResetAnimatorTriggerSafe(telegraphTriggerName);
        }

        private IEnumerator ExpandShockwaveRoutine(float maxRadius, float expandSpeed)
        {
            AudioManager.Instance?.PlaySFX(shockwaveSFX, transform.position);
            CameraFollow2D.Instance?.TriggerShake(0.18f, 0.14f);
            if (shockwaveVFX != null) shockwaveVFX.Play();

            float currentRadius = 0.6f;
            bool hasHitPlayerThisWave = false;

            if (shockwaveSpriteRenderer != null)
            {
                shockwaveSpriteRenderer.enabled = true;
            }

            while (currentRadius < maxRadius && !isDead)
            {
                currentRadius += expandSpeed * Time.deltaTime;
                UpdateShockwaveVisual(currentRadius, 1f - Mathf.Clamp01(currentRadius / maxRadius));

                if (!hasHitPlayerThisWave && playerTransform != null)
                {
                    float dist = Vector2.Distance(transform.position, playerTransform.position);
                    if (Mathf.Abs(dist - currentRadius) <= shockwaveBandThickness * 0.5f)
                    {
                        hasHitPlayerThisWave = true;
                        DamagePlayer(shockwaveDamage);
                    }
                }

                yield return null;
            }

            HideShockwaveRing();
            shockwaveRoutine = null;
        }

        private void SpawnRadialWindProjectiles()
        {
            float baseAngle = playerTransform != null
                ? Mathf.Atan2(playerTransform.position.y - transform.position.y, playerTransform.position.x - transform.position.x) * Mathf.Rad2Deg
                : 0f;

            float step = 360f / phase2ProjectileCount;
            for (int i = 0; i < phase2ProjectileCount; i++)
            {
                float rad = (baseAngle + i * step) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                GameObject proj = Instantiate(windProjectilePrefab, transform.position, Quaternion.identity);

                if (proj.TryGetComponent<EnemyProjectile>(out var ep))
                {
                    ep.Setup(dir, phase2ProjectileSpeed);
                }
                else if (proj.TryGetComponent<Rigidbody2D>(out var projRb))
                {
                    projRb.linearVelocity = dir * phase2ProjectileSpeed;
                }
            }
        }

        private void UnlockSecondaryAbility()
        {
            if (string.IsNullOrEmpty(secondaryRewardAbilityID)) return;

            PlayerAbilities playerAbilities = FindAnyObjectByType<PlayerAbilities>();
            if (playerAbilities != null)
            {
                playerAbilities.UnlockAbility(secondaryRewardAbilityID);
            }
            else if (SaveManager.Instance != null && SaveManager.Instance.CurrentData != null)
            {
                var unlocked = SaveManager.Instance.CurrentData.unlockedAbilityIDs;
                if (!unlocked.Contains(secondaryRewardAbilityID))
                {
                    unlocked.Add(secondaryRewardAbilityID);
                }
            }
        }

        private bool PlayDetachedShatterAnimation()
        {
            if (coreAnimator == null || coreAnimator.runtimeAnimatorController == null || shatterVisualDuration <= 0f)
            {
                return false;
            }

            if (!HasAnimatorParameter(shatterTriggerName, AnimatorControllerParameterType.Trigger) || coreAnimator.transform == transform)
            {
                return false;
            }

            if (coreAnimator.TryGetComponent<WindCoreBossAnimEvents>(out var animEvents))
            {
                animEvents.PrepareDetachedShatter(coreShatterSFX);
            }

            coreAnimator.transform.SetParent(null, true);
            coreAnimator.SetTrigger(shatterTriggerName);
            Destroy(coreAnimator.gameObject, shatterVisualDuration);
            return true;
        }

        private void SetArmorState(bool armored)
        {
            isArmored = armored;
            if (armorVisual != null)
            {
                armorVisual.SetActive(armored);
            }
        }

        private void SetExposedVisualState(bool exposed)
        {
            if (exposedCoreLight != null)
            {
                exposedCoreLight.enabled = exposed;
            }
        }

        private void SyncAnimatorPhaseBools()
        {
            bool inPhase2 = currentPhase == BossPhase.Phase2_VortexStorm || currentPhase == BossPhase.Vulnerable_Exposed;
            SetAnimatorBoolSafe(isPhase2BoolName, inPhase2);
            SetAnimatorBoolSafe(isArmoredBoolName, isArmored);
            SetAnimatorBoolSafe(isExposedBoolName, currentPhase == BossPhase.Vulnerable_Exposed);
        }

        private bool HasAnimatorParameter(string paramName, AnimatorControllerParameterType type)
        {
            if (coreAnimator == null || coreAnimator.runtimeAnimatorController == null || string.IsNullOrEmpty(paramName))
            {
                return false;
            }

            AnimatorControllerParameter[] parameters = coreAnimator.parameters;
            for (int i = 0; i < parameters.Length; i++)
            {
                if (parameters[i].name == paramName && parameters[i].type == type)
                {
                    return true;
                }
            }

            return false;
        }

        private void SetAnimatorBoolSafe(string paramName, bool value)
        {
            if (HasAnimatorParameter(paramName, AnimatorControllerParameterType.Bool))
            {
                coreAnimator.SetBool(paramName, value);
            }
        }

        private void ResetAnimatorTriggerSafe(string paramName)
        {
            if (HasAnimatorParameter(paramName, AnimatorControllerParameterType.Trigger))
            {
                coreAnimator.ResetTrigger(paramName);
            }
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            if (isDead || Time.time < nextContactDamageTime) return;
            if (collision.gameObject.CompareTag("Player"))
            {
                DamagePlayer(contactDamage);
                nextContactDamageTime = Time.time + contactDamageCooldown;
            }
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (isDead || Time.time < nextContactDamageTime) return;
            if (other.CompareTag("Player"))
            {
                DamagePlayer(contactDamage);
                nextContactDamageTime = Time.time + contactDamageCooldown;
            }
        }

        private void DamagePlayer(int amount)
        {
            if (playerStats == null && playerTransform != null)
            {
                playerStats = playerTransform.GetComponent<PlayerStats>();
            }

            playerStats?.TakeDamage(amount, transform.position);
        }

        private void UpdateShockwaveVisual(float radius, float alphaFactor)
        {
            if (shockwaveSpriteRenderer == null || shockwaveSpriteRenderer.sprite == null) return;

            float baseRadius = Mathf.Max(0.01f, shockwaveSpriteRenderer.sprite.bounds.extents.x * shockwaveSpriteRadiusRatio);
            float parentScale = Mathf.Max(0.01f, Mathf.Abs(transform.lossyScale.x));
            float localScale = radius / (baseRadius * parentScale);

            Transform ringTransform = shockwaveSpriteRenderer.transform;
            ringTransform.localScale = new Vector3(localScale, localScale, 1f);
            if (Mathf.Abs(shockwaveRotateSpeed) > 0.01f)
            {
                ringTransform.Rotate(0f, 0f, shockwaveRotateSpeed * Time.deltaTime);
            }

            Color c = shockwaveSpriteBaseColor;
            c.a *= Mathf.Clamp01(alphaFactor * 1.4f);
            shockwaveSpriteRenderer.color = c;
        }

        private void HideShockwaveRing()
        {
            if (shockwaveSpriteRenderer != null)
            {
                shockwaveSpriteRenderer.enabled = false;
            }
        }

        private void ResolvePlayer()
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                playerTransform = playerObj.transform;
                playerStats = playerObj.GetComponent<PlayerStats>();
            }
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.4f, 0.9f, 1f, 0.35f);
            Gizmos.DrawWireSphere(transform.position, arenaDetectRadius);

            Gizmos.color = new Color(0.55f, 0.95f, 0.85f, 0.55f);
            Gizmos.DrawWireSphere(transform.position, phase1ShockwaveMaxRadius);

            Gizmos.color = new Color(0.85f, 0.35f, 1f, 0.45f);
            Gizmos.DrawWireSphere(transform.position, phase2ShockwaveMaxRadius);
        }
#endif
    }
}
