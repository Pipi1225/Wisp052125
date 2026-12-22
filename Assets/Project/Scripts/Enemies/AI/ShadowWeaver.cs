using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.Enemies.Base;
using CradleOfLight.Player;
using CradleOfLight.Projectiles;

namespace CradleOfLight.Enemies.AI
{
    /// <summary>
    /// Nhện bóng tối phục kích trên trần hang (LVL-03):
    /// - Không khiên (1 đạn tiêu diệt ngay, EnemyBase.Die() tự chạy deathVFX).
    /// - Ngủ trên trần (IsSleeping). Khi Player vào cột cảm biến bên dưới (ceilingSensor) ->
    ///   bắn Trigger Detect và thả dây tơ lao thẳng xuống ngang cao độ Y của Player.
    /// - Chạm cao độ mục tiêu -> lơ lửng (IsHovering), kích hoạt Trigger Shoot theo chu kỳ.
    ///   Clip Shoot gọi Animation Event TriggerShoot() ở frame bắn tơ và EndShoot() ở frame cuối.
    /// - Mất dấu Player sau returnToCeilingDelay -> thu dây leo lên trần (IsRetracting -> IsSleeping).
    /// - Sợi tơ dùng riêng 1 GameObject có SpriteRenderer (tự cấu hình Draw Mode = Tiled, Pivot Bottom-Center trên Prefab).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public class ShadowWeaver : EnemyBase
    {
        public enum WeaverState
        {
            SleepingOnCeiling = 0,
            Dropping = 1,
            Hovering = 2,
            Retracting = 3
        }

        [Header("Ambush & Hover Settings (GDD MEC-05)")]
        [SerializeField] private float dropSpeed = 15.0f;
        [Tooltip("Dừng cao hơn vị trí Y của Player bao nhiêu unit khi lao xuống phục kích.")]
        [SerializeField, Min(0f)] private float dropStopOffsetAbovePlayer = 0.8f;
        [Tooltip("Sau khi lao xuống điểm phục kích, nhện sẽ thu dây nhích lên cao hơn bao nhiêu unit để lơ lửng bắn tơ.")]
        [SerializeField, Min(0f)] private float postDropRiseHeight = 1.8f;
        [Tooltip("Tốc độ kéo dây nhích lên vị trí lơ lửng sau cú phục kích.")]
        [SerializeField, Min(0.1f)] private float postDropRiseSpeed = 5.5f;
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

        [Header("Animation")]
        [SerializeField] private Animator weaverAnimator;
        [SerializeField] private string isSleepingBoolName = "IsSleeping";
        [SerializeField] private string detectTriggerName = "Detect";
        [SerializeField] private string isHoveringBoolName = "IsHovering";
        [SerializeField] private string isRetractingBoolName = "IsRetracting";
        [SerializeField] private string shootTriggerName = "Shoot";

        [Header("Hitbox Colliders")]
        [Tooltip("Collider dùng cho các trạng thái bình thường (Idle / Hover / Shoot / Retract) — VD: CapsuleCollider2D gọn.")]
        [SerializeField] private Collider2D defaultBodyCollider;
        [Tooltip("Collider dùng riêng lúc đang Detect / Dropping (chân nhện dang rộng) — VD: CircleCollider2D.")]
        [SerializeField] private Collider2D dropBodyCollider;

        [Header("Ceiling Sensor & Silk Visual")]
        [Tooltip("BoxCollider2D (Is Trigger = true) kéo dài dọc xuống phía dưới nhện để phát hiện Player.")]
        [SerializeField] private BoxCollider2D ceilingSensor;
        [Tooltip("SpriteRenderer của GameObject sợi tơ riêng (tự cấu hình Draw Mode = Tiled, Pivot Top-Center trên Prefab).")]
        [SerializeField] private SpriteRenderer silkRenderer;
        [Tooltip("Độ lệch Y điểm cắm đầu dưới sợi tơ so với tâm ShadowWeaver (0 = cắm thẳng vào giữa thân, che sau Visuals).")]
        [SerializeField] private float silkBottomOffsetY = 0f;
        [SerializeField] private Transform firePoint;
        [SerializeField] private GameObject enemyProjectilePrefab;
        [SerializeField] private SoundData dropAmbushSFX;
        [SerializeField] private SoundData shootWebSFX;

        private Collider2D bodyCollider;
        private Transform playerTransform;
        private WeaverState currentState = WeaverState.SleepingOnCeiling;
        private Vector3 ceilingAnchorPos;
        private Vector3 silkAnchorWorldPos;
        private float targetDropY;
        private float hoverBaseY;
        private float targetHoverY;
        private float hoverTimer = 0f;
        private float shootTimer = 0f;
        private float lostPlayerTimer = 0f;
        private float nextContactDamageTime = 0f;
        private bool isShooting = false;

        public WeaverState CurrentState => currentState;

        private void Reset()
        {
            maxHealth = 1;
            currentHealth = 1;
            hasShadowShield = false;
        }

        protected override void Awake()
        {
            base.Awake();

            if (defaultBodyCollider == null)
            {
                defaultBodyCollider = GetComponent<CapsuleCollider2D>() as Collider2D ?? GetComponent<Collider2D>();
            }
            if (dropBodyCollider == defaultBodyCollider)
            {
                dropBodyCollider = null;
            }
            bodyCollider = defaultBodyCollider;

            ceilingAnchorPos = transform.position;
            if (silkRenderer != null)
            {
                silkAnchorWorldPos = silkRenderer.transform.position;
            }

            if (firePoint == null) firePoint = transform;
            if (weaverAnimator == null) weaverAnimator = GetComponentInChildren<Animator>();

            UpdateActiveCollider();
            SyncAnimatorState();
            UpdateSilkVisual();
        }

        private void Start()
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null) playerTransform = playerObj.transform;
        }

        private void Update()
        {
            if (isDead || isStunned) return;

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
            SetState(WeaverState.Dropping);
            SetAnimatorTriggerSafe(detectTriggerName);
            if (ceilingSensor != null) ceilingSensor.enabled = false;

            float desiredY = playerTransform != null
                ? playerTransform.position.y + dropStopOffsetAbovePlayer
                : (ceilingAnchorPos.y - maxDropDistance * 0.5f);
            float minAllowedY = ceilingAnchorPos.y - maxDropDistance;
            targetDropY = Mathf.Clamp(desiredY, minAllowedY, ceilingAnchorPos.y - 1.0f);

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
                targetHoverY = Mathf.Min(ceilingAnchorPos.y - 1.0f, pos.y + postDropRiseHeight);
                hoverTimer = 0f;
                lostPlayerTimer = 0f;
                shootTimer = hoverShootInterval * 0.5f;
                isShooting = false;
                SetState(WeaverState.Hovering);
            }
        }

        public void HoverAndShootWeb()
        {
            if (Mathf.Abs(hoverBaseY - targetHoverY) > 0.01f)
            {
                hoverBaseY = Mathf.MoveTowards(hoverBaseY, targetHoverY, postDropRiseSpeed * Time.deltaTime);
            }

            hoverTimer += Time.deltaTime;
            Vector3 pos = transform.position;
            pos.y = hoverBaseY + Mathf.Sin(hoverTimer * hoverFrequency) * hoverAmplitude;
            transform.position = pos;

            if (isShooting) return;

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
            if (Mathf.Abs(hoverBaseY - targetHoverY) > 0.15f) return;

            shootTimer += Time.deltaTime;
            if (shootTimer >= hoverShootInterval)
            {
                StartShoot();
            }
        }

        private void StartShoot()
        {
            isShooting = true;
            shootTimer = 0f;
            SetAnimatorTriggerSafe(shootTriggerName);
        }

        /// <summary>
        /// Gọi từ Animation Event tại đúng frame nhả tơ trong clip Shoot.
        /// </summary>
        public void TriggerShoot()
        {
            if (isDead || isStunned || currentState != WeaverState.Hovering) return;
            SpawnWebProjectile();
        }

        /// <summary>
        /// Gọi từ Animation Event ở frame cuối clip Shoot để kết thúc đòn bắn và đếm lại chu kỳ nghỉ.
        /// </summary>
        public void EndShoot()
        {
            isShooting = false;
            shootTimer = 0f;
        }

        private void StartRetractToCeiling()
        {
            isShooting = false;
            lostPlayerTimer = 0f;
            shootTimer = 0f;
            ResetAnimatorTriggerSafe(shootTriggerName);
            ResetAnimatorTriggerSafe(detectTriggerName);
            SetState(WeaverState.Retracting);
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
                SetState(WeaverState.SleepingOnCeiling);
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

        private void LateUpdate()
        {
            if (isDead) return;
            UpdateSilkVisual();
        }

        private void UpdateSilkVisual()
        {
            if (silkRenderer == null) return;

            float topY = silkAnchorWorldPos.y;
            float bottomY = transform.position.y + silkBottomOffsetY;
            float worldLength = Mathf.Max(0f, topY - bottomY);
            float scaleY = Mathf.Max(0.0001f, Mathf.Abs(silkRenderer.transform.lossyScale.y));
            float tiledHeight = worldLength / scaleY;

            bool shouldShow = tiledHeight > 0.01f;
            silkRenderer.enabled = shouldShow;

            if (shouldShow)
            {
                // Tự khớp theo Pivot của Sprite:
                // - Pivot Top-Center (1.0): SilkVisual đứng yên tuyệt đối tại silkAnchorWorldPos trên trần, chỉ tăng size.y hướng xuống tới tâm nhện.
                // - Pivot Center (0.5) hoặc Bottom (0.0): vẫn giữ mép trên khóa chặt ở trần và mép dưới bám sát thân nhện.
                float pivotNormY = 1f;
                if (silkRenderer.sprite != null && silkRenderer.sprite.rect.height > 0f)
                {
                    pivotNormY = silkRenderer.sprite.pivot.y / silkRenderer.sprite.rect.height;
                }

                Vector3 silkPos = silkAnchorWorldPos;
                silkPos.y = bottomY + pivotNormY * worldLength;
                silkRenderer.transform.position = silkPos;

                Vector2 size = silkRenderer.size;
                size.y = tiledHeight;
                silkRenderer.size = size;
            }
            else
            {
                silkRenderer.transform.position = silkAnchorWorldPos;
            }
        }

        private void SetState(WeaverState newState)
        {
            if (currentState == newState) return;
            currentState = newState;
            UpdateActiveCollider();
            SyncAnimatorState();
        }

        private void UpdateActiveCollider()
        {
            bool useDropCollider = currentState == WeaverState.Dropping && dropBodyCollider != null;

            if (defaultBodyCollider != null)
            {
                defaultBodyCollider.enabled = !useDropCollider;
            }

            if (dropBodyCollider != null)
            {
                dropBodyCollider.enabled = useDropCollider;
            }

            bodyCollider = useDropCollider
                ? dropBodyCollider
                : (defaultBodyCollider != null ? defaultBodyCollider : bodyCollider);
        }

        private void SyncAnimatorState()
        {
            SetAnimatorBoolSafe(isSleepingBoolName, currentState == WeaverState.SleepingOnCeiling);
            SetAnimatorBoolSafe(isHoveringBoolName, currentState == WeaverState.Hovering);
            SetAnimatorBoolSafe(isRetractingBoolName, currentState == WeaverState.Retracting);
        }

        private bool HasAnimatorParameter(string paramName, AnimatorControllerParameterType type)
        {
            if (weaverAnimator == null || weaverAnimator.runtimeAnimatorController == null || string.IsNullOrEmpty(paramName))
            {
                return false;
            }

            AnimatorControllerParameter[] parameters = weaverAnimator.parameters;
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
                weaverAnimator.SetBool(paramName, value);
            }
        }

        private void SetAnimatorTriggerSafe(string paramName)
        {
            if (HasAnimatorParameter(paramName, AnimatorControllerParameterType.Trigger))
            {
                weaverAnimator.SetTrigger(paramName);
            }
        }

        private void ResetAnimatorTriggerSafe(string paramName)
        {
            if (HasAnimatorParameter(paramName, AnimatorControllerParameterType.Trigger))
            {
                weaverAnimator.ResetTrigger(paramName);
            }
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
