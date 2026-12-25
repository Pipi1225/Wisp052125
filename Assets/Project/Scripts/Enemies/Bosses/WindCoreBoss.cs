using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering.Universal;
using CradleOfLight.Core;
using CradleOfLight.Core.Audio;
using CradleOfLight.Core.CameraSystem;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Enemies.Base;
using CradleOfLight.Player;
using CradleOfLight.UI;
using WindZone = CradleOfLight.Environment.Puzzles.WindZone;
using SealGate = CradleOfLight.Environment.Puzzles.SealGate;

namespace CradleOfLight.Enemies.Bosses
{
    /// <summary>
    /// Final Boss of the Wind Region in LVL-03 Room 4 (M06.05): Ancient Wind Core.
    /// Full Encounter Cycle:
    /// - Standby until the Player reaches the center of the Boss room -> plays repeatable Intro Cinematic:
    ///   camera zooms out to fit the full room, Boss rises slowly, emits a harmless Telegraph shockwave with screen shake,
    ///   invokes onBossTitleShow for the Boss Name UI, then unlocks control and starts Phase 1.
    /// - Phase 1 (6 hits required): Wind Shield deflects all LightProjectiles back. Boss alternates between launching
    ///   4-5 sky-falling shell shards (alpha 0 -> 255, 1 HP) and damaging shockwaves, while periodically summoning enemies.
    ///   Activating arena switches opens the overhead WindBossSkylight, shattering the Boss's shield (BrokenShield).
    /// - Phase 2 (4 hits required): Boss channels alternating Left/Right arena wind (Channeling) to push the Player toward
    ///   the center, unleashes faster shockwaves and larger/faster sky-shard barrages (6-7 shards).
    ///   Switches -> Skylight -> BrokenShield -> 4 hits finishes the fight.
    /// - Defeat: Plays Dead animation, purifies "AREA_Wind", unlocks Ability_AirDash & Ability_ZephyrResistance,
    ///   opens SealGate_LVL03_AFTER_BOSS, clears RoomController, and Autosaves.
    /// </summary>
    public class WindCoreBoss : BossBase
    {
        [Header("Arena Bounds & Repeatable Intro Trigger")]
        [Tooltip("BoxCollider2D covering the entire Boss room (used for full-room camera zoom and exit-reset detection).")]
        [SerializeField] private BoxCollider2D bossRoomBoundsCollider;
        [Tooltip("Entrance SealGate before the Boss room (e.g. GATE_LVL03_BOSS_DOOR). Starts locked by Room 3 puzzle, seals shut when Boss emerges, and reopens on Player death or Boss defeat.")]
        [SerializeField] private SealGate bossEntranceGate;
        [Tooltip("Optional Trigger Collider2D placed at the center of the Boss room to start the Intro Cinematic.")]
        [SerializeField] private Collider2D centerTriggerCollider;
        [Tooltip("Fallback center point & radius if centerTriggerCollider is not assigned.")]
        [SerializeField] private Transform arenaCenterPoint;
        [SerializeField, Min(0.5f)] private float centerDetectRadius = 4.5f;
        [SerializeField] private bool centerCameraOnBossRoom = true;
        [Tooltip("If true, leaving bossRoomBoundsCollider before defeating the Boss resets the fight so the intro cinematic plays again on re-entry.")]
        [SerializeField] private bool resetEncounterWhenPlayerLeavesRoom = true;
        [SerializeField, Min(0f)] private float roomExitResetMargin = 2.0f;

        [Header("Intro Cinematic Settings")]
        [Tooltip("How far below its hovering anchor the Boss starts hidden before rising during the intro.")]
        [SerializeField, Min(0f)] private float emergeOffsetY = 4.0f;
        [SerializeField, Min(0.2f)] private float emergeDuration = 1.8f;
        [SerializeField, Min(0f)] private float pauseBeforeIntroWave = 0.25f;
        [SerializeField, Min(0.2f)] private float bossTitleHoldDuration = 1.8f;
        [SerializeField, Min(0.05f)] private float cinematicShakeIntensity = 0.45f;
        [SerializeField, Min(0.05f)] private float cinematicShakeDuration = 0.55f;
        [Tooltip("Hook your Boss Name UI reveal here (e.g., CanvasGroup / Animator / SetActive).")]
        [SerializeField] private UnityEvent onBossIntroStarted;
        [SerializeField] private UnityEvent onBossTitleShow;
        [SerializeField] private UnityEvent onBossIntroFinished;

        [Header("Health, Shield & Skylight")]
        [Tooltip("Number of damaging hits required to finish Phase 1 (default = 6).")]
        [SerializeField, Min(1)] private int phase1HitsRequired = 6;
        [Tooltip("Number of damaging hits required to finish Phase 2 and defeat the Boss (default = 4).")]
        [SerializeField, Min(1)] private int phase2HitsRequired = 4;
        [SerializeField] private WindBossSkylight linkedSkylight;
        [SerializeField] private GameObject barrierVisual;
        [Tooltip("Duration (seconds) the Boss remains grounded and vulnerable after its shield is broken by the skylight.")]
        [SerializeField, Min(1f)] private float vulnerableDuration = 6.0f;
        [Tooltip("Optional max hits allowed per shield break before reforming shield (0 = unlimited during vulnerableDuration).")]
        [SerializeField, Min(0)] private int maxHitsPerShieldBreak = 3;
        [Tooltip("Downward gravity acceleration applied when the Boss's shield breaks and it falls to the arena floor.")]
        [SerializeField, Min(1f)] private float brokenShieldGravity = 25.0f;
        [SerializeField, Min(1f)] private float maxBrokenFallSpeed = 30.0f;
        [Tooltip("Layer mask used to detect the floor the Boss's Collider2D lands on after its shield breaks (auto-defaults to Ground).")]
        [SerializeField] private LayerMask groundLayerMask;
        [SerializeField, Min(0.2f)] private float reformRiseDuration = 0.85f;
        [SerializeField] private string secondaryRewardAbilityID = PlayerAbilities.AbilityZephyrResistance;
        [SerializeField] private string victoryNotificationText = "Wind Region Purified! Unlocked: Air Dash & Zephyr Resistance";

