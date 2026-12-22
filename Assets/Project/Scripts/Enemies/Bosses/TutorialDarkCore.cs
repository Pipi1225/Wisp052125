using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using CradleOfLight.Core;
using CradleOfLight.Core.Audio;
using CradleOfLight.Core.CameraSystem;
using CradleOfLight.Enemies.Base;
using CradleOfLight.Player;

namespace CradleOfLight.Enemies.Bosses
{
    /// <summary>
    /// Tutorial Boss in LVL-01 Room 5 (M06.04): Dark Core (3 HP).
    /// Driven purely by Animation Events:
    /// - Telegraph.anim calls TriggerShockwave() on the wave release frame and EndTelegraph() on the final frame.
    /// - Shatter.anim calls PlayShatterSFX() on the crystal explosion frame (or plays immediately in Die() if the flag is disabled).
    /// </summary>
    public class TutorialDarkCore : BossBase
    {
        [Header("Arena & Activation")]
        [SerializeField, Min(0f)] private float arenaDetectRadius = 10.0f;
        [SerializeField] private bool zoomCameraInArena = true;

        [Header("Shockwave Attack (3.0s Cycle)")]
        [SerializeField, Min(0.5f)] private float shockwaveInterval = 3.0f;
        [SerializeField, Min(1f)] private float shockwaveMaxRadius = 6.5f;
        [SerializeField, Min(1f)] private float shockwaveExpandSpeed = 7.0f;
        [SerializeField, Min(0.1f)] private float shockwaveBandThickness = 0.5f;
        [SerializeField, Min(1)] private int shockwaveDamage = 1;
        [SerializeField, Min(1)] private int contactDamage = 1;

        [Header("Animation")]
        [SerializeField] private Animator coreAnimator;
        [SerializeField] private string telegraphTriggerName = "Telegraph";
        [SerializeField] private string shatterTriggerName = "Shatter";
        [SerializeField, Min(0f)] private float shatterVisualDuration = 1.0f;
        [SerializeField] private bool playShatterSFXByAnimationEvent = true;

        [Header("Room Purification (On Boss Defeat)")]
        [SerializeField] private RoomController linkedRoomController;
        [SerializeField] private Light2D arenaAmbientLight;
        [SerializeField] private float purifiedLightIntensity = 1.0f;

        [Header("Visuals, VFX & Audio")]
        [Tooltip("Pixel Art shockwave ring SpriteRenderer (DarkCore_ShockwaveRing).")]
        [SerializeField] private SpriteRenderer shockwaveSpriteRenderer;
        [Tooltip("Ratio of main wave ring radius to half the Sprite width (DarkCore_ShockwaveRing = 84/96 ~ 0.875).")]
        [SerializeField, Range(0.2f, 1.0f)] private float shockwaveSpriteRadiusRatio = 0.875f;
        [SerializeField] private float shockwaveRotateSpeed = 90f;
        [SerializeField] private ParticleSystem shockwaveVFX;
        [SerializeField] private SoundData telegraphSFX;
        [SerializeField] private SoundData shockwaveSFX;
        [SerializeField] private SoundData coreShatterSFX;

        private Transform playerTransform;
        private PlayerStats playerStats;
        private Color shockwaveSpriteBaseColor = Color.white;

        private bool isEncounterActive;
        private bool isTelegraphing;
        private float shockwaveTimer;
        private Coroutine shockwaveRoutine;

        private void Reset()
        {
            maxHealth = 3;
            currentHealth = 3;
            hasShadowShield = false;
            areaID = "AREA_Tutorial";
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
        }

        protected override void Start()
        {
            base.Start();
            if (isDead) return;
            ResolvePlayer();
        }

        protected override void OnAlreadyDefeatedOnLoad()
        {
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

            // Count Idle rest time after EndTelegraph() has been called and the previous wave has finished expanding
            if (!isTelegraphing && shockwaveRoutine == null)
            {
                shockwaveTimer += Time.deltaTime;
                if (shockwaveTimer >= shockwaveInterval)
                {
                    StartTelegraph();
                }
            }
        }

        public override void TakeDamage(int amount)
        {
            if (isDead) return;

            if (!isEncounterActive)
            {
                StartEncounter();
            }

            CameraFollow2D.Instance?.TriggerShake(0.22f, 0.16f);
            base.TakeDamage(amount);
        }

        /// <summary>
        /// Called by an Animation Event on the exact wave release frame of the Telegraph clip.
        /// </summary>
        public void TriggerShockwave()
        {
            if (isDead || isStunned) return;

            if (shockwaveRoutine != null)
            {
                StopCoroutine(shockwaveRoutine);
            }
            shockwaveRoutine = StartCoroutine(ExpandShockwaveRoutine());
        }

        /// <summary>
        /// Called by an Animation Event on the final frame of the Telegraph clip to signal returning to Idle and starting the rest cycle.
        /// </summary>
        public void EndTelegraph()
        {
            isTelegraphing = false;
            shockwaveTimer = 0f;
        }

