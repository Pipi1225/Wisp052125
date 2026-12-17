using System.Collections;
using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.Enemies.Base;
using CradleOfLight.Player;
using CradleOfLight.Projectiles;

namespace CradleOfLight.Enemies.AI
{
    /// <summary>
    /// Quái tầm xa (LVL-02):
    /// - Di chuyển chậm 1.2 u/s, tự quay đầu ở mép vực/tường.
    /// - Khi Player trong tầm 6.0 u: dừng lại -> nén thân telegraph 0.5s (QA-UX-02 đọc rõ cả khi Mute)
    ///   -> bắn EnemyProjectile 6.0 u/s mỗi chu kỳ 3.0s.
    /// - Bị đánh vỡ khiên/choáng sẽ ngắt ngay đòn tụ lực.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public class ShadowSlime : EnemyBase
    {
        [Header("Movement & Ranged Attack (GDD MEC-05)")]
        [SerializeField] private float moveSpeed = 1.2f;
        [SerializeField] private float attackRange = 6.0f;
        [SerializeField] private float shootInterval = 3.0f;
        [SerializeField] private float telegraphDuration = 0.5f;
        [SerializeField] private float projectileSpeed = 6.0f;
        [SerializeField] private int contactDamage = 1;
        [SerializeField] private float contactDamageCooldown = 0.6f;

        [Header("Telegraph Visuals (Nén thân trước khi bắn)")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Vector3 squashScale = new Vector3(1.25f, 0.7f, 1f);
        [SerializeField] private Color telegraphColor = new Color(1f, 0.45f, 0.65f, 1f);

        [Header("References")]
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
        private Vector3 baseVisualScale = Vector3.one;
        private Color baseVisualColor = Color.white;
        private Coroutine attackRoutine;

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
            if (visualRoot != null) baseVisualScale = visualRoot.localScale;
            if (bodyRenderer != null) baseVisualColor = bodyRenderer.color;
        }

        private void Start()
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null) playerTransform = playerObj.transform;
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
                // Quay mặt về phía Player & dừng lại chuẩn bị bắn
                moveDirection = playerTransform.position.x >= transform.position.x ? 1 : -1;
                ApplyFacing();
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

                shootTimer += Time.fixedDeltaTime;
                if (shootTimer >= shootInterval)
                {
                    shootTimer = 0f;
                    attackRoutine = StartCoroutine(TelegraphAndShootRoutine());
                }
            }
            else
            {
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

        private IEnumerator TelegraphAndShootRoutine()
        {
            isAttacking = true;
            yield return TelegraphSquash();

            if (!isDead && !isStunned)
            {
                ShootThorn();
            }

            RestoreVisuals();
            isAttacking = false;
            attackRoutine = null;
        }

        public IEnumerator TelegraphSquash()
        {
            AudioManager.Instance?.PlaySFX(telegraphSFX, transform.position);

            float elapsed = 0f;
            while (elapsed < telegraphDuration)
            {
                if (isDead || isStunned) yield break;

                elapsed += Time.deltaTime;
                float k = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, telegraphDuration));

                if (visualRoot != null)
                {
                    Vector3 target = new Vector3(
                        Mathf.Abs(baseVisualScale.x) * squashScale.x * moveDirection,
                        baseVisualScale.y * squashScale.y,
                        baseVisualScale.z
                    );
                    Vector3 start = new Vector3(Mathf.Abs(baseVisualScale.x) * moveDirection, baseVisualScale.y, baseVisualScale.z);
                    visualRoot.localScale = Vector3.Lerp(start, target, k);
                }

                if (bodyRenderer != null)
                {
                    bodyRenderer.color = Color.Lerp(baseVisualColor, telegraphColor, k);
                }

                yield return null;
            }
        }

        public void ShootThorn()
        {
            if (enemyProjectilePrefab == null)
            {
                Debug.LogWarning($"[ShadowSlime] {name} chưa gán EnemyProjectile Prefab!", this);
                return;
            }

            Vector2 dir = new Vector2(moveDirection, 0f);
            if (playerTransform != null)
            {
                dir = ((Vector2)(playerTransform.position - firePoint.position)).normalized;
            }

            GameObject proj = Instantiate(enemyProjectilePrefab, firePoint.position, Quaternion.identity);
            if (proj.TryGetComponent<EnemyProjectile>(out var ep))
            {
                ep.Setup(dir, projectileSpeed);
            }
            else if (proj.TryGetComponent<Rigidbody2D>(out var projRb))
            {
                projRb.linearVelocity = dir * projectileSpeed;
            }

            AudioManager.Instance?.PlaySFX(shootSFX, firePoint.position);
        }

        private void InterruptAttack()
        {
            if (attackRoutine != null)
            {
                StopCoroutine(attackRoutine);
                attackRoutine = null;
            }
            isAttacking = false;
            RestoreVisuals();
        }

        private void RestoreVisuals()
        {
            if (visualRoot != null)
            {
                visualRoot.localScale = new Vector3(Mathf.Abs(baseVisualScale.x) * moveDirection, baseVisualScale.y, baseVisualScale.z);
            }
            if (bodyRenderer != null)
            {
                bodyRenderer.color = baseVisualColor;
            }
        }

        private void ApplyFacing()
        {
            if (visualRoot != null)
            {
                Vector3 s = visualRoot.localScale;
                s.x = Mathf.Abs(s.x) * moveDirection;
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