        [Header("Sky-Falling Shard Attack (Attack State)")]
        [SerializeField] private GameObject shardProjectilePrefab;
        [SerializeField] private Vector2Int phase1ShardCountRange = new Vector2Int(4, 5);
        [SerializeField] private Vector2Int phase2ShardCountRange = new Vector2Int(6, 7);
        [Tooltip("Height above the Player where the straight line of shards materializes (alpha 0 -> 255) before plunging down.")]
        [SerializeField, Min(1f)] private float shardSpawnHeightAbovePlayer = 6.5f;
        [Tooltip("Horizontal spacing between consecutive shards forming a straight line in the Player's movement direction.")]
        [SerializeField, Min(0.2f)] private float shardLineSpacing = 2.0f;
        [SerializeField, Min(0.05f)] private float phase1ShardStagger = 0.28f;
        [SerializeField, Min(0.05f)] private float phase2ShardStagger = 0.16f;
        [SerializeField, Min(0.05f)] private float phase1ShardFadeIn = 0.45f;
        [SerializeField, Min(0.05f)] private float phase2ShardFadeIn = 0.30f;
        [SerializeField, Min(1f)] private float phase1ShardFallSpeed = 13.0f;
        [SerializeField, Min(1f)] private float phase2ShardFallSpeed = 17.5f;

        [Header("Shockwave Attack (Telegraph State)")]
        [SerializeField, Min(0.5f)] private float phase1ActionInterval = 3.2f;
        [SerializeField, Min(0.5f)] private float phase2ActionInterval = 2.0f;
        [SerializeField, Min(1f)] private float phase1ShockwaveMaxRadius = 10.0f;
        [SerializeField, Min(1f)] private float phase1ShockwaveSpeed = 7.5f;
        [SerializeField, Min(1f)] private float phase2ShockwaveMaxRadius = 12.0f;
        [SerializeField, Min(1f)] private float phase2ShockwaveSpeed = 10.5f;
        [SerializeField, Min(0.1f)] private float shockwaveBandThickness = 0.55f;
        [SerializeField, Min(1)] private int shockwaveDamage = 1;
        [SerializeField, Min(1)] private int contactDamage = 1;
        [SerializeField, Min(0.1f)] private float contactDamageCooldown = 0.6f;

        [System.Serializable]
        public struct BossSummonSlot
        {
            [Tooltip("Fixed world Transform where this dedicated enemy spawns.")]
            public Transform spawnPoint;
            [Tooltip("Exact enemy Prefab spawned at this slot's Spawn Point.")]
            public GameObject enemyPrefab;
        }

        [Header("Phase 1 & 2 Enemy Summoning")]
        [Tooltip("Optional fixed Spawn Point -> Enemy Prefab pairs. When populated, each slot always spawns its assigned enemy type at its exact point.")]
        [SerializeField] private BossSummonSlot[] dedicatedSummonSlots;
        [Tooltip("If true, each dedicated slot only holds 1 alive enemy at a time so enemies never stack on the same spot.")]
        [SerializeField] private bool oneAliveEnemyPerSlot = true;
        [Tooltip("Fallback random enemy pool (used only when Dedicated Summon Slots is empty).")]
        [SerializeField] private GameObject[] summonEnemyPrefabs;
        [Tooltip("Fallback random spawn points (used only when Dedicated Summon Slots is empty).")]
        [SerializeField] private Transform[] summonSpawnPoints;
        [SerializeField, Min(1f)] private float summonInterval = 9.0f;
        [SerializeField, Min(1)] private int maxAliveSummonedEnemies = 3;
        [SerializeField] private bool allowSummonInPhase2 = false;
        [SerializeField] private ParticleSystem summonVFX;
        [SerializeField] private SoundData summonSFX;

        [Header("Phase 2 Wind Control (Channeling State)")]
        [Tooltip("Primary arena WindZone (e.g., WindZone_BossVortex) or Left-side WindZone pushing Player toward center.")]
        [SerializeField] private WindZone leftOrPrimaryWindZone;
        [Tooltip("Optional Right-side WindZone pushing Player toward center; Boss alternates left/right if both are assigned.")]
        [SerializeField] private WindZone rightSideWindZone;
        [Tooltip("Duration Boss plays Channeling animation while switching wind direction.")]
        [SerializeField, Min(0.2f)] private float windChannelDuration = 1.2f;
        [SerializeField, Min(1f)] private float windSwitchInterval = 6.0f;
        [Tooltip("Animator playback speed multiplier during Phase 2 for faster Telegraph & Attack charge-ups.")]
        [SerializeField, Min(1f)] private float phase2AnimatorSpeed = 1.3f;

        [Header("Animation")]
        [SerializeField] private Animator coreAnimator;
        [SerializeField] private string attackTriggerName = "Attack";
        [SerializeField] private string telegraphTriggerName = "Telegraph";
        [SerializeField] private string brokenShieldTriggerName = "BrokenShield";
        [SerializeField] private string deadTriggerName = "Dead";
        [SerializeField] private string isChannelingBoolName = "IsChanneling";
        [SerializeField] private string isBrokenShieldBoolName = "IsBrokenShield";
        [SerializeField, Min(0.1f)] private float fallbackActionDelay = 0.55f;
        [SerializeField] private bool keepDeadCorpseVisual = true;
        [SerializeField, Min(0f)] private float deadVisualDestroyDelay = 3.0f;
        [SerializeField] private bool playDeadSFXByAnimationEvent = false;

        [Header("Room Purification & Audio / VFX")]
        [SerializeField] private RoomController linkedRoomController;
        [SerializeField] private Light2D arenaAmbientLight;
        [SerializeField] private float purifiedLightIntensity = 1.0f;
        [SerializeField] private SpriteRenderer shockwaveSpriteRenderer;
        [SerializeField, Range(0.2f, 1.0f)] private float shockwaveSpriteRadiusRatio = 0.875f;
        [SerializeField] private float shockwaveRotateSpeed = 110f;
        [SerializeField] private ParticleSystem shockwaveVFX;
        [SerializeField] private ParticleSystem shieldDeflectVFX;
        [SerializeField] private ParticleSystem shieldBreakVFXOverride;
        [SerializeField] private ParticleSystem purificationWaveVFX;
        [Tooltip("Boss battle BGM started immediately when the Boss begins emerging in the intro cinematic (clear RoomController.roomBGM so it does not start early).")]
        [SerializeField] private SoundData bossBGM;
        [SerializeField, Min(0f)] private float bossBgmFadeDuration = 1.2f;
        [SerializeField] private bool restoreDefaultBgmOnReset = true;
        [SerializeField] private SoundData emergeSFX;
        [SerializeField] private SoundData attackLaunchSFX;
        [SerializeField] private SoundData telegraphSFX;
        [SerializeField] private SoundData shockwaveSFX;
        [SerializeField] private SoundData channelWindSFX;
        [SerializeField] private SoundData shieldDeflectSFX;
        [SerializeField] private SoundData shieldBreakSFX;
        [SerializeField] private SoundData phase2TransitionSFX;
        [SerializeField] private SoundData deadSFX;

        private static readonly FieldInfo EnemyPersistDefeatField =
            typeof(EnemyBase).GetField("persistDefeat", BindingFlags.Instance | BindingFlags.NonPublic);

