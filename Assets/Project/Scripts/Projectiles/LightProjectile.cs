using System;
using System.Collections.Generic;
using UnityEngine;
using CradleOfLight.Core;
using CradleOfLight.Core.Audio;
using CradleOfLight.Enemies.Bosses;
using CradleOfLight.Environment.Interfaces;
using CradleOfLight.Environment.Puzzles;
using WindZone = CradleOfLight.Environment.Puzzles.WindZone;

namespace CradleOfLight.Projectiles
{
    /// <summary>
    /// Light Projectile entity driven by Physics2D.CircleCast:
    /// reflects up to 3 times off MirrorSurface, explodes in a 1.5u AOE on the 4th hit (QA-PHY-01),
    /// cancels EnemyProjectile mid-air, bends inside WindZone, and supports Boran's Forge upgrades.
    /// </summary>
    [RequireComponent(typeof(CircleCollider2D))]
    public class LightProjectile : MonoBehaviour
    {
        [Header("Data Configuration")]
        [SerializeField] private ProjectileDataSO config;

        [Header("Collision Settings")]
        [SerializeField] private LayerMask hitMask;
        [SerializeField] private LayerMask aoeDamageMask;
        [SerializeField] private float surfaceSkinOffset = 0.02f;
        [SerializeField] private int maxBouncesPerStep = 4;

        [Header("Visuals & Audio")]
        [SerializeField] private ParticleSystem impactVFX;
        [SerializeField] private ParticleSystem explosionVFX;
        [SerializeField] private SoundData impactSFX;
        [SerializeField] private SoundData explosionSFX;

        private Vector2 moveDirection = Vector2.right;
        private int bounceCount;
        private bool isEmpowered;
        private bool hasRadiantBurst;
        private bool isInitialized;
        private bool isDestroyed;
        private bool hasHitValidTarget;
        private float elapsedLifeTime;

        private int mirrorSurfaceLayer;
        private int mirrorFrameLayer;
        private int enemyProjectileLayer;

        private readonly RaycastHit2D[] sweepHits = new RaycastHit2D[8];
        private readonly Collider2D[] aoeBuffer = new Collider2D[16];
        private readonly HashSet<IDamageable> aoeHitSet = new HashSet<IDamageable>();

        public ProjectileDataSO Config => config;
        public Vector2 MoveDirection => moveDirection;
        public int BounceCount => bounceCount;
        public bool IsEmpowered => isEmpowered;
        public bool HasRadiantBurst => hasRadiantBurst;

        public static event Action<LightProjectile> OnProjectileMissed;

        private void Awake()
        {
            CircleCollider2D col = GetComponent<CircleCollider2D>();
            col.isTrigger = true;
            if (config != null)
            {
                col.radius = config.circleCastRadius;
            }

            mirrorSurfaceLayer = LayerMask.NameToLayer("MirrorSurface");
            mirrorFrameLayer = LayerMask.NameToLayer("MirrorFrame");
            enemyProjectileLayer = LayerMask.NameToLayer("EnemyProjectile");

            EnsureDefaultLayerMasks();
        }

        private void OnEnable()
        {
            WindZone.OnProjectileWindDeflect += HandleWindDeflect;
        }

        private void OnDisable()
        {
            WindZone.OnProjectileWindDeflect -= HandleWindDeflect;
        }

        /// <summary>Initializes flight direction, SO config, and upgrade flags from PlayerCombat.</summary>
        public void Initialize(Vector2 dir, ProjectileDataSO cfg, bool empowered = false, bool burst = false)
        {
            if (cfg != null) config = cfg;

            moveDirection = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
            bounceCount = 0;
            isEmpowered = empowered;
            hasRadiantBurst = burst;
            elapsedLifeTime = 0f;
            hasHitValidTarget = false;
            isDestroyed = false;
            isInitialized = true;

            if (TryGetComponent<CircleCollider2D>(out var col) && config != null)
            {
                col.radius = config.circleCastRadius;
            }

            UpdateVisualRotation();
        }

        private void FixedUpdate()
        {
            if (isDestroyed) return;
            if (!isInitialized)
            {
                Initialize(transform.right, config, isEmpowered, hasRadiantBurst);
            }

            float maxLife = config != null ? config.lifeTime : 5.0f;
            elapsedLifeTime += Time.fixedDeltaTime;
            if (elapsedLifeTime >= maxLife)
            {
                DestroyProjectile(notifyMissIfUnused: true);
                return;
            }

            FixedUpdateSweep();
        }

        /// <summary>Sweeps Physics2D.CircleCast along each physics step to prevent tunneling through mirrors/walls.</summary>
        public void FixedUpdateSweep()
        {
            float speed = config != null ? config.baseSpeed : 16.0f;
            float castRadius = config != null ? config.circleCastRadius : 0.1f;
            float remainingDistance = speed * Time.fixedDeltaTime;

            ContactFilter2D filter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = hitMask,
                useTriggers = true
            };

