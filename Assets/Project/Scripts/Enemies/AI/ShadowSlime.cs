using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.Enemies.Base;
using CradleOfLight.Player;
using CradleOfLight.Projectiles;

namespace CradleOfLight.Enemies.AI
{
    /// <summary>
    /// Ranged enemy (LVL-02):
    /// - Moves slowly at 1.2 u/s, automatically turns around at ledges or walls.
    /// - When Player is within 6.0 u: stops, faces the Player, and triggers the Spawning (Telegraph) Animator state every 3.0s.
    ///   The Spawning clip calls Animation Events TriggerShoot() on the firing frame and EndTelegraph() on the final frame.
    /// - When the Shadow Shield breaks: transitions to the Hurt Animator state (interrupting any charging attack) and holds through the stun duration.
    /// - When health reaches 0: EnemyBase.Die() detaches and plays DeathVFX automatically.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public class ShadowSlime : EnemyBase
    {
        [Header("Movement & Ranged Attack (GDD MEC-05)")]
        [SerializeField] private float moveSpeed = 1.2f;
        [SerializeField] private float attackRange = 6.0f;
        [SerializeField] private float shootInterval = 3.0f;
        [SerializeField] private float projectileSpeed = 6.0f;
        [SerializeField] private int contactDamage = 1;
        [SerializeField] private float contactDamageCooldown = 0.6f;

        [Header("Parabolic Lob Shot")]
        [SerializeField] private bool useParabolicShot = true;
        [Tooltip("Gravity acceleration pulling the projectile downward.")]
        [SerializeField, Min(1f)] private float projectileGravity = 16.0f;
        [Tooltip("Extra apex height above the higher point between the Slime and the Player.")]
        [SerializeField, Min(0.25f)] private float arcApexHeight = 1.6f;
        [Tooltip("Maximum horizontal velocity limit for parabolic projectiles.")]
        [SerializeField, Min(1f)] private float maxParabolicSpeedX = 8.5f;

        [Header("Animation")]
        [SerializeField] private Animator slimeAnimator;
        [SerializeField] private string telegraphTriggerName = "Telegraph";
        [SerializeField] private string hurtTriggerName = "Hurt";

        [Header("References")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform firePoint;
        [SerializeField] private GameObject enemyProjectilePrefab;
        [SerializeField] private Transform groundCheckPoint;
        [SerializeField] private LayerMask groundLayer;
        [SerializeField] private SoundData telegraphSFX;
        [SerializeField] private SoundData shootSFX;

        private Rigidbody2D rb;
        private Transform playerTransform;
        private int moveDirection = 1;
        private float shootTimer = 0f;
        private bool isAttacking = false;
        private float nextContactDamageTime = 0f;
        private bool isHurtVisualInverted = false;
        private bool hasEnteredHurtState = false;

        private void Reset()
        {
            maxHealth = 2;
            currentHealth = 2;
            hasShadowShield = true;
            stunDuration = 1.5f;
            groundLayer = LayerMask.GetMask("Ground", "OneWayPlatform");
        }

        protected override void Awake()
        {
            base.Awake();
            rb = GetComponent<Rigidbody2D>();
            rb.freezeRotation = true;

            if (groundLayer.value == 0) groundLayer = LayerMask.GetMask("Ground", "OneWayPlatform");
            if (firePoint == null) firePoint = transform;
            if (visualRoot == null && bodyRenderer != null) visualRoot = bodyRenderer.transform;
            if (slimeAnimator == null) slimeAnimator = GetComponentInChildren<Animator>();

            // Ready to fire immediately as soon as the Player enters attackRange
            shootTimer = shootInterval;
        }

        private void Start()
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null) playerTransform = playerObj.transform;
        }

        private void Update()
        {
            if (isDead || !isHurtVisualInverted) return;

            bool inHurtState = slimeAnimator != null
                && slimeAnimator.runtimeAnimatorController != null
                && slimeAnimator.GetCurrentAnimatorStateInfo(0).IsName("Hurt");

            if (inHurtState)
            {
                hasEnteredHurtState = true;
            }
            else if (hasEnteredHurtState || !isStunned)
            {
                isHurtVisualInverted = false;
                hasEnteredHurtState = false;
                ApplyFacing(false);
            }
        }