        private readonly List<GameObject> summonedEnemies = new List<GameObject>();
        private readonly Dictionary<int, GameObject> activeSlotEnemies = new Dictionary<int, GameObject>();
        private readonly List<int> availableSlotIndices = new List<int>();
        private readonly List<GameObject> activeShardProjectiles = new List<GameObject>();

        private Transform summonStagingRoot;
        private int summonSerialCounter;
        private readonly RaycastHit2D[] groundCastHits = new RaycastHit2D[4];

        private Collider2D bossCollider;
        private ContactFilter2D groundContactFilter;
        private Transform playerTransform;
        private PlayerController playerController;
        private PlayerMovement playerMovement;
        private PlayerStats playerStats;
        private Vector3 hoverAnchorPos;
        private Color shockwaveSpriteBaseColor = Color.white;

        private bool isStandbyHidden = true;
        private bool isPlayingIntro;
        private bool isEncounterActive;
        private bool isShieldActive;
        private bool isBusyAction;
        private bool isCinematicShockwave;
        private bool didSealEntranceGate;
        private bool nextAttackIsShards = true;
        private bool isLeftWindActive = true;

        private float actionTimer;
        private float summonTimer;
        private float windSwitchTimer;
        private float vulnerableTimer;
        private float fallVelocityY;
        private bool isGroundedWhileBroken;
        private float nextContactDamageTime;
        private int phase1HitsTaken;
        private int hitsTakenThisBreak;

        private Coroutine introRoutine;
        private Coroutine shockwaveRoutine;
        private Coroutine shardBarrageRoutine;
        private Coroutine channelWindRoutine;
        private Coroutine reformRoutine;
        private Coroutine fallbackActionRoutine;

        public bool IsShieldActive => isShieldActive;
        public bool IsEncounterActive => isEncounterActive;

        private void Reset()
        {
            phase1HitsRequired = 6;
            phase2HitsRequired = 4;
            maxHealth = 10;
            currentHealth = 10;
            hasShadowShield = false;
            areaID = "AREA_Wind";
            rewardAbilityID = PlayerAbilities.AbilityAirDash;
            currentPhase = BossPhase.Phase1_Shockwaves;
        }

        protected override void Awake()
        {
            maxHealth = Mathf.Max(1, phase1HitsRequired + phase2HitsRequired);
            hasShadowShield = false;
            base.Awake();

            hoverAnchorPos = transform.position;
            bossCollider = GetComponent<Collider2D>();
            if (coreAnimator == null) coreAnimator = GetComponentInChildren<Animator>();
            if (groundLayerMask.value == 0) groundLayerMask = LayerMask.GetMask("Ground");
            groundContactFilter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = groundLayerMask,
                useTriggers = false
            };

            if (shockwaveSpriteRenderer != null)
            {
                shockwaveSpriteBaseColor = shockwaveSpriteRenderer.color;
            }

            HideShockwaveRing();
            DisableAllWindZones();
            SetShieldVisual(false);
            SetStandbyHiddenState();
        }

        protected override void Start()
        {
            base.Start();
            if (isDead) return;

            ResolvePlayer();
        }

        protected override void OnAlreadyDefeatedOnLoad()
        {
            DisableAllWindZones();
            linkedSkylight?.OpenPermanentlyAfterDefeat(instant: true);
            if (arenaAmbientLight != null)
            {
                arenaAmbientLight.intensity = purifiedLightIntensity;
            }
            base.OnAlreadyDefeatedOnLoad();
        }

        private void OnDisable()
        {
            UnsubscribePlayerDeath();

            if (isEncounterActive || isPlayingIntro)
            {
                CameraZoomController.Instance?.ExitBossRoomOverview();
                if (isPlayingIntro && playerController != null)
                {
                    playerController.SetControlEnabled(true);
                }
                isEncounterActive = false;
                isPlayingIntro = false;
            }
        }

        private void Update()
        {
            if (isDead) return;

            if (playerTransform == null)
            {
                ResolvePlayer();
                if (playerTransform == null) return;
            }

            if (isPlayingIntro) return;

            if (!isEncounterActive)
            {
                if (IsPlayerAtRoomCenter())
                {
                    StartIntroCinematic();
                }
                return;
            }

            if (resetEncounterWhenPlayerLeavesRoom && HasPlayerLeftBossRoom())
            {
                ResetEncounterToStandby();
                return;
            }

            if (currentPhase == BossPhase.Vulnerable_Exposed)
            {
                UpdateVulnerableState();
                return;
            }

            if (isBusyAction) return;

            // Periodic enemy summoning (Phase 1, and optionally Phase 2)
            if (currentPhase == BossPhase.Phase1_Shockwaves || allowSummonInPhase2)
            {
                UpdateEnemySummoning();
            }

            if (currentPhase == BossPhase.Phase2_VortexStorm)
            {
                UpdatePhase2WindSwitch();
                if (isBusyAction) return;
            }

            float interval = currentPhase == BossPhase.Phase2_VortexStorm ? phase2ActionInterval : phase1ActionInterval;
            actionTimer += Time.deltaTime;
            if (actionTimer >= interval)
            {
                ExecuteNextAttackAction();
            }
        }

        /// <summary>Called by LightProjectile to determine whether incoming shots should deflect back.</summary>
        public bool ShouldDeflectProjectile()
        {
            return !isDead && (isShieldActive || reformRoutine != null || isPlayingIntro || isStandbyHidden);
        }

        /// <summary>Feedback hook called by LightProjectile when deflected off the Wind Shield.</summary>
        public void OnProjectileDeflected(Vector2 hitPoint)
        {
            AudioManager.Instance?.PlaySFX(shieldDeflectSFX, hitPoint);
            if (shieldDeflectVFX != null)
            {
                shieldDeflectVFX.transform.position = hitPoint;
                shieldDeflectVFX.Play();
            }
            CameraFollow2D.Instance?.TriggerShake(0.10f, 0.10f);
        }

        /// <summary>Returns true if the overhead skylight can currently shatter this Boss's shield.</summary>
        public bool CanReceiveSkylightBreak()
        {
            return !isDead && isEncounterActive && !isPlayingIntro && isShieldActive && currentPhase != BossPhase.Vulnerable_Exposed;
        }

