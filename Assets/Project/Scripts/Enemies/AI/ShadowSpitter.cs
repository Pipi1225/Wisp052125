using UnityEngine;
using CradleOfLight.Enemies.Base;

namespace CradleOfLight.Enemies.AI
{
    /// <summary>
    /// Pháo đài bóng tối cố định trên vách/trần (LVL-01 Phòng 4).
    /// Không khiên (1 đạn chết), bắn tia gai 8.0 u/s mỗi 2.5s.
    /// Hoạt động thuần Animation Event giống TutorialDarkCore:
    /// - Shooting.anim gọi TriggerShoot() ở frame bắn đạn và EndShoot() ở frame cuối clip.
    /// </summary>
    public class ShadowSpitter : EnemyBase
    {
        [Header("Spitter Attack Settings")]
        [SerializeField] private float shootInterval = 2.5f;
        [SerializeField] private float projectileSpeed = 8.0f;
        [SerializeField] private float detectRange = 12.0f;
        [SerializeField] private bool aimAtPlayer = true;
        [SerializeField] private Transform firePoint;
        [SerializeField] private GameObject enemyProjectilePrefab;

        [Header("Animation")]
        [SerializeField] private Animator spitterAnimator;
        [SerializeField] private string shootTriggerName = "Shoot";

        private float shootTimer = 0f;
        private bool isShooting = false;
        private Transform playerTransform;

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
            if (firePoint == null) firePoint = transform;
            if (spitterAnimator == null) spitterAnimator = GetComponentInChildren<Animator>();
        }

        private void Start()
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null) playerTransform = playerObj.transform;
        }

        private void Update()
        {
            if (isDead || isStunned) return;

            FireThornCycle();
        }

        public void FireThornCycle()
        {
            if (isShooting) return;

            if (playerTransform != null)
            {
                float dist = Vector2.Distance(transform.position, playerTransform.position);
                if (dist > detectRange) return;
            }

            // Dùng Time.deltaTime (Game Time) để tốc độ bắn tự chậm 90% trong Bullet Time
            shootTimer += Time.deltaTime;
            if (shootTimer >= shootInterval)
            {
                StartShoot();
            }
        }

        /// <summary>
        /// Gọi từ Animation Event tại đúng frame khai hỏa trong clip Shooting.
        /// </summary>
        public void TriggerShoot()
        {
            if (isDead || isStunned) return;
            SpawnProjectile();
        }

        /// <summary>
        /// Gọi từ Animation Event tại frame cuối clip Shooting để báo đã về Idle và bắt đầu đếm chu kỳ nghỉ mới.
        /// </summary>
        public void EndShoot()
        {
            isShooting = false;
            shootTimer = 0f;
        }

        private void StartShoot()
        {
            isShooting = true;
            shootTimer = 0f;
            SetAnimatorTriggerSafe(shootTriggerName);
        }

        private bool HasAnimatorTrigger(string paramName)
        {
            if (spitterAnimator == null || spitterAnimator.runtimeAnimatorController == null || string.IsNullOrEmpty(paramName))
            {
                return false;
            }

            AnimatorControllerParameter[] parameters = spitterAnimator.parameters;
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
                spitterAnimator.SetTrigger(paramName);
            }
        }

        [ContextMenu("Test: Fire Single Thorn")]
        private void SpawnProjectile()
        {
            Vector2 shootDir = firePoint.right;
            if (aimAtPlayer && playerTransform != null)
            {
                shootDir = ((Vector2)(playerTransform.position - firePoint.position)).normalized;
            }

            if (enemyProjectilePrefab == null)
            {
                Debug.Log($"[ShadowSpitter] {name} khai hỏa hướng {shootDir} (tốc độ {projectileSpeed} u/s) - Chưa gán Prefab EnemyProjectile.");
                return;
            }

            GameObject proj = Instantiate(enemyProjectilePrefab, firePoint.position, Quaternion.identity);

            // Tương thích cả EnemyProjectile.Initialize(Vector2, float) của Huy lẫn test độc lập qua Rigidbody2D
            proj.SendMessage("Initialize", new object[] { shootDir, projectileSpeed }, SendMessageOptions.DontRequireReceiver);
            if (proj.TryGetComponent<Rigidbody2D>(out var rb))
            {
                rb.linearVelocity = shootDir * projectileSpeed;
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.35f, 0.35f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, detectRange);
        }
    }
}
