using System;
using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.Environment.Interfaces;
using CradleOfLight.Player;

namespace CradleOfLight.Projectiles
{
    /// <summary>
    /// Enemy shadow thorn/web projectile (ShadowSlime 6 u/s, ShadowSpitter 8 u/s, ShadowWeaver).
    /// Instantly neutralized into light particles on collision with LightProjectile (CancelByLight).
    /// </summary>
    [RequireComponent(typeof(CircleCollider2D))]
    public class EnemyProjectile : MonoBehaviour
    {
        [Header("Ballistics & Damage")]
        [SerializeField, Min(0.1f)] private float speed = 6.0f;
        [SerializeField] private Vector2 direction = Vector2.left;
        [SerializeField, Min(0f)] private float gravity = 0f;
        [SerializeField] private bool rotateToVelocity = true;
        [SerializeField, Min(1)] private int damageAmount = 1;
        [SerializeField, Min(0.1f)] private float lifeTime = 6.0f;

        [Header("Collision Settings")]
        [SerializeField] private LayerMask solidObstacleMask;

        [Header("Visuals & Audio (Optional)")]
        [SerializeField] private ParticleSystem cancelByLightVFX;
        [SerializeField] private ParticleSystem impactVFX;
        [SerializeField] private SoundData cancelSFX;
        [SerializeField] private SoundData hitSFX;

        private Rigidbody2D rb;
        private Vector2 currentVelocity;
        private bool useParabolicArc;
        private float elapsedLifeTime;
        private bool isDestroyed;

        public float Speed => speed;
        public Vector2 Direction => direction;

        private void Awake()
        {
            CircleCollider2D col = GetComponent<CircleCollider2D>();
            col.isTrigger = true;

            rb = GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.gravityScale = 0f;
                rb.freezeRotation = true;
            }

            if (solidObstacleMask.value == 0)
            {
                solidObstacleMask = LayerMask.GetMask("Ground", "MirrorSurface", "MirrorFrame");
            }
        }

        private void Start()
        {
            if (currentVelocity.sqrMagnitude < 0.0001f && direction.sqrMagnitude > 0.0001f)
            {
                direction = direction.normalized;
                currentVelocity = direction * speed;
                useParabolicArc = gravity > 0.001f;
                ApplyVelocityAndRotation();
            }
        }

        private void FixedUpdate()
        {
            if (isDestroyed) return;

            elapsedLifeTime += Time.fixedDeltaTime;
            if (elapsedLifeTime >= lifeTime)
            {
                DestroySelf(null, null);
                return;
            }

            if (useParabolicArc)
            {
                currentVelocity.y -= gravity * Time.fixedDeltaTime;
                if (currentVelocity.sqrMagnitude > 0.0001f)
                {
                    direction = currentVelocity.normalized;
                    if (rotateToVelocity)
                    {
                        float angle = Mathf.Atan2(currentVelocity.y, currentVelocity.x) * Mathf.Rad2Deg;
                        transform.rotation = Quaternion.Euler(0f, 0f, angle);
                    }
                }

                if (rb != null)
                {
                    rb.linearVelocity = currentVelocity;
                }
                else
                {
                    transform.position += (Vector3)(currentVelocity * Time.fixedDeltaTime);
                }
                return;
            }

            if (rb != null)
            {
                rb.linearVelocity = direction * speed;
            }
            else
            {
                transform.position += (Vector3)(direction * (speed * Time.fixedDeltaTime));
            }
        }

        /// <summary>
        /// Single entry point named Initialize for Unity SendMessage from ShadowSpitter
        /// (Unity SendMessage does not support overloaded method names, so the 2-parameter overload is provided as an extension method below).
        /// </summary>
        public void Initialize(object[] args)
        {
            if (args == null || args.Length < 2) return;

            Vector2 dir = args[0] is Vector2 v ? v : Vector2.left;
            float spd = Convert.ToSingle(args[1]);
            Setup(dir, spd);
        }

        /// <summary>Initializes flight direction and standard speed (straight flight: Spitter 8 u/s, Weaver).</summary>
        public void Setup(Vector2 dir, float spd)
        {
            direction = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.left;
            speed = Mathf.Max(0.1f, spd);
            gravity = 0f;
            useParabolicArc = false;
            currentVelocity = direction * speed;
            elapsedLifeTime = 0f;
            isDestroyed = false;

            ApplyVelocityAndRotation();
        }

        /// <summary>Initializes a projectile moving along a parabolic arc (lobbed upward then falling, used by ShadowSlime).</summary>
        public void SetupParabolic(Vector2 initialVelocity, float arcGravity, bool alignRotation = false)
        {
            currentVelocity = initialVelocity;
            speed = Mathf.Max(0.1f, initialVelocity.magnitude);
            direction = initialVelocity.sqrMagnitude > 0.0001f ? initialVelocity.normalized : Vector2.up;
            gravity = Mathf.Max(0f, arcGravity);
            useParabolicArc = gravity > 0.001f;
            rotateToVelocity = alignRotation;
            elapsedLifeTime = 0f;
            isDestroyed = false;

            ApplyVelocityAndRotation();
        }

        /// <summary>Called by LightProjectile when a light shot cancels out a shadow projectile mid-air.</summary>
        public void CancelByLight()
        {
            if (isDestroyed) return;
            DestroySelf(cancelByLightVFX, cancelSFX);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (isDestroyed || other == null) return;

            // Hit the Wisp -> deal 1 damage with source position for knockback
            if (other.CompareTag("Player"))
            {
                if (other.TryGetComponent<PlayerStats>(out var stats))
                {
                    stats.TakeDamage(damageAmount, transform.position);
                }
                else if (other.TryGetComponent<IDamageable>(out var damageable))
                {
                    damageable.TakeDamage(damageAmount);
                }

                DestroySelf(impactVFX, hitSFX);
                return;
            }

            // Hit solid terrain / mirror -> dissipate
            if (!other.isTrigger && (solidObstacleMask.value & (1 << other.gameObject.layer)) != 0)
            {
                DestroySelf(impactVFX, hitSFX);
            }
        }

        private void ApplyVelocityAndRotation()
        {
            Vector2 vel = useParabolicArc ? currentVelocity : direction * speed;
            if (rotateToVelocity && vel.sqrMagnitude > 0.0001f)
            {
                float angle = Mathf.Atan2(vel.y, vel.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0f, 0f, angle);
            }
            else if (!rotateToVelocity)
            {
                transform.rotation = Quaternion.identity;
            }

            if (rb != null)
            {
                rb.linearVelocity = vel;
            }
        }

        private void DestroySelf(ParticleSystem vfx, SoundData sfx)
        {
            if (isDestroyed) return;
            isDestroyed = true;

            if (vfx != null)
            {
                vfx.transform.SetParent(null);
                vfx.Play();
                Destroy(vfx.gameObject, vfx.main.duration + vfx.main.startLifetime.constantMax + 0.25f);
            }

            AudioManager.Instance?.PlaySFX(sfx, transform.position);
            Destroy(gameObject);
        }
    }

    public static class EnemyProjectileExtensions
    {
        /// <summary>Preserves the direct C# call syntax enemyProjectile.Initialize(dir, speed).</summary>
        public static void Initialize(this EnemyProjectile projectile, Vector2 dir, float spd)
        {
            if (projectile != null)
            {
                projectile.Setup(dir, spd);
            }
        }
    }
}