            Vector2 currentPos = transform.position;
            int stepIterations = 0;

            while (remainingDistance > 0.0001f && !isDestroyed && stepIterations < maxBouncesPerStep)
            {
                stepIterations++;
                int hitCount = Physics2D.CircleCast(currentPos, castRadius, moveDirection, filter, sweepHits, remainingDistance);

                if (hitCount <= 0)
                {
                    currentPos += moveDirection * remainingDistance;
                    break;
                }

                RaycastHit2D validHit = FindFirstValidHit(hitCount);
                if (validHit.collider == null)
                {
                    currentPos += moveDirection * remainingDistance;
                    break;
                }

                // Move to the impact point
                float travelDist = Mathf.Max(0f, validHit.distance);
                currentPos += moveDirection * travelDist;
                transform.position = currentPos;
                remainingDistance = Mathf.Max(0f, remainingDistance - travelDist);

                bool shouldContinueAfterHit = ProcessHit(validHit, ref currentPos);
                if (!shouldContinueAfterHit)
                {
                    return;
                }
            }

            if (!isDestroyed)
            {
                transform.position = currentPos;
            }
        }

        /// <summary>Optically reflects off a mirror surface; explodes in a 1.5u AOE on the 4th hit (bounceCount >= maxBounceLimit).</summary>
        public void Reflect(Vector2 hitNormal)
        {
            int maxBounces = config != null ? config.maxBounceLimit : 3;

            if (bounceCount >= maxBounces)
            {
                Explode();
                return;
            }

            bounceCount++;
            moveDirection = Vector2.Reflect(moveDirection, hitNormal.normalized).normalized;
            UpdateVisualRotation();
        }

        /// <summary>Triggers an AOE explosion damaging all IDamageable targets within baseExplosionRadius (1.5u) and destroys the projectile.</summary>
        public void Explode()
        {
            ExplodeInternal(null);
        }

        /// <summary>Adds a deflection vector from WindZone (curving projectile trajectory with the wind).</summary>
        public void ApplyWindForce(Vector2 windDelta)
        {
            if (isDestroyed || windDelta.sqrMagnitude <= 0f) return;

            moveDirection = (moveDirection + windDelta).normalized;
            UpdateVisualRotation();
        }

        private bool ProcessHit(RaycastHit2D hit, ref Vector2 currentPos)
        {
            Collider2D hitCol = hit.collider;
            int hitLayer = hitCol.gameObject.layer;

            // 1. Mirror frame -> Absorbs projectile without reflection
            if (mirrorFrameLayer >= 0 && hitLayer == mirrorFrameLayer)
            {
                if (hasRadiantBurst) Explode();
                else DestroyProjectile(notifyMissIfUnused: true);
                return false;
            }

            // 2. Reflective mirror surface -> Reflects (i = r) or explodes on the 4th hit
            bool isMirrorSurface = (mirrorSurfaceLayer >= 0 && hitLayer == mirrorSurfaceLayer);
            ReflectionMirror mirror = isMirrorSurface
                ? hitCol.GetComponentInParent<ReflectionMirror>()
                : null;

            if (isMirrorSurface)
            {
                mirror?.OnProjectileHit(hit.point);
                currentPos = hit.point + hit.normal * (GetCastRadius() + surfaceSkinOffset);
                transform.position = currentPos;

                Reflect(hit.normal);
                return !isDestroyed;
            }

            // 3. Enemy projectile -> Neutralizes enemy shot mid-air
            if (enemyProjectileLayer >= 0 && hitLayer == enemyProjectileLayer)
            {
                hasHitValidTarget = true;
                hitCol.SendMessage("CancelByLight", SendMessageOptions.DontRequireReceiver);
                Destroy(hitCol.gameObject);

                if (hasRadiantBurst) Explode();
                else DestroyProjectile(notifyMissIfUnused: false);
                return false;
            }

            // 3.5. Shielded WindCoreBoss -> Deflects/reflects projectile right back without taking damage
            WindCoreBoss windBoss = hitCol.GetComponent<WindCoreBoss>() ?? hitCol.GetComponentInParent<WindCoreBoss>();
            if (windBoss != null && windBoss.ShouldDeflectProjectile())
            {
                hasHitValidTarget = true;
                windBoss.OnProjectileDeflected(hit.point);
                currentPos = hit.point + hit.normal * (GetCastRadius() + surfaceSkinOffset);
                transform.position = currentPos;

                Reflect(hit.normal);
                return !isDestroyed;
            }

            // 4. Damageable / activatable target (EnemyBase, BossBase, EnergyPylon, RadiantBloom, ShadowCage)
            IDamageable damageable = hitCol.GetComponent<IDamageable>() ?? hitCol.GetComponentInParent<IDamageable>();
            if (damageable != null)
            {
                hasHitValidTarget = true;
                damageable.TakeDamage(GetDamageAmount());

                if (hasRadiantBurst) ExplodeInternal(damageable);
                else DestroyProjectile(notifyMissIfUnused: false);
                return false;
            }

            // 5. Solid terrain / obstacle (ignores other triggers that are not IDamageable/Mirror/EnemyProjectile)
            if (hitCol.isTrigger)
            {
                currentPos += moveDirection * surfaceSkinOffset;
                return true;
            }

            if (hasRadiantBurst) Explode();
            else DestroyProjectile(notifyMissIfUnused: true);
            return false;
        }