        private void FixedUpdate()
        {
            if (isDead) return;

            if (isStunned)
            {
                InterruptAttack();
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                return;
            }

            if (isAttacking)
            {
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                return;
            }

            float distToPlayer = playerTransform != null
                ? Vector2.Distance(transform.position, playerTransform.position)
                : float.MaxValue;

            if (distToPlayer <= attackRange)
            {
                // Face the Player and fire as soon as they enter range (once cooldown is ready)
                FacePlayer();
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

                shootTimer += Time.fixedDeltaTime;
                if (shootTimer >= shootInterval)
                {
                    StartTelegraph();
                }
            }
            else
            {
                // Out of range -> continue recovering cooldown in the background and patrol in the current facing direction
                shootTimer = Mathf.Min(shootTimer + Time.fixedDeltaTime, shootInterval);
                PatrolUpdate();
            }
        }

        private void PatrolUpdate()
        {
            Vector2 gOrigin = groundCheckPoint != null
                ? (Vector2)groundCheckPoint.position
                : (Vector2)transform.position + new Vector2(moveDirection * 0.5f, 0f);

            bool hasGround = Physics2D.Raycast(gOrigin, Vector2.down, 0.7f, groundLayer);
            bool hitWall = Physics2D.Raycast(transform.position, new Vector2(moveDirection, 0f), 0.6f, groundLayer);

            if (!hasGround || hitWall)
            {
                moveDirection = -moveDirection;
                ApplyFacing();
            }

            rb.linearVelocity = new Vector2(moveDirection * moveSpeed, rb.linearVelocity.y);
        }

        private void StartTelegraph()
        {
            isAttacking = true;
            shootTimer = 0f;
            AudioManager.Instance?.PlaySFX(telegraphSFX, transform.position);
            SetAnimatorTriggerSafe(telegraphTriggerName);
        }

        /// <summary>
        /// Called by an Animation Event on the exact firing frame of the Spawning clip.
        /// </summary>
        public void TriggerShoot()
        {
            if (isDead || isStunned) return;
            ShootThorn();
        }

        /// <summary>
        /// Called by an Animation Event on the final frame of the Spawning clip to end the attack and start the Idle cooldown cycle.
        /// </summary>
        public void EndTelegraph()
        {
            isAttacking = false;
            shootTimer = 0f;
        }

        public void ShootThorn()
        {
            if (enemyProjectilePrefab == null)
            {
                Debug.LogWarning($"[ShadowSlime] {name} has no EnemyProjectile Prefab assigned!", this);
                return;
            }

            Vector2 startPos = firePoint.position;
            GameObject proj = Instantiate(enemyProjectilePrefab, startPos, Quaternion.identity);

            if (useParabolicShot)
            {
                Vector2 initialVel = CalculateParabolicVelocity(startPos);
                if (proj.TryGetComponent<EnemyProjectile>(out var ep))
                {
                    ep.SetupParabolic(initialVel, projectileGravity);
                }
                else if (proj.TryGetComponent<Rigidbody2D>(out var projRb))
                {
                    projRb.gravityScale = projectileGravity / Mathf.Max(0.1f, Mathf.Abs(Physics2D.gravity.y));
                    projRb.linearVelocity = initialVel;
                }
            }
            else
            {
                Vector2 dir = new Vector2(moveDirection, 0f);
                if (playerTransform != null)
                {
                    dir = ((Vector2)(playerTransform.position - firePoint.position)).normalized;
                }

                if (proj.TryGetComponent<EnemyProjectile>(out var ep))
                {
                    ep.Setup(dir, projectileSpeed);
                }
                else if (proj.TryGetComponent<Rigidbody2D>(out var projRb))
                {
                    projRb.linearVelocity = dir * projectileSpeed;
                }
            }

            AudioManager.Instance?.PlaySFX(shootSFX, firePoint.position);
        }