        /// <summary>
        /// Called by an Animation Event on the crystal shatter frame of the Shatter clip (if Animator is on the same object).
        /// </summary>
        public void PlayShatterSFX()
        {
            AudioManager.Instance?.PlaySFX(coreShatterSFX, transform.position);
            CameraFollow2D.Instance?.TriggerShake(0.35f, 0.35f);
        }

        protected override void Die()
        {
            if (isDead) return;

            isTelegraphing = false;
            if (shockwaveRoutine != null)
            {
                StopCoroutine(shockwaveRoutine);
                shockwaveRoutine = null;
            }

            HideShockwaveRing();

            if (zoomCameraInArena)
            {
                CameraZoomController.Instance?.ZoomBossArena(false);
            }

            isEncounterActive = false;

            bool detachedShatterStarted = PlayDetachedShatterAnimation();

            // If not using Animation Event or Visuals could not be detached -> play shatter SFX immediately
            if (!playShatterSFXByAnimationEvent || !detachedShatterStarted)
            {
                AudioManager.Instance?.PlaySFX(coreShatterSFX, transform.position);
                CameraFollow2D.Instance?.TriggerShake(0.35f, 0.35f);
            }

            if (arenaAmbientLight != null)
            {
                arenaAmbientLight.intensity = purifiedLightIntensity;
            }

            linkedRoomController?.ClearRoom();

            // BossBase.Die() automatically activates the Ancient Gate, purifies areaID, and triggers Autosave
            base.Die();
        }

        private void StartEncounter()
        {
            isEncounterActive = true;
            shockwaveTimer = shockwaveInterval * 0.5f; // First Telegraph occurs after 1.5s

            if (zoomCameraInArena)
            {
                CameraZoomController.Instance?.ZoomBossArena(true);
            }

            Debug.Log($"[TutorialDarkCore] Encounter started with {name} (HP: {currentHealth}/{maxHealth})!");
        }

        private void StartTelegraph()
        {
            isTelegraphing = true;
            shockwaveTimer = 0f;
            AudioManager.Instance?.PlaySFX(telegraphSFX, transform.position);
            SetAnimatorTriggerSafe(telegraphTriggerName);
        }

        private IEnumerator ExpandShockwaveRoutine()
        {
            AudioManager.Instance?.PlaySFX(shockwaveSFX, transform.position);
            CameraFollow2D.Instance?.TriggerShake(0.16f, 0.14f);
            if (shockwaveVFX != null) shockwaveVFX.Play();

            float currentRadius = 0.5f;
            bool hasHitPlayerThisWave = false;

            if (shockwaveSpriteRenderer != null)
            {
                shockwaveSpriteRenderer.enabled = true;
            }

            while (currentRadius < shockwaveMaxRadius && !isDead)
            {
                currentRadius += shockwaveExpandSpeed * Time.deltaTime;
                UpdateShockwaveVisual(currentRadius, 1f - Mathf.Clamp01(currentRadius / shockwaveMaxRadius));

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
            shockwaveTimer = 0f;
            shockwaveRoutine = null;
        }

        private bool PlayDetachedShatterAnimation()
        {
            if (coreAnimator == null || coreAnimator.runtimeAnimatorController == null || shatterVisualDuration <= 0f)
            {
                return false;
            }

            if (!HasAnimatorTrigger(shatterTriggerName) || coreAnimator.transform == transform)
            {
                return false;
            }

            // Pass SoundData to TutorialDarkCoreAnimEvents on Visuals so the Animation Event can still play after the parent Boss is destroyed
            if (coreAnimator.TryGetComponent<TutorialDarkCoreAnimEvents>(out var animEvents))
            {
                animEvents.PrepareDetachedShatter(coreShatterSFX);
            }

            coreAnimator.transform.SetParent(null, true);
            coreAnimator.SetTrigger(shatterTriggerName);
            Destroy(coreAnimator.gameObject, shatterVisualDuration);
            return true;
        }

        private bool HasAnimatorTrigger(string paramName)
        {
            if (coreAnimator == null || coreAnimator.runtimeAnimatorController == null || string.IsNullOrEmpty(paramName))
            {
                return false;
            }

            AnimatorControllerParameter[] parameters = coreAnimator.parameters;
            for (int i = 0; i < parameters.Length; i++)
            {
                if (parameters[i].name == paramName && parameters[i].type == AnimatorControllerParameterType.Trigger)
                {
                    return true;
                }
            }

            return false;
        }

        private void SetAnimatorTriggerSafe(string paramName)
        {
            if (HasAnimatorTrigger(paramName))
            {
                coreAnimator.SetTrigger(paramName);
            }
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (isDead) return;
            if (collision.gameObject.CompareTag("Player"))
            {
                DamagePlayer(contactDamage);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (isDead) return;
            if (other.CompareTag("Player"))
            {
                DamagePlayer(contactDamage);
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
            Gizmos.color = new Color(1f, 0.35f, 0.35f, 0.35f);
            Gizmos.DrawWireSphere(transform.position, arenaDetectRadius);

            Gizmos.color = new Color(0.8f, 0.25f, 1f, 0.55f);
            Gizmos.DrawWireSphere(transform.position, shockwaveMaxRadius);
        }
#endif
    }
}
