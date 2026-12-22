using UnityEngine;
using CradleOfLight.Enemies.Base;

namespace CradleOfLight.Enemies.AI
{
    /// <summary>
    /// Stationary shadow turret mounted on walls/ceilings (LVL-01 Room 4).
    /// No shield (1-shot kill), fires thorn projectiles at 8.0 u/s every 2.5s.
    /// Driven purely by Animation Events like TutorialDarkCore:
    /// - Shooting.anim calls TriggerShoot() on the firing frame and EndShoot() on the final frame.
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

            // Uses Time.deltaTime (Game Time) so fire rate automatically slows by 90% during Bullet Time
            shootTimer += Time.deltaTime;
            if (shootTimer >= shootInterval)
            {
                StartShoot();
            }
        }

        /// <summary>
        /// Called by an Animation Event on the exact firing frame of the Shooting clip.
        /// </summary>
        public void TriggerShoot()
        {
            if (isDead || isStunned) return;
            SpawnProjectile();
        }

        /// <summary>
        /// Called by an Animation Event on the final frame of the Shooting clip to signal returning to Idle and starting the next rest cycle.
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
                Debug.Log($"[ShadowSpitter] {name} fired in direction {shootDir} (speed {projectileSpeed} u/s) - EnemyProjectile Prefab not assigned.");
                return;
            }

            GameObject proj = Instantiate(enemyProjectilePrefab, firePoint.position, Quaternion.identity);

            // Compatible with both EnemyProjectile.Initialize(Vector2, float) and standalone Rigidbody2D testing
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