        private Vector2 CalculateParabolicVelocity(Vector2 startPos)
        {
            float g = Mathf.Max(1f, projectileGravity);
            Vector2 targetPos = playerTransform != null
                ? (Vector2)playerTransform.position
                : startPos + new Vector2(moveDirection * 3.5f, 0f);

            float dx = targetPos.x - startPos.x;
            float apexY = Mathf.Max(startPos.y, targetPos.y) + Mathf.Max(0.25f, arcApexHeight);

            float hUp = Mathf.Max(0.25f, apexY - startPos.y);
            float hDown = Mathf.Max(0.05f, apexY - targetPos.y);

            float vy = Mathf.Sqrt(2f * g * hUp);
            float tUp = vy / g;
            float tDown = Mathf.Sqrt(2f * hDown / g);
            float totalTime = Mathf.Max(0.2f, tUp + tDown);

            float vx = Mathf.Abs(dx) > 0.25f
                ? Mathf.Clamp(dx / totalTime, -maxParabolicSpeedX, maxParabolicSpeedX)
                : moveDirection * 1.5f;

            return new Vector2(vx, vy);
        }

        public override void BreakShield()
        {
            if (!hasShadowShield) return;

            InterruptAttack();
            FacePlayer(invertVisual: true);
            isHurtVisualInverted = true;
            hasEnteredHurtState = false;
            base.BreakShield();

            SetAnimatorTriggerSafe(hurtTriggerName);
        }

        private void FacePlayer(bool invertVisual = false)
        {
            if (playerTransform == null)
            {
                GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
                if (playerObj != null) playerTransform = playerObj.transform;
            }

            if (playerTransform == null) return;

            moveDirection = playerTransform.position.x >= transform.position.x ? 1 : -1;
            ApplyFacing(invertVisual);
        }

        private void InterruptAttack()
        {
            isAttacking = false;
            ResetAnimatorTriggerSafe(telegraphTriggerName);
        }

        private bool HasAnimatorParameter(string paramName, AnimatorControllerParameterType type)
        {
            if (slimeAnimator == null || slimeAnimator.runtimeAnimatorController == null || string.IsNullOrEmpty(paramName))
            {
                return false;
            }

            AnimatorControllerParameter[] parameters = slimeAnimator.parameters;
            for (int i = 0; i < parameters.Length; i++)
            {
                if (parameters[i].name == paramName && parameters[i].type == type)
                {
                    return true;
                }
            }

            return false;
        }

        private void SetAnimatorTriggerSafe(string paramName)
        {
            if (HasAnimatorParameter(paramName, AnimatorControllerParameterType.Trigger))
            {
                slimeAnimator.SetTrigger(paramName);
            }
        }

        private void ResetAnimatorTriggerSafe(string paramName)
        {
            if (HasAnimatorParameter(paramName, AnimatorControllerParameterType.Trigger))
            {
                slimeAnimator.ResetTrigger(paramName);
            }
        }

        private void ApplyFacing(bool invertVisual = false)
        {
            if (visualRoot != null)
            {
                Vector3 s = visualRoot.localScale;
                int visualDir = invertVisual ? -moveDirection : moveDirection;
                s.x = Mathf.Abs(s.x) * visualDir;
                visualRoot.localScale = s;
            }

            if (groundCheckPoint != null)
            {
                Vector3 lp = groundCheckPoint.localPosition;
                lp.x = Mathf.Abs(lp.x) * moveDirection;
                groundCheckPoint.localPosition = lp;
            }
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            if (isDead || isStunned || Time.time < nextContactDamageTime) return;
            if (!collision.gameObject.CompareTag("Player")) return;

            if (collision.gameObject.TryGetComponent<PlayerStats>(out var stats))
            {
                stats.TakeDamage(contactDamage, transform.position);
                nextContactDamageTime = Time.time + contactDamageCooldown;
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.5f, 0.2f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, attackRange);
        }
    }
}