        /// <summary>
        /// Called by WindBossSkylight when switches open the overhead shutter and shine light onto the Boss.
        /// Breaks the Wind Shield, drops the Boss via BrokenShield animation, and opens the damage window.
        /// </summary>
        public void BreakShieldBySkylight()
        {
            if (!CanReceiveSkylightBreak()) return;

            CancelActiveCombatActions();
            DisableAllWindZones();

            isShieldActive = false;
            SetShieldVisual(false);
            SetAnimatorSpeed(1f);

            vulnerableTimer = vulnerableDuration;
            hitsTakenThisBreak = 0;
            fallVelocityY = 0f;
            isGroundedWhileBroken = false;

            SetPhase(BossPhase.Vulnerable_Exposed);
            SetAnimatorBoolSafe(isChannelingBoolName, false);
            SetAnimatorBoolSafe(isBrokenShieldBoolName, true);
            SetAnimatorTriggerSafe(brokenShieldTriggerName);

            AudioManager.Instance?.PlaySFX(shieldBreakSFX, transform.position);
            if (shieldBreakVFXOverride != null) shieldBreakVFXOverride.Play();
            else if (shieldBreakVFX != null) shieldBreakVFX.Play();

            CameraFollow2D.Instance?.TriggerShake(0.32f, 0.28f);
        }

        public override void TakeDamage(int amount)
        {
            if (isDead || isPlayingIntro || isStandbyHidden) return;

            if (isShieldActive || reformRoutine != null)
            {
                OnProjectileDeflected(transform.position);
                return;
            }

            // Count each hit as 1 damage toward the 6-hit (Phase 1) / 4-hit (Phase 2) requirement
            int hitDmg = Mathf.Max(1, amount);
            CameraFollow2D.Instance?.TriggerShake(0.24f, 0.18f);
            base.TakeDamage(hitDmg);

            if (isDead) return;

            hitsTakenThisBreak += hitDmg;

            // Check if Phase 1's 6 hits are complete -> immediately transition into Phase 2
            bool wasStillInPhase1Progress = phase1HitsTaken < phase1HitsRequired;
            if (wasStillInPhase1Progress)
            {
                phase1HitsTaken += hitDmg;
                if (phase1HitsTaken >= phase1HitsRequired)
                {
                    // Ensure exactly phase2HitsRequired HP remains for Phase 2
                    currentHealth = Mathf.Clamp(currentHealth, 1, phase2HitsRequired);
                    BeginReformAndTransition(toPhase2: true);
                    return;
                }
            }

            if (maxHitsPerShieldBreak > 0 && hitsTakenThisBreak >= maxHitsPerShieldBreak)
            {
                BeginReformAndTransition(toPhase2: phase1HitsTaken >= phase1HitsRequired);
            }
        }

        // =====================================================================
        // ANIMATION EVENT RECEIVERS (called by WindCoreBossAnimEvents)
        // =====================================================================

        /// <summary>Called by Animation Event on the launch frame of Attack.anim.</summary>
        public void TriggerShardAttack()
        {
            if (isDead || currentPhase == BossPhase.Vulnerable_Exposed) return;

            AudioManager.Instance?.PlaySFX(attackLaunchSFX, transform.position);
            CameraFollow2D.Instance?.TriggerShake(0.14f, 0.14f);

            if (shardBarrageRoutine != null) StopCoroutine(shardBarrageRoutine);
            shardBarrageRoutine = StartCoroutine(SpawnSkyShardBarrageRoutine());
        }

        /// <summary>Called by Animation Event on the release frame of Telegraph.anim.</summary>
        public void TriggerShockwave()
        {
            if (isDead) return;

            bool isPhase2 = currentPhase == BossPhase.Phase2_VortexStorm;
            float maxRadius = isPhase2 ? phase2ShockwaveMaxRadius : phase1ShockwaveMaxRadius;
            float speed = isPhase2 ? phase2ShockwaveSpeed : phase1ShockwaveSpeed;
            bool dealsDamage = !isCinematicShockwave;

            if (shockwaveRoutine != null) StopCoroutine(shockwaveRoutine);
            shockwaveRoutine = StartCoroutine(ExpandShockwaveRoutine(maxRadius, speed, dealsDamage));
        }

        /// <summary>Called by Animation Event near the end of Attack.anim or Telegraph.anim.</summary>
        public void EndAction()
        {
            isBusyAction = false;
            isCinematicShockwave = false;
            actionTimer = 0f;
        }

        /// <summary>Backward-compatible alias for EndAction().</summary>
        public void EndTelegraph() => EndAction();

        /// <summary>Called by Animation Event on Dead.anim if playDeadSFXByAnimationEvent is enabled.</summary>
        public void PlayShatterSFX()
        {
            AudioManager.Instance?.PlaySFX(deadSFX, transform.position);
            CameraFollow2D.Instance?.TriggerShake(0.40f, 0.40f);
        }

        // =====================================================================
        // INTRO CINEMATIC (Repeatable every time Player enters Boss Room)
        // =====================================================================

        private void StartIntroCinematic()
        {
            if (introRoutine != null) StopCoroutine(introRoutine);
            introRoutine = StartCoroutine(PlayIntroCinematicRoutine());
        }

        private IEnumerator PlayIntroCinematicRoutine()
        {
            isPlayingIntro = true;
            isStandbyHidden = false;
            SetBossVisualsVisible(true);
            SetShieldVisual(false);
            SetAnimatorSpeed(1f);

            // Lock player input only (keep physics simulated so gravity lands the Wisp naturally if mid-air)
            playerController?.SetControlEnabled(false, freezePhysics: false);
            GameManager.Instance?.ChangeState(GameState.Cutscene);
            CameraZoomController.Instance?.EnterBossRoomOverview(bossRoomBoundsCollider, centerCameraOnBossRoom);
            onBossIntroStarted?.Invoke();

            // 1. Boss rises slowly from beneath its hover anchor, seals entrance gate & starts Boss BGM
            CloseEntranceGate();
            Vector3 startPos = hoverAnchorPos + Vector3.down * emergeOffsetY;
            transform.position = startPos;
            if (bossBGM != null)
            {
                AudioManager.Instance?.PlayBGM(bossBGM, bossBgmFadeDuration);
            }
            AudioManager.Instance?.PlaySFX(emergeSFX, transform.position);

            float elapsed = 0f;
            float dur = Mathf.Max(0.1f, emergeDuration);
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float eased = 1f - Mathf.Pow(1f - t, 3f); // Smooth ease-out
                transform.position = Vector3.Lerp(startPos, hoverAnchorPos, eased);
                yield return null;
            }
            transform.position = hoverAnchorPos;

            if (pauseBeforeIntroWave > 0f)
            {
                yield return new WaitForSeconds(pauseBeforeIntroWave);
            }

            // 2. Harmless Telegraph shockwave + screen shake + Boss Name UI reveal
            isCinematicShockwave = true;
            isBusyAction = true;
            AudioManager.Instance?.PlaySFX(telegraphSFX, transform.position);
            CameraFollow2D.Instance?.TriggerShake(cinematicShakeIntensity, cinematicShakeDuration);
            onBossTitleShow?.Invoke();