        private void ExplodeInternal(IDamageable alreadyDamagedTarget)
        {
            if (isDestroyed) return;

            float radius = config != null ? config.baseExplosionRadius : 1.5f;
            int damage = GetDamageAmount();

            ContactFilter2D filter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = aoeDamageMask,
                useTriggers = true
            };

            aoeHitSet.Clear();
            if (alreadyDamagedTarget != null)
            {
                aoeHitSet.Add(alreadyDamagedTarget);
            }

            int count = Physics2D.OverlapCircle(transform.position, radius, filter, aoeBuffer);
            for (int i = 0; i < count; i++)
            {
                Collider2D col = aoeBuffer[i];
                if (col == null || col.gameObject == gameObject) continue;
                if (col.CompareTag("Player")) continue;

                IDamageable target = col.GetComponent<IDamageable>() ?? col.GetComponentInParent<IDamageable>();
                if (target != null && aoeHitSet.Add(target))
                {
                    hasHitValidTarget = true;
                    target.TakeDamage(damage);
                }
            }

            SpawnDetachedVFX(explosionVFX);
            AudioManager.Instance?.PlaySFX(explosionSFX, transform.position);

            DestroyProjectile(notifyMissIfUnused: !hasHitValidTarget, playImpactEffects: false);
        }

        private void DestroyProjectile(bool notifyMissIfUnused, bool playImpactEffects = true)
        {
            if (isDestroyed) return;
            isDestroyed = true;

            if (playImpactEffects)
            {
                SpawnDetachedVFX(impactVFX);
                AudioManager.Instance?.PlaySFX(impactSFX, transform.position);
            }

            if (notifyMissIfUnused && !hasHitValidTarget)
            {
                OnProjectileMissed?.Invoke(this);
            }

            Destroy(gameObject);
        }

        private RaycastHit2D FindFirstValidHit(int hitCount)
        {
            int bestIndex = -1;
            float bestDist = float.MaxValue;

            for (int i = 0; i < hitCount; i++)
            {
                Collider2D col = sweepHits[i].collider;
                if (col == null || col.gameObject == gameObject) continue;
                if (col.CompareTag("Player")) continue;

                // Ignore unrelated trigger zones (RoomController, WindZone, CheckpointAltar...)
                if (col.isTrigger)
                {
                    int layer = col.gameObject.layer;
                    bool isSpecialTrigger =
                        (mirrorSurfaceLayer >= 0 && layer == mirrorSurfaceLayer) ||
                        (mirrorFrameLayer >= 0 && layer == mirrorFrameLayer) ||
                        (enemyProjectileLayer >= 0 && layer == enemyProjectileLayer) ||
                        col.GetComponent<IDamageable>() != null ||
                        col.GetComponentInParent<IDamageable>() != null;

                    if (!isSpecialTrigger) continue;
                }

                if (sweepHits[i].distance < bestDist)
                {
                    bestDist = sweepHits[i].distance;
                    bestIndex = i;
                }
            }

            return bestIndex >= 0 ? sweepHits[bestIndex] : default;
        }

        private void HandleWindDeflect(GameObject projectileObj, Vector2 windDelta)
        {
            if (projectileObj != gameObject) return;
            ApplyWindForce(windDelta);
        }

        private int GetDamageAmount()
        {
            if (config == null) return isEmpowered ? 2 : 1;
            return isEmpowered ? config.empoweredDamage : config.baseDamage;
        }

        private float GetCastRadius()
        {
            return config != null ? config.circleCastRadius : 0.1f;
        }

        private void UpdateVisualRotation()
        {
            float angle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }

        private void SpawnDetachedVFX(ParticleSystem vfx)
        {
            if (vfx == null) return;
            vfx.transform.SetParent(null);
            vfx.Play();
            Destroy(vfx.gameObject, vfx.main.duration + vfx.main.startLifetime.constantMax + 0.25f);
        }

        private void EnsureDefaultLayerMasks()
        {
            if (hitMask.value == 0)
            {
                hitMask = LayerMask.GetMask(
                    "Default",
                    "Ground",
                    "Enemy",
                    "EnemyProjectile",
                    "MirrorSurface",
                    "MirrorFrame",
                    "Interactable"
                );
            }

            if (aoeDamageMask.value == 0)
            {
                aoeDamageMask = LayerMask.GetMask("Default", "Enemy", "Interactable", "Ground");
            }
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            float radius = config != null ? config.baseExplosionRadius : 1.5f;
            Gizmos.color = new Color(1f, 0.85f, 0.3f, 0.45f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }
#endif
    }
}
