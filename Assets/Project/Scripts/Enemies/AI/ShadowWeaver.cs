using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.Enemies.Base;
using CradleOfLight.Player;
using CradleOfLight.Projectiles;

namespace CradleOfLight.Enemies.AI
{
    /// <summary>
    /// Nhện bóng tối phục kích trên trần hang (LVL-03):
    /// - Không khiên (1 đạn tiêu diệt ngay).
    /// - Ngủ trên trần (Gravity Scale = 0). Khi Player vào cột cảm biến bên dưới (ceilingSensor) ->
    ///   thả dây tơ lao thẳng xuống ngang cao độ Y của Player (15.0 u/s).
    /// - Sau khi chạm cao độ mục tiêu -> lơ lửng bắn tơ (EnemyProjectile) nếu Player ở trong tầm.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public class ShadowWeaver : EnemyBase
    {
        private enum WeaverState { SleepingOnCeiling, Dropping, Hovering, Retracting }

        [Header("Ambush & Hover Settings (GDD MEC-05)")]
        [SerializeField] private float dropSpeed = 15.0f;
        [SerializeField] private float retractSpeed = 5.0f;
        [SerializeField] private float returnToCeilingDelay = 5.0f;
        [SerializeField] private float maxDropDistance = 8.0f;
        [SerializeField] private float hoverAmplitude = 0.25f;
        [SerializeField] private float hoverFrequency = 2.5f;
        [SerializeField] private float hoverShootInterval = 2.5f;
        [SerializeField] private float webProjectileSpeed = 7.0f;
        [SerializeField] private float shootRange = 9.0f;
        [SerializeField] private int contactDamage = 1;
        [SerializeField] private float contactDamageCooldown = 0.6f;

        [Header("Ceiling Sensor & Silk Thread")]
        [Tooltip("BoxCollider2D (Is Trigger = true) kéo dài dọc xuống phía dưới nhện để phát hiện Player.")]
        [SerializeField] private BoxCollider2D ceilingSensor;
        [SerializeField] private LineRenderer silkLine;
        [SerializeField] private Transform firePoint;
        [SerializeField] private GameObject enemyProjectilePrefab;
        [SerializeField] private SoundData dropAmbushSFX;
        [SerializeField] private SoundData shootWebSFX;

        private Rigidbody2D rb;
        private Collider2D bodyCollider;
        private Transform playerTransform;
        private WeaverState currentState = WeaverState.SleepingOnCeiling;
        private Vector3 ceilingAnchorPos;
        private float targetDropY;
        private float hoverBaseY;
        private float hoverTimer = 0f;
        private float shootTimer = 0f;
        private float lostPlayerTimer = 0f;
        private float nextContactDamageTime = 0f;

        private void Reset()
        {
            maxHealth = 1;
            currentHealth = 1;
            hasShadowShield = false;
        }

        protected override void Awake()
        {
            hasShadowShield = false;
            base.Awake();

            rb = GetComponent<Rigidbody2D>();
            bodyCollider = GetComponent<Collider2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;

            ceilingAnchorPos = transform.position;
            if (firePoint == null) firePoint = transform;

            if (silkLine != null)
            {
                silkLine.positionCount = 2;
                silkLine.useWorldSpace = true;
                UpdateSilkLine();
            }
        }

        private void Start()
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null) playerTransform = playerObj.transform;
        }

        private void Update()
        {
            if (isDead) return;

            UpdateSilkLine();

            if (isStunned) return;

            switch (currentState)
            {
                case WeaverState.SleepingOnCeiling:
                    if (DetectPlayerBelow())
                    {
                        DropAttack();
                    }
                    break;

                case WeaverState.Dropping:
                    UpdateDropMovement();
                    break;

                case WeaverState.Hovering:
                    HoverAndShootWeb();
                    break;

                case WeaverState.Retracting:
                    UpdateRetractMovement();
                    break;
            }
        }

        public bool DetectPlayerBelow()
        {
            if (playerTransform == null) return false;

            if (ceilingSensor != null)
            {
                return ceilingSensor.bounds.Contains(playerTransform.position);
            }

            // Fallback nếu chưa gán ceilingSensor: cột rộng 2.5u dọc xuống maxDropDistance
            float dx = Mathf.Abs(playerTransform.position.x - transform.position.x);
            float dy = transform.position.y - playerTransform.position.y;
            return dx <= 1.25f && dy >= 0f && dy <= maxDropDistance;
        }

        public void DropAttack()
        {
            currentState = WeaverState.Dropping;
            if (ceilingSensor != null) ceilingSensor.enabled = false;
            float playerY = playerTransform != null ? playerTransform.position.y : (ceilingAnchorPos.y - maxDropDistance * 0.5f);
            float minAllowedY = ceilingAnchorPos.y - maxDropDistance;
            targetDropY = Mathf.Clamp(playerY, minAllowedY, ceilingAnchorPos.y - 1.0f);

            AudioManager.Instance?.PlaySFX(dropAmbushSFX, transform.position);
        }

        private void UpdateDropMovement()
        {
            Vector3 pos = transform.position;
            pos.y = Mathf.MoveTowards(pos.y, targetDropY, dropSpeed * Time.deltaTime);
            transform.position = pos;

            if (Mathf.Abs(pos.y - targetDropY) <= 0.05f)
            {
                hoverBaseY = pos.y;
                hoverTimer = 0f;
                lostPlayerTimer = 0f;
                shootTimer = hoverShootInterval * 0.5f;
                currentState = WeaverState.Hovering;
            }
        }

        public void HoverAndShootWeb()
        {
            hoverTimer += Time.deltaTime;
            Vector3 pos = transform.position;
            pos.y = hoverBaseY + Mathf.Sin(hoverTimer * hoverFrequency) * hoverAmplitude;
            transform.position = pos;

            bool playerInRange = playerTransform != null &&
                                 Vector2.Distance(transform.position, playerTransform.position) <= shootRange;

            if (!playerInRange)
            {
                lostPlayerTimer += Time.deltaTime;
                if (lostPlayerTimer >= returnToCeilingDelay)
                {
                    StartRetractToCeiling();
                }
                return;
            }

            lostPlayerTimer = 0f;
            shootTimer += Time.deltaTime;
            if (shootTimer >= hoverShootInterval)
            {
                shootTimer = 0f;
                SpawnWebProjectile();
            }
        }

        private void StartRetractToCeiling()
        {
            lostPlayerTimer = 0f;
            shootTimer = 0f;
            currentState = WeaverState.Retracting;
        }

        private void UpdateRetractMovement()
        {
            Vector3 pos = transform.position;
            pos.y = Mathf.MoveTowards(pos.y, ceilingAnchorPos.y, retractSpeed * Time.deltaTime);
            transform.position = pos;

            if (Mathf.Abs(pos.y - ceilingAnchorPos.y) <= 0.05f)
            {
                transform.position = ceilingAnchorPos;
                if (ceilingSensor != null) ceilingSensor.enabled = true;
                currentState = WeaverState.SleepingOnCeiling;
            }
        }

        private void SpawnWebProjectile()
        {
            if (enemyProjectilePrefab == null || playerTransform == null) return;

            Vector2 dir = ((Vector2)(playerTransform.position - firePoint.position)).normalized;
            GameObject proj = Instantiate(enemyProjectilePrefab, firePoint.position, Quaternion.identity);

            if (proj.TryGetComponent<EnemyProjectile>(out var ep))
            {
                ep.Setup(dir, webProjectileSpeed);
            }
            else if (proj.TryGetComponent<Rigidbody2D>(out var projRb))
            {
                projRb.linearVelocity = dir * webProjectileSpeed;
            }

            AudioManager.Instance?.PlaySFX(shootWebSFX, firePoint.position);
        }

        private void UpdateSilkLine()
        {
            if (silkLine == null) return;
            silkLine.SetPosition(0, ceilingAnchorPos);
            silkLine.SetPosition(1, transform.position);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (isDead || isStunned || Time.time < nextContactDamageTime) return;
            if (!other.CompareTag("Player")) return;

            // Chỉ trừ máu khi Player chạm trực tiếp collider thân nhện (bỏ qua Trigger của con CeilingSensor)
            if (bodyCollider != null && !bodyCollider.IsTouching(other)) return;

            if (other.TryGetComponent<PlayerStats>(out var stats))
            {
                stats.TakeDamage(contactDamage, transform.position);
                nextContactDamageTime = Time.time + contactDamageCooldown;
            }
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 anchor = Application.isPlaying ? ceilingAnchorPos : transform.position;
            Gizmos.color = new Color(0.8f, 0.3f, 1f, 0.45f);
            Gizmos.DrawWireCube(anchor + Vector3.down * (maxDropDistance * 0.5f), new Vector3(2.5f, maxDropDistance, 0.1f));
        }
    }
}