            if (HasAnimatorParameter(telegraphTriggerName, AnimatorControllerParameterType.Trigger))
            {
                coreAnimator.SetTrigger(telegraphTriggerName);
            }
            else
            {
                TriggerShockwave();
                EndAction();
            }

            yield return new WaitForSeconds(bossTitleHoldDuration);

            // Ensure intro wave flag clears cleanly
            isCinematicShockwave = false;
            isBusyAction = false;

            // 3. Finish cinematic, restore player control, raise Wind Shield & begin Phase 1
            onBossIntroFinished?.Invoke();
            playerController?.SetControlEnabled(true);
            GameManager.Instance?.ChangeState(GameState.Gameplay);

            isPlayingIntro = false;
            isEncounterActive = true;
            phase1HitsTaken = 0;
            currentHealth = maxHealth;
            actionTimer = phase1ActionInterval * 0.5f;
            summonTimer = summonInterval * 0.4f;
            nextAttackIsShards = true;

            isShieldActive = true;
            SetShieldVisual(true);
            SetPhase(BossPhase.Phase1_Shockwaves);
            linkedSkylight?.CloseAndReset(false);
            introRoutine = null;
        }

        private void ResetEncounterToStandby()
        {
            CancelActiveCombatActions();
            DisableAllWindZones();
            CleanupSummonedEnemies();
            CleanupActiveShards();
            linkedSkylight?.CloseAndReset(false);

            isEncounterActive = false;
            isPlayingIntro = false;
            isShieldActive = false;
            fallVelocityY = 0f;
            isGroundedWhileBroken = false;
            phase1HitsTaken = 0;
            currentHealth = maxHealth;

            SetShieldVisual(false);
            SetAnimatorBoolSafe(isBrokenShieldBoolName, false);
            SetAnimatorBoolSafe(isChannelingBoolName, false);
            SetAnimatorSpeed(1f);
            SetPhase(BossPhase.Phase1_Shockwaves);
            SetStandbyHiddenState();
            ReopenEntranceGateIfSealed();

            CameraZoomController.Instance?.ExitBossRoomOverview();

            if (restoreDefaultBgmOnReset && bossBGM != null && AudioManager.Instance != null && AudioManager.Instance.DefaultBGM != null)
            {
                AudioManager.Instance.PlayBGM(AudioManager.Instance.DefaultBGM, bossBgmFadeDuration);
            }
        }

        // =====================================================================
        // COMBAT ACTIONS: SHARDS, SHOCKWAVE, ENEMY SUMMON, PHASE 2 WIND
        // =====================================================================

        private void ExecuteNextAttackAction()
        {
            isBusyAction = true;
            actionTimer = 0f;

            bool useShards = nextAttackIsShards && shardProjectilePrefab != null;
            nextAttackIsShards = !nextAttackIsShards;

            if (useShards)
            {
                if (HasAnimatorParameter(attackTriggerName, AnimatorControllerParameterType.Trigger))
                {
                    coreAnimator.SetTrigger(attackTriggerName);
                }
                else
                {
                    StartFallbackAction(isShardAttack: true);
                }
            }
            else
            {
                isCinematicShockwave = false;
                AudioManager.Instance?.PlaySFX(telegraphSFX, transform.position);
                if (HasAnimatorParameter(telegraphTriggerName, AnimatorControllerParameterType.Trigger))
                {
                    coreAnimator.SetTrigger(telegraphTriggerName);
                }
                else
                {
                    StartFallbackAction(isShardAttack: false);
                }
            }
        }

        private void StartFallbackAction(bool isShardAttack)
        {
            if (fallbackActionRoutine != null) StopCoroutine(fallbackActionRoutine);
            fallbackActionRoutine = StartCoroutine(FallbackActionRoutine(isShardAttack));
        }

        private IEnumerator FallbackActionRoutine(bool isShardAttack)
        {
            float delay = currentPhase == BossPhase.Phase2_VortexStorm
                ? fallbackActionDelay / Mathf.Max(1f, phase2AnimatorSpeed)
                : fallbackActionDelay;
            yield return new WaitForSeconds(delay);

            if (!isDead && currentPhase != BossPhase.Vulnerable_Exposed)
            {
                if (isShardAttack) TriggerShardAttack();
                else TriggerShockwave();
                EndAction();
            }
            fallbackActionRoutine = null;
        }

        private IEnumerator SpawnSkyShardBarrageRoutine()
        {
            if (shardProjectilePrefab == null) yield break;

            bool isPhase2 = currentPhase == BossPhase.Phase2_VortexStorm;
            Vector2Int range = isPhase2 ? phase2ShardCountRange : phase1ShardCountRange;
            int count = Random.Range(Mathf.Min(range.x, range.y), Mathf.Max(range.x, range.y) + 1);
            float stagger = isPhase2 ? phase2ShardStagger : phase1ShardStagger;
            float fadeIn = isPhase2 ? phase2ShardFadeIn : phase1ShardFadeIn;
            float fallSpeed = isPhase2 ? phase2ShardFallSpeed : phase1ShardFallSpeed;

            // Anchor the straight line at Player's X and sweep along the Player's movement direction
            Vector3 origin = playerTransform != null ? playerTransform.position : hoverAnchorPos;
            float dirX = ResolvePlayerMoveDirectionX();

            if (bossRoomBoundsCollider != null)
            {
                Bounds b = bossRoomBoundsCollider.bounds;
                float minX = b.min.x + 1.0f;
                float maxX = b.max.x - 1.0f;

                // If the very next shard would exit the Boss room wall, sweep inward instead
                float secondX = origin.x + dirX * shardLineSpacing;
                if (secondX < minX || secondX > maxX)
                {
                    dirX = -dirX;
                }
            }

            for (int i = 0; i < count; i++)
            {
                if (isDead || currentPhase == BossPhase.Vulnerable_Exposed) yield break;

                float spawnX = origin.x + dirX * (i * shardLineSpacing);
                float currentPlayerY = playerTransform != null ? playerTransform.position.y : origin.y;
                float spawnY = currentPlayerY + shardSpawnHeightAbovePlayer;

                if (bossRoomBoundsCollider != null)
                {
                    Bounds b = bossRoomBoundsCollider.bounds;
                    if (spawnX < b.min.x + 1.0f || spawnX > b.max.x - 1.0f)
                    {
                        break;
                    }
                    spawnY = Mathf.Min(spawnY, b.max.y - 0.8f);
                }

                GameObject shardObj = Instantiate(shardProjectilePrefab, new Vector3(spawnX, spawnY, 0f), Quaternion.identity);
                activeShardProjectiles.Add(shardObj);

                if (shardObj.TryGetComponent<WindCoreShardProjectile>(out var shard))
                {
                    shard.Configure(fadeIn, fallSpeed);
                }

                if (i < count - 1)
                {
                    yield return new WaitForSeconds(stagger);
                }
            }

            shardBarrageRoutine = null;
        }

        private float ResolvePlayerMoveDirectionX()
        {
            if (playerController != null && playerController.Rb != null)
            {
                float vx = playerController.Rb.linearVelocity.x;
                if (Mathf.Abs(vx) > 0.15f)
                {
                    return Mathf.Sign(vx);
                }
            }

            if (playerMovement != null && playerMovement.FacingDirection != 0)
            {
                return Mathf.Sign(playerMovement.FacingDirection);
            }

            if (playerTransform != null)
            {
                return playerTransform.position.x >= transform.position.x ? 1f : -1f;
            }

            return 1f;
        }

        private IEnumerator ExpandShockwaveRoutine(float maxRadius, float expandSpeed, bool dealsDamage)
        {
            AudioManager.Instance?.PlaySFX(shockwaveSFX, transform.position);
            CameraFollow2D.Instance?.TriggerShake(dealsDamage ? 0.22f : cinematicShakeIntensity, dealsDamage ? 0.18f : cinematicShakeDuration);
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

                if (dealsDamage && !hasHitPlayerThisWave && playerTransform != null)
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

        private void UpdateEnemySummoning()
        {
            bool hasDedicatedSlots = dedicatedSummonSlots != null && dedicatedSummonSlots.Length > 0;
            if (!hasDedicatedSlots && (summonEnemyPrefabs == null || summonEnemyPrefabs.Length == 0)) return;

            summonedEnemies.RemoveAll(e => e == null || !e.activeInHierarchy);
            if (summonedEnemies.Count >= maxAliveSummonedEnemies) return;

            summonTimer += Time.deltaTime;
            if (summonTimer < summonInterval) return;

            GameObject prefab = null;
            Vector3 spawnPos = hoverAnchorPos;
            int chosenSlotIndex = -1;

            if (hasDedicatedSlots)
            {
                availableSlotIndices.Clear();
                for (int i = 0; i < dedicatedSummonSlots.Length; i++)
                {
                    if (dedicatedSummonSlots[i].enemyPrefab == null) continue;

                    if (oneAliveEnemyPerSlot &&
                        activeSlotEnemies.TryGetValue(i, out GameObject existingEnemy) &&
                        existingEnemy != null &&
                        existingEnemy.activeInHierarchy)
                    {
                        continue;
                    }

                    availableSlotIndices.Add(i);
                }

                if (availableSlotIndices.Count == 0) return;

                chosenSlotIndex = availableSlotIndices[Random.Range(0, availableSlotIndices.Count)];
                BossSummonSlot slot = dedicatedSummonSlots[chosenSlotIndex];
                prefab = slot.enemyPrefab;
                if (slot.spawnPoint != null) spawnPos = slot.spawnPoint.position;
            }
            else
            {
                prefab = summonEnemyPrefabs[Random.Range(0, summonEnemyPrefabs.Length)];
                if (summonSpawnPoints != null && summonSpawnPoints.Length > 0)
                {
                    Transform pt = summonSpawnPoints[Random.Range(0, summonSpawnPoints.Length)];
                    if (pt != null) spawnPos = pt.position;
                }
            }

            if (prefab == null) return;

            summonTimer = 0f;
            GameObject spawned = InstantiateNonPersistentSummon(prefab, spawnPos);
            summonedEnemies.Add(spawned);
            if (chosenSlotIndex >= 0)
            {
                activeSlotEnemies[chosenSlotIndex] = spawned;
            }

            if (summonVFX != null)
            {
                summonVFX.transform.position = spawnPos;
                summonVFX.Play();
            }
            AudioManager.Instance?.PlaySFX(summonSFX, spawnPos);
        }

        /// <summary>
        /// Instantiates a Boss-summoned enemy under a temporarily inactive staging root so persistDefeat is disabled
        /// BEFORE EnemyBase.Awake() runs. Prevents repeated summons at the same fixed spawn point from being
        /// auto-deactivated by WorldState.IsEnemyDefeated() and avoids polluting the Save file with summon IDs.
        /// </summary>
        private GameObject InstantiateNonPersistentSummon(GameObject prefab, Vector3 spawnPos)
        {
            if (summonStagingRoot == null)
            {
                GameObject stagingObj = new GameObject("_SummonStaging");
                stagingObj.SetActive(false);
                stagingObj.transform.SetParent(transform, false);
                summonStagingRoot = stagingObj.transform;
            }

            GameObject spawned = Instantiate(prefab, spawnPos, Quaternion.identity, summonStagingRoot);
            spawned.name = $"{prefab.name}_Summon_{++summonSerialCounter}";

            if (EnemyPersistDefeatField != null)
            {
                EnemyBase[] enemyBases = spawned.GetComponentsInChildren<EnemyBase>(includeInactive: true);
                for (int i = 0; i < enemyBases.Length; i++)
                {
                    EnemyPersistDefeatField.SetValue(enemyBases[i], false);
                }
            }

            // Detach to active scene root -> triggers Awake() now with persistDefeat = false
            spawned.transform.SetParent(null, true);
            return spawned;
        }

        private void UpdatePhase2WindSwitch()
        {
            windSwitchTimer += Time.deltaTime;
            if (windSwitchTimer >= windSwitchInterval)
            {
                windSwitchTimer = 0f;
                if (channelWindRoutine != null) StopCoroutine(channelWindRoutine);
                channelWindRoutine = StartCoroutine(ChannelWindSwitchRoutine());
            }
        }

        private IEnumerator ChannelWindSwitchRoutine()
        {
            isBusyAction = true;
            SetAnimatorBoolSafe(isChannelingBoolName, true);
            AudioManager.Instance?.PlaySFX(channelWindSFX, transform.position);
            CameraFollow2D.Instance?.TriggerShake(0.16f, 0.25f);

            yield return new WaitForSeconds(windChannelDuration);

            if (!isDead && currentPhase == BossPhase.Phase2_VortexStorm)
            {
                isLeftWindActive = !isLeftWindActive;
                ApplyPhase2WindZones();
            }

            SetAnimatorBoolSafe(isChannelingBoolName, false);
            isBusyAction = false;
            actionTimer = 0f;
            channelWindRoutine = null;
        }

        private void ApplyPhase2WindZones()
        {
            if (leftOrPrimaryWindZone != null && rightSideWindZone != null)
            {
                leftOrPrimaryWindZone.SetZoneEnabled(isLeftWindActive);
                rightSideWindZone.SetZoneEnabled(!isLeftWindActive);
            }
            else if (leftOrPrimaryWindZone != null)
            {
                leftOrPrimaryWindZone.SetZoneEnabled(true);
            }
            else if (rightSideWindZone != null)
            {
                rightSideWindZone.SetZoneEnabled(true);
            }
        }

        private void DisableAllWindZones()
        {
            if (leftOrPrimaryWindZone != null) leftOrPrimaryWindZone.SetZoneEnabled(false);
            if (rightSideWindZone != null) rightSideWindZone.SetZoneEnabled(false);
        }

        // =====================================================================
        // VULNERABLE WINDOW & PHASE TRANSITION
        // =====================================================================

        private void UpdateVulnerableState()
        {
            if (reformRoutine != null) return;

            UpdateBrokenShieldGravityFall();

            vulnerableTimer -= Time.deltaTime;
            if (vulnerableTimer <= 0f)
            {
                BeginReformAndTransition(toPhase2: phase1HitsTaken >= phase1HitsRequired);
            }
        }

        private void UpdateBrokenShieldGravityFall()
        {
            if (isGroundedWhileBroken) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            fallVelocityY = Mathf.Max(fallVelocityY - brokenShieldGravity * dt, -maxBrokenFallSpeed);
            float stepDown = -fallVelocityY * dt;
            if (stepDown <= 0f) return;

            if (bossCollider == null) bossCollider = GetComponent<Collider2D>();
            if (bossCollider != null)
            {
                groundContactFilter.layerMask = groundLayerMask;
                int hitCount = bossCollider.Cast(Vector2.down, groundContactFilter, groundCastHits, stepDown);
                if (hitCount > 0)
                {
                    float minDist = groundCastHits[0].distance;
                    for (int i = 1; i < hitCount; i++)
                    {
                        if (groundCastHits[i].distance < minDist)
                        {
                            minDist = groundCastHits[i].distance;
                        }
                    }

                    transform.position = new Vector3(transform.position.x, transform.position.y - Mathf.Max(0f, minDist), transform.position.z);
                    fallVelocityY = 0f;
                    isGroundedWhileBroken = true;
                    CameraFollow2D.Instance?.TriggerShake(0.28f, 0.22f);
                    return;
                }
            }

            float nextY = transform.position.y - stepDown;
            if (bossRoomBoundsCollider != null)
            {
                float colliderBottomOffset = bossCollider != null
                    ? Mathf.Max(0f, transform.position.y - bossCollider.bounds.min.y)
                    : 0.5f;
                float floorClampY = bossRoomBoundsCollider.bounds.min.y + colliderBottomOffset;
                if (nextY <= floorClampY)
                {
                    transform.position = new Vector3(transform.position.x, floorClampY, transform.position.z);
                    fallVelocityY = 0f;
                    isGroundedWhileBroken = true;
                    CameraFollow2D.Instance?.TriggerShake(0.28f, 0.22f);
                    return;
                }
            }

            transform.position = new Vector3(transform.position.x, nextY, transform.position.z);
        }

        private void BeginReformAndTransition(bool toPhase2)
        {
            if (isDead || reformRoutine != null) return;
            fallVelocityY = 0f;
            isGroundedWhileBroken = false;
            reformRoutine = StartCoroutine(ReformShieldRoutine(toPhase2));
        }

        private IEnumerator ReformShieldRoutine(bool toPhase2)
        {
            isBusyAction = true;
            SetAnimatorBoolSafe(isBrokenShieldBoolName, false);
            linkedSkylight?.CloseAndReset(true);

            // Smoothly levitate back up to hoverAnchorPos with ease-in-out
            Vector3 startPos = transform.position;
            float elapsed = 0f;
            float dur = Mathf.Max(0.1f, reformRiseDuration);
            while (elapsed < dur && !isDead)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float smooth = t * t * (3f - 2f * t);
                transform.position = Vector3.Lerp(startPos, hoverAnchorPos, smooth);
                yield return null;
            }
            transform.position = hoverAnchorPos;

            if (isDead) yield break;

            isShieldActive = true;
            SetShieldVisual(true);
            actionTimer = 0f;

            if (toPhase2)
            {
                bool enteringPhase2FirstTime = currentPhase != BossPhase.Phase2_VortexStorm;
                SetPhase(BossPhase.Phase2_VortexStorm);
                SetAnimatorSpeed(phase2AnimatorSpeed);
                windSwitchTimer = 0f;

                if (enteringPhase2FirstTime)
                {
                    AudioManager.Instance?.PlaySFX(phase2TransitionSFX, transform.position);
                    CameraFollow2D.Instance?.TriggerShake(0.30f, 0.30f);
                }

                // Channel wind immediately upon entering/resuming Phase 2
                channelWindRoutine = StartCoroutine(ChannelWindSwitchRoutine());
            }
            else
            {
                SetPhase(BossPhase.Phase1_Shockwaves);
                SetAnimatorSpeed(1f);
                isBusyAction = false;
            }

            reformRoutine = null;
        }

        // =====================================================================
        // DEATH & LEVEL PURIFICATION
        // =====================================================================

        protected override void Die()
        {
            if (isDead) return;

            CancelActiveCombatActions();
            DisableAllWindZones();
            CleanupSummonedEnemies();
            CleanupActiveShards();
            HideShockwaveRing();
            SetShieldVisual(false);
            linkedSkylight?.OpenPermanentlyAfterDefeat(instant: false);
            ReopenEntranceGateIfSealed();

            SetAnimatorSpeed(1f);
            isEncounterActive = false;
            isPlayingIntro = false;

            CameraZoomController.Instance?.ExitBossRoomOverview();

            bool detachedDeadStarted = PlayDetachedDeadAnimation();
            if (!playDeadSFXByAnimationEvent || !detachedDeadStarted)
            {
                AudioManager.Instance?.PlaySFX(deadSFX, transform.position);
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

            // BossBase.Die() marks areaID ("AREA_Wind") purified (completing the level), unlocks Ability_AirDash,
            // activates SealGate_LVL03_AFTER_BOSS, fires OnBossDefeated, and triggers Autosave.
            base.Die();
        }

        private bool PlayDetachedDeadAnimation()
        {
            if (coreAnimator == null || coreAnimator.runtimeAnimatorController == null) return false;
            if (!HasAnimatorParameter(deadTriggerName, AnimatorControllerParameterType.Trigger) || coreAnimator.transform == transform)
            {
                return false;
            }

            if (coreAnimator.TryGetComponent<WindCoreBossAnimEvents>(out var animEvents))
            {
                animEvents.PrepareDetachedShatter(deadSFX);
            }

            coreAnimator.transform.SetParent(null, true);
            coreAnimator.SetTrigger(deadTriggerName);

            if (!keepDeadCorpseVisual && deadVisualDestroyDelay > 0f)
            {
                Destroy(coreAnimator.gameObject, deadVisualDestroyDelay);
            }

            return true;
        }

        // =====================================================================
        // INTERNAL HELPERS
        // =====================================================================

        private void CancelActiveCombatActions()
        {
            isBusyAction = false;
            isCinematicShockwave = false;

            if (shockwaveRoutine != null) { StopCoroutine(shockwaveRoutine); shockwaveRoutine = null; }
            if (shardBarrageRoutine != null) { StopCoroutine(shardBarrageRoutine); shardBarrageRoutine = null; }
            if (channelWindRoutine != null) { StopCoroutine(channelWindRoutine); channelWindRoutine = null; }
            if (reformRoutine != null) { StopCoroutine(reformRoutine); reformRoutine = null; }
            if (fallbackActionRoutine != null) { StopCoroutine(fallbackActionRoutine); fallbackActionRoutine = null; }

            HideShockwaveRing();
            ResetAnimatorTriggerSafe(attackTriggerName);
            ResetAnimatorTriggerSafe(telegraphTriggerName);
            SetAnimatorBoolSafe(isChannelingBoolName, false);
        }

        private void CleanupSummonedEnemies()
        {
            for (int i = 0; i < summonedEnemies.Count; i++)
            {
                if (summonedEnemies[i] != null) Destroy(summonedEnemies[i]);
            }
            summonedEnemies.Clear();
            activeSlotEnemies.Clear();
        }

        private void CleanupActiveShards()
        {
            for (int i = 0; i < activeShardProjectiles.Count; i++)
            {
                if (activeShardProjectiles[i] != null) Destroy(activeShardProjectiles[i]);
            }
            activeShardProjectiles.Clear();
        }

        private bool IsPlayerAtRoomCenter()
        {
            if (playerTransform == null) return false;

            if (centerTriggerCollider != null)
            {
                return centerTriggerCollider.bounds.Contains(playerTransform.position);
            }

            Vector3 center = arenaCenterPoint != null ? arenaCenterPoint.position : hoverAnchorPos;
            return Vector2.Distance(center, playerTransform.position) <= centerDetectRadius;
        }

        private bool HasPlayerLeftBossRoom()
        {
            if (bossRoomBoundsCollider == null || playerTransform == null) return false;

            Bounds b = bossRoomBoundsCollider.bounds;
            Vector3 p = playerTransform.position;
            return p.x < b.min.x - roomExitResetMargin ||
                   p.x > b.max.x + roomExitResetMargin ||
                   p.y < b.min.y - roomExitResetMargin ||
                   p.y > b.max.y + roomExitResetMargin;
        }

        private void SetStandbyHiddenState()
        {
            isStandbyHidden = true;
            transform.position = hoverAnchorPos + Vector3.down * emergeOffsetY;
            SetBossVisualsVisible(false);
        }

        private void SetBossVisualsVisible(bool visible)
        {
            if (coreAnimator != null && coreAnimator.transform != transform)
            {
                coreAnimator.gameObject.SetActive(visible);
            }
            else if (bodyRenderer != null)
            {
                bodyRenderer.enabled = visible;
            }
        }

        private void SetShieldVisual(bool active)
        {
            if (barrierVisual != null)
            {
                barrierVisual.SetActive(active);
            }
        }

        private void SetAnimatorSpeed(float speed)
        {
            if (coreAnimator != null)
            {
                coreAnimator.speed = Mathf.Max(0.1f, speed);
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

        private void SetAnimatorTriggerSafe(string paramName)
        {
            if (HasAnimatorParameter(paramName, AnimatorControllerParameterType.Trigger))
            {
                coreAnimator.SetTrigger(paramName);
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
            if (isDead || isPlayingIntro || isStandbyHidden || Time.time < nextContactDamageTime) return;
            if (collision.gameObject.CompareTag("Player"))
            {
                DamagePlayer(contactDamage);
                nextContactDamageTime = Time.time + contactDamageCooldown;
            }
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (isDead || isPlayingIntro || isStandbyHidden || Time.time < nextContactDamageTime) return;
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
                playerController = playerObj.GetComponent<PlayerController>();
                playerMovement = playerObj.GetComponent<PlayerMovement>();

                PlayerStats resolvedStats = playerObj.GetComponent<PlayerStats>();
                if (resolvedStats != playerStats)
                {
                    UnsubscribePlayerDeath();
                    playerStats = resolvedStats;
                    if (playerStats != null)
                    {
                        playerStats.OnPlayerDied += HandlePlayerDied;
                    }
                }
            }
        }

        private void UnsubscribePlayerDeath()
        {
            if (playerStats != null)
            {
                playerStats.OnPlayerDied -= HandlePlayerDied;
            }
        }

        private void HandlePlayerDied()
        {
            if (isDead) return;

            if (introRoutine != null)
            {
                StopCoroutine(introRoutine);
                introRoutine = null;
            }

            if (isPlayingIntro)
            {
                playerController?.SetControlEnabled(true);
                GameManager.Instance?.ChangeState(GameState.Gameplay);
            }

            if (isEncounterActive || isPlayingIntro || didSealEntranceGate)
            {
                ResetEncounterToStandby();
            }
        }

        private void CloseEntranceGate()
        {
            if (bossEntranceGate == null) return;

            didSealEntranceGate = true;
            // Invoke SealGate.CloseGate directly so puzzle gates with a saved GateID (e.g. GATE_LVL03_BOSS_DOOR)
            // temporarily seal shut for the Boss fight without erasing their unlocked Save state.
            bossEntranceGate.SendMessage("CloseGate", SendMessageOptions.DontRequireReceiver);
        }

        private void ReopenEntranceGateIfSealed()
        {
            if (bossEntranceGate == null || !didSealEntranceGate) return;

            didSealEntranceGate = false;
            bossEntranceGate.OpenGate(instant: false);
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Vector3 center = arenaCenterPoint != null ? arenaCenterPoint.position : transform.position;
            Gizmos.color = new Color(0.35f, 0.95f, 1f, 0.4f);
            Gizmos.DrawWireSphere(center, centerDetectRadius);

            Gizmos.color = new Color(0.55f, 0.95f, 0.85f, 0.45f);
            Gizmos.DrawWireSphere(transform.position, phase1ShockwaveMaxRadius);

            Gizmos.color = new Color(0.85f, 0.35f, 1f, 0.4f);
            Gizmos.DrawWireSphere(transform.position, phase2ShockwaveMaxRadius);
        }
#endif
    }
}
