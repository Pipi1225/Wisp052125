using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.Enemies.Base;
using CradleOfLight.Player;

namespace CradleOfLight.Enemies.AI
{
    /// <summary>
    /// Ground patrol enemy (LVL-02):
    /// - Patrols at 2.0 u/s, automatically turns around at ledge edges or walls.
    /// - Detects the Player within 4.0 u straight ahead (not blocked by Ground) -> crouch & growl wind-up (0.6s) ->
    ///   burst lunge charge (max 0.75s, 5.5 u/s) -> brief recovery pause (0.85s) before coiling for the next pounce.
    /// - Has a Shadow Shield (2 HP): 1st shot breaks shield + 1.5s Stun, 2nd shot kills (Empowered Light kills in 1 shot).
    /// - Plays a detached Dead animation on defeat without requiring a separate slime-splatter DeathVFX.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public class ShadowCrawler : EnemyBase
    {
        [Header("Patrol & Charge Settings (GDD MEC-05)")]
        [SerializeField] private float patrolSpeed = 2.0f;
        [SerializeField] private float chargeSpeed = 5.5f;
        [SerializeField] private float detectRange = 4.0f;
        [Tooltip("Crouch/growl telegraph duration before lunging forward.")]
        [SerializeField, Min(0f)] private float chargeWindupDuration = 0.45f;
        [Tooltip("Maximum duration of a single lunge burst before stopping to recover.")]
        [SerializeField, Min(0.15f)] private float maxChargeDuration = 0.75f;
        [Tooltip("Pause/recovery time after a lunge ends (or after hitting the Player) before patrolling or coiling again.")]
        [SerializeField, Min(0f)] private float chargeRecoveryDuration = 0.85f;
        [SerializeField] private float chargeLoseSightTime = 0.6f;
        [SerializeField] private int contactDamage = 1;
        [SerializeField] private float contactDamageCooldown = 0.6f;

        [Header("Environment Checks")]
        [SerializeField] private Transform groundCheckPoint;
        [SerializeField] private Transform wallCheckPoint;
        [SerializeField] private float groundCheckDistance = 0.7f;
        [SerializeField] private float wallCheckDistance = 0.35f;
        [SerializeField] private LayerMask groundLayer;
        [SerializeField] private LayerMask playerLayer;

        [Header("Visuals, Animation & Audio")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Animator crawlerAnimator;
        [SerializeField] private string isWindingUpBoolName = "IsWindingUp";
        [SerializeField] private string isChargingBoolName = "IsCharging";
        [SerializeField] private string isStunnedBoolName = "IsStunned";
        [SerializeField] private string hurtTriggerName = "Hurt";
        [SerializeField] private string deadTriggerName = "Dead";
        [Tooltip("Detach Visuals on death to play the Dead animation clip, then auto-destroy it after deathAnimDuration.")]
        [SerializeField] private bool playDetachedDeathAnim = true;
        [SerializeField, Min(0.1f)] private float deathAnimDuration = 0.5f;
        [SerializeField] private ParticleSystem chargeDustVFX;
        [Tooltip("When enabled, randomly alternates between Charge Windup SFX and Charge Alert SFX on each attack instead of playing both back-to-back.")]
        [SerializeField] private bool alternateChargeSFXRandomly = true;
        [Tooltip("Attack SFX variant 1 (or low growl played during wind-up when not alternating).")]
        [SerializeField] private SoundData chargeWindupSFX;
        [Tooltip("Attack SFX variant 2 (or fierce snarl/roar played on lunge when not alternating).")]
        [SerializeField] private SoundData chargeAlertSFX;

        private Rigidbody2D rb;
        private int moveDirection = 1; // 1 = Right, -1 = Left
        private bool isWindingUp = false;
        private float windupTimer = 0f;
        private bool isCharging = false;
        private float chargeElapsed = 0f;
        private bool isRecovering = false;
        private float recoveryTimer = 0f;
        private bool flipAfterRecovery = false;
        private float loseSightTimer = 0f;
        private float nextContactDamageTime = 0f;
        private int lastAttackSFXIndex = -1;

        private Vector3 baseVisualLocalPos;
        private Vector3 baseVisualScale = Vector3.one;
        private float baseDustOffsetX = 0.35f;

        private void Reset()
        {
            maxHealth = 2;
            currentHealth = 2;
            hasShadowShield = true;
            stunDuration = 1.5f;
            groundLayer = LayerMask.GetMask("Ground", "OneWayPlatform");
            playerLayer = LayerMask.GetMask("Player");
        }

        protected override void Awake()
        {
            base.Awake();
            rb = GetComponent<Rigidbody2D>();
            rb.freezeRotation = true;

            if (groundLayer.value == 0) groundLayer = LayerMask.GetMask("Ground", "OneWayPlatform");
            if (playerLayer.value == 0) playerLayer = LayerMask.GetMask("Player");
            if (crawlerAnimator == null) crawlerAnimator = GetComponentInChildren<Animator>();
            if (visualRoot == null && bodyRenderer != null) visualRoot = bodyRenderer.transform;

            if (visualRoot != null)
            {
                baseVisualLocalPos = visualRoot.localPosition;
                baseVisualScale = new Vector3(
                    Mathf.Abs(visualRoot.localScale.x),
                    visualRoot.localScale.y,
                    visualRoot.localScale.z);
            }

            if (chargeDustVFX != null && chargeDustVFX.transform.parent == transform)
            {
                baseDustOffsetX = Mathf.Abs(chargeDustVFX.transform.localPosition.x);
            }

            ApplyFacingVisual();
            SyncAnimatorState();
        }

        public override void BreakShield()
        {
            base.BreakShield();
            CancelChargeAndWindup();
            TriggerAnimatorSafe(hurtTriggerName);
            SyncAnimatorState();
        }

        protected override void Die()
        {
            if (isDead) return;

            CancelChargeAndWindup();

            if (shadowShieldVisual != null)
            {
                shadowShieldVisual.SetActive(false);
            }

            if (bodyRenderer != null)
            {
                bodyRenderer.color = Color.white;
            }

            if (playDetachedDeathAnim &&
                visualRoot != null &&
                visualRoot != transform &&
                HasAnimatorParameter(deadTriggerName, AnimatorControllerParameterType.Trigger))
            {
                // Detach Visuals so it can finish playing Dead.anim cleanly after EnemyBase.Die() destroys the root object.
                visualRoot.SetParent(null, true);
                crawlerAnimator.enabled = true;
                SetAnimatorBoolSafe(isWindingUpBoolName, false);
                SetAnimatorBoolSafe(isChargingBoolName, false);
                SetAnimatorBoolSafe(isStunnedBoolName, false);
                crawlerAnimator.SetTrigger(deadTriggerName);
                Destroy(visualRoot.gameObject, deathAnimDuration);
            }

            base.Die();
        }

        private void FixedUpdate()
        {
            if (isDead) return;

            if (isStunned)
            {
                if (isCharging || isWindingUp || isRecovering)
                {
                    CancelChargeAndWindup();
                }
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                SyncAnimatorState();
                return;
            }

            if (isWindingUp)
            {
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                ApplyWindupPoseVisual();
                windupTimer -= Time.fixedDeltaTime;

                if (windupTimer <= 0f)
                {
                    isWindingUp = false;
                    RestoreVisualTransform();
                    BeginCharge();
                }

                SyncAnimatorState();
                return;
            }

            if (isRecovering)
            {
                float dampedVx = Mathf.MoveTowards(rb.linearVelocity.x, 0f, 18f * Time.fixedDeltaTime);
                rb.linearVelocity = new Vector2(dampedVx, rb.linearVelocity.y);
                recoveryTimer -= Time.fixedDeltaTime;

                if (recoveryTimer <= 0f)
                {
                    isRecovering = false;
                    if (flipAfterRecovery)
                    {
                        flipAfterRecovery = false;
                        FlipDirection();
                    }
                }

                SyncAnimatorState();
                return;
            }

            if (isCharging)
            {
                chargeElapsed += Time.fixedDeltaTime;

                if (DetectPlayerAhead())
                {
                    loseSightTimer = chargeLoseSightTime;
                }
                else
                {
                    loseSightTimer -= Time.fixedDeltaTime;
                }

                if (chargeElapsed >= maxChargeDuration || loseSightTimer <= 0f)
                {
                    EndChargeToRecovery(flipOnExit: false, applyHitRecoil: false);
                }
                else
                {
                    ChargePlayer();
                }

                SyncAnimatorState();
                return;
            }

            if (DetectPlayerAhead() && !ShouldTurnAround())
            {
                if (chargeWindupDuration > 0f)
                {
                    BeginWindup();
                }
                else
                {
                    BeginCharge();
                }

                SyncAnimatorState();
                return;
            }

            PatrolUpdate();
            SyncAnimatorState();
        }

        private void BeginWindup()
        {
            isWindingUp = true;
            windupTimer = chargeWindupDuration;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

            if (alternateChargeSFXRandomly)
            {
                PlayAlternatingAttackSFX();
            }
            else
            {
                AudioManager.Instance?.PlaySFX(chargeWindupSFX, transform.position);
            }
        }

        private void BeginCharge()
        {
            if (ShouldTurnAround())
            {
                EndChargeToRecovery(flipOnExit: true, applyHitRecoil: false);
                return;
            }

            isCharging = true;
            chargeElapsed = 0f;
            loseSightTimer = chargeLoseSightTime;

            if (!alternateChargeSFXRandomly)
            {
                AudioManager.Instance?.PlaySFX(chargeAlertSFX, transform.position);
            }
            else if (chargeWindupDuration <= 0f)
            {
                PlayAlternatingAttackSFX();
            }

            SetChargeDustActive(true);
        }

        private void PlayAlternatingAttackSFX()
        {
            SoundData chosen = null;

            if (chargeWindupSFX != null && chargeAlertSFX != null)
            {
                // First attack picks randomly (0 or 1); subsequent attacks alternate cleanly so both sounds are heard in turn.
                int nextIndex = lastAttackSFXIndex < 0
                    ? Random.Range(0, 2)
                    : 1 - lastAttackSFXIndex;
                lastAttackSFXIndex = nextIndex;
                chosen = nextIndex == 0 ? chargeWindupSFX : chargeAlertSFX;
            }
            else
            {
                chosen = chargeAlertSFX != null ? chargeAlertSFX : chargeWindupSFX;
            }

            if (chosen != null)
            {
                AudioManager.Instance?.PlaySFX(chosen, transform.position);
            }
        }

        private void EndChargeToRecovery(bool flipOnExit, bool applyHitRecoil)
        {
            isCharging = false;
            chargeElapsed = 0f;
            SetChargeDustActive(false);

            if (chargeRecoveryDuration > 0f)
            {
                isRecovering = true;
                recoveryTimer = chargeRecoveryDuration;
                flipAfterRecovery = flipOnExit;
                rb.linearVelocity = applyHitRecoil
                    ? new Vector2(-moveDirection * 1.6f, rb.linearVelocity.y)
                    : new Vector2(rb.linearVelocity.x * 0.35f, rb.linearVelocity.y);
            }
            else
            {
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                if (flipOnExit) FlipDirection();
            }
        }

        private void CancelChargeAndWindup()
        {
            isWindingUp = false;
            windupTimer = 0f;
            isCharging = false;
            chargeElapsed = 0f;
            isRecovering = false;
            recoveryTimer = 0f;
            flipAfterRecovery = false;
            SetChargeDustActive(false);
            RestoreVisualTransform();
        }

        private void ApplyWindupPoseVisual()
        {
            if (visualRoot == null) return;

            float shakeX = Mathf.Sin(Time.time * 55f) * 0.03f;
            visualRoot.localPosition = baseVisualLocalPos + new Vector3(shakeX, -0.04f, 0f);
            visualRoot.localScale = new Vector3(
                baseVisualScale.x * 1.10f * moveDirection,
                baseVisualScale.y * 0.88f,
                baseVisualScale.z);
        }

        private void RestoreVisualTransform()
        {
            if (visualRoot == null) return;

            visualRoot.localPosition = baseVisualLocalPos;
            visualRoot.localScale = new Vector3(
                baseVisualScale.x * moveDirection,
                baseVisualScale.y,
                baseVisualScale.z);
        }

        public void PatrolUpdate()
        {
            if (ShouldTurnAround())
            {
                FlipDirection();
            }

            rb.linearVelocity = new Vector2(moveDirection * patrolSpeed, rb.linearVelocity.y);
        }

        public void ChargePlayer()
        {
            // Prevent charging off a ledge or getting stuck against a wall
            if (ShouldTurnAround())
            {
                EndChargeToRecovery(flipOnExit: true, applyHitRecoil: false);
                return;
            }

            rb.linearVelocity = new Vector2(moveDirection * chargeSpeed, rb.linearVelocity.y);
        }

        private void SetChargeDustActive(bool active)
        {
            if (chargeDustVFX == null) return;
            if (active)
            {
                if (!chargeDustVFX.isPlaying) chargeDustVFX.Play();
            }
            else
            {
                if (chargeDustVFX.isPlaying) chargeDustVFX.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private void SyncAnimatorState()
        {
            SetAnimatorBoolSafe(isWindingUpBoolName, isWindingUp && !isStunned && !isDead);
            SetAnimatorBoolSafe(isChargingBoolName, isCharging && !isStunned && !isDead);
            SetAnimatorBoolSafe(isStunnedBoolName, isStunned && !isDead);
        }

        private bool HasAnimatorParameter(string paramName, AnimatorControllerParameterType type)
        {
            if (crawlerAnimator == null || crawlerAnimator.runtimeAnimatorController == null || string.IsNullOrEmpty(paramName))
            {
                return false;
            }

            AnimatorControllerParameter[] parameters = crawlerAnimator.parameters;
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
                crawlerAnimator.SetBool(paramName, value);
            }
        }

        private void TriggerAnimatorSafe(string paramName)
        {
            if (HasAnimatorParameter(paramName, AnimatorControllerParameterType.Trigger))
            {
                crawlerAnimator.SetTrigger(paramName);
            }
        }

        private bool DetectPlayerAhead()
        {
            Vector2 origin = (Vector2)transform.position + Vector2.up * 0.1f;
            Vector2 dir = new Vector2(moveDirection, 0f);
            int mask = groundLayer | playerLayer;

            RaycastHit2D hit = Physics2D.Raycast(origin, dir, detectRange, mask);
            if (hit.collider == null) return false;

            return hit.collider.CompareTag("Player") || ((1 << hit.collider.gameObject.layer) & playerLayer) != 0;
        }

        private bool ShouldTurnAround()
        {
            Vector2 groundOrigin = groundCheckPoint != null
                ? (Vector2)groundCheckPoint.position
                : (Vector2)transform.position + new Vector2(moveDirection * 0.55f, 0f);

            Vector2 wallOrigin = wallCheckPoint != null
                ? (Vector2)wallCheckPoint.position
                : (Vector2)transform.position + new Vector2(moveDirection * 0.45f, 0.1f);

            bool hasGroundAhead = Physics2D.Raycast(groundOrigin, Vector2.down, groundCheckDistance, groundLayer);
            bool hitWallAhead = Physics2D.Raycast(wallOrigin, new Vector2(moveDirection, 0f), wallCheckDistance, groundLayer);

            return !hasGroundAhead || hitWallAhead;
        }

        private void FlipDirection()
        {
            moveDirection = -moveDirection;
            ApplyFacingVisual();
        }

        private void ApplyFacingVisual()
        {
            if (visualRoot != null)
            {
                visualRoot.localScale = new Vector3(
                    baseVisualScale.x * moveDirection,
                    baseVisualScale.y,
                    baseVisualScale.z);
            }

            if (groundCheckPoint != null)
            {
                Vector3 lp = groundCheckPoint.localPosition;
                lp.x = Mathf.Abs(lp.x) * moveDirection;
                groundCheckPoint.localPosition = lp;
            }

            if (wallCheckPoint != null)
            {
                Vector3 lp = wallCheckPoint.localPosition;
                lp.x = Mathf.Abs(lp.x) * moveDirection;
                wallCheckPoint.localPosition = lp;
            }

            if (chargeDustVFX != null && chargeDustVFX.transform.parent == transform)
            {
                Vector3 lp = chargeDustVFX.transform.localPosition;
                lp.x = -baseDustOffsetX * moveDirection;
                chargeDustVFX.transform.localPosition = lp;
            }
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            TryDamagePlayer(collision.gameObject);
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            TryDamagePlayer(collision.gameObject);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            TryDamagePlayer(other.gameObject);
        }

        private void TryDamagePlayer(GameObject target)
        {
            if (isDead || isStunned) return;
            if (!target.CompareTag("Player")) return;

            bool dealtDamage = false;
            if (Time.time >= nextContactDamageTime && target.TryGetComponent<PlayerStats>(out var stats))
            {
                stats.TakeDamage(contactDamage, transform.position);
                nextContactDamageTime = Time.time + contactDamageCooldown;
                dealtDamage = true;
            }

            // Stop the lunge immediately on touching the Player so the hound recoils and pauses before pouncing again
            if (isCharging && (dealtDamage || chargeElapsed >= 0.1f))
            {
                EndChargeToRecovery(flipOnExit: false, applyHitRecoil: true);
            }
        }

        private void OnDrawGizmosSelected()
        {
            int dir = Application.isPlaying ? moveDirection : 1;
            Vector3 origin = transform.position + Vector3.up * 0.1f;

            Gizmos.color = Color.red;
            Gizmos.DrawRay(origin, Vector3.right * (dir * detectRange));

            Vector3 gOrigin = groundCheckPoint != null
                ? groundCheckPoint.position
                : transform.position + new Vector3(dir * 0.55f, 0f, 0f);
            Gizmos.color = Color.yellow;
            Gizmos.DrawRay(gOrigin, Vector3.down * groundCheckDistance);

            Vector3 wOrigin = wallCheckPoint != null
                ? wallCheckPoint.position
                : transform.position + new Vector3(dir * 0.45f, 0.1f, 0f);
            Gizmos.color = Color.cyan;
            Gizmos.DrawRay(wOrigin, Vector3.right * (dir * wallCheckDistance));
        }
    }
}