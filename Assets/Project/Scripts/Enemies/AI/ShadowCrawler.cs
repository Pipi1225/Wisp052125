using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.Enemies.Base;
using CradleOfLight.Player;

namespace CradleOfLight.Enemies.AI
{
    /// <summary>
    /// Ground patrol enemy (LVL-02):
    /// - Patrols at 2.0 u/s, automatically turns around at ledge edges or walls.
    /// - Detects the Player within 4.0 u straight ahead (not blocked by Ground) -> charges (5.5 u/s), dealing 1 HP damage.
    /// - Has a Shadow Shield (2 HP): 1st shot breaks shield + 1.5s Stun, 2nd shot kills (Empowered Light kills in 1 shot).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public class ShadowCrawler : EnemyBase
    {
        [Header("Patrol & Charge Settings (GDD MEC-05)")]
        [SerializeField] private float patrolSpeed = 2.0f;
        [SerializeField] private float chargeSpeed = 5.5f;
        [SerializeField] private float detectRange = 4.0f;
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

        [Header("Visuals & Audio (Optional)")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Animator crawlerAnimator;
        [SerializeField] private SoundData chargeAlertSFX;

        private Rigidbody2D rb;
        private int moveDirection = 1; // 1 = Right, -1 = Left
        private bool isCharging = false;
        private float loseSightTimer = 0f;
        private float nextContactDamageTime = 0f;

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

            ApplyFacingVisual();
        }

        private void FixedUpdate()
        {
            if (isDead) return;

            if (isStunned)
            {
                isCharging = false;
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                return;
            }

            if (DetectPlayerAhead())
            {
                if (!isCharging)
                {
                    isCharging = true;
                    AudioManager.Instance?.PlaySFX(chargeAlertSFX, transform.position);
                }
                loseSightTimer = chargeLoseSightTime;
            }
            else if (isCharging)
            {
                loseSightTimer -= Time.fixedDeltaTime;
                if (loseSightTimer <= 0f)
                {
                    isCharging = false;
                }
            }

            if (isCharging)
            {
                ChargePlayer();
            }
            else
            {
                PatrolUpdate();
            }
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
                isCharging = false;
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                FlipDirection();
                return;
            }

            rb.linearVelocity = new Vector2(moveDirection * chargeSpeed, rb.linearVelocity.y);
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
                Vector3 scale = visualRoot.localScale;
                scale.x = Mathf.Abs(scale.x) * moveDirection;
                visualRoot.localScale = scale;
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
            if (isDead || isStunned || Time.time < nextContactDamageTime) return;
            if (!target.CompareTag("Player")) return;

            if (target.TryGetComponent<PlayerStats>(out var stats))
            {
                stats.TakeDamage(contactDamage, transform.position);
                nextContactDamageTime = Time.time + contactDamageCooldown;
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