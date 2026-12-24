using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.Player;

namespace CradleOfLight.Enemies.Bosses
{
    /// <summary>
    /// Sky-falling porcelain shell shard launched by WindCoreBoss during its Attack state:
    /// 1. Appears high above the Player and smoothly fades alpha from 0 -> 255 (telegraph window).
    /// 2. Plunges straight down, dealing 1 HP on contact with the Player.
    /// 3. On touching Ground, embeds slightly into the floor, stops, holds briefly, and dissolves away (alpha 255 -> 0).
    /// 4. Supports CancelByLight() while airborne if placed on the EnemyProjectile layer.
    /// </summary>
    public class WindCoreShardProjectile : MonoBehaviour
    {
        private enum ShardState
        {
            FadingIn,
            Falling,
            Embedding,
            GroundedDissolving
        }

        [Header("Fall & Fade-In Settings")]
        [SerializeField, Min(0.05f)] private float fadeInDuration = 0.45f;
        [SerializeField, Min(1f)] private float fallSpeed = 13.0f;
        [SerializeField, Min(1)] private int damageAmount = 1;
        [Tooltip("If false, the shard pierces through the Player (damaging once) and keeps falling until it embeds into Ground.")]
        [SerializeField] private bool destroyOnPlayerHit = false;
        [SerializeField, Min(0.5f)] private float maxAirborneLifeTime = 6.0f;

        [Header("Ground Embed & Dissolve")]
        [Tooltip("How far (in world units) the shard sinks into the ground after impact before stopping.")]
        [SerializeField, Min(0f)] private float groundEmbedDepth = 0.28f;
        [Tooltip("Duration (seconds) of the brief sink-in motion into the ground.")]
        [SerializeField, Min(0.01f)] private float groundEmbedDuration = 0.07f;
        [Tooltip("How long the shard stays stuck in the ground before starting to dissolve.")]
        [SerializeField, Min(0f)] private float groundStickHoldDuration = 0.45f;
        [Tooltip("Duration (seconds) for the embedded shard to fade out and dissolve (alpha 255 -> 0).")]
        [SerializeField, Min(0.05f)] private float groundDissolveDuration = 0.75f;

        [Header("Collision & References")]
        [SerializeField] private LayerMask groundObstacleMask;
        [SerializeField] private SpriteRenderer shardRenderer;
        [SerializeField] private Collider2D shardCollider;
        [SerializeField] private ParticleSystem impactVFX;
        [SerializeField] private ParticleSystem groundEmbedVFX;
        [SerializeField] private ParticleSystem cancelByLightVFX;
        [SerializeField] private SoundData appearSFX;
        [SerializeField] private SoundData impactSFX;
        [SerializeField] private SoundData groundEmbedSFX;
        [SerializeField] private SoundData cancelSFX;

        private Color baseColor = Color.white;
        private ShardState currentState = ShardState.FadingIn;
        private Vector3 embedStartPos;
        private Vector3 embedTargetPos;
        private float stateElapsed;
        private float airborneElapsed;
        private bool hasDamagedPlayer;
        private bool isDestroyed;

        private void Awake()
        {
            if (shardRenderer == null) shardRenderer = GetComponentInChildren<SpriteRenderer>();
            if (shardCollider == null) shardCollider = GetComponent<Collider2D>();

            if (groundObstacleMask.value == 0)
            {
                groundObstacleMask = LayerMask.GetMask("Ground");
            }

            if (shardRenderer != null)
            {
                baseColor = shardRenderer.color;
                SetSpriteAlpha(0f);
            }

            if (shardCollider != null)
            {
                shardCollider.enabled = false;
            }
        }

        private void Start()
        {
            AudioManager.Instance?.PlaySFX(appearSFX, transform.position);
        }

        /// <summary>Configures custom fade-in telegraph duration and downward fall speed (e.g., faster in Phase 2).</summary>
        public void Configure(float customFadeInDuration, float customFallSpeed)
        {
            fadeInDuration = Mathf.Max(0.05f, customFadeInDuration);
            fallSpeed = Mathf.Max(1f, customFallSpeed);
        }

        private void Update()
        {
            if (isDestroyed) return;

            switch (currentState)
            {
                case ShardState.FadingIn:
                    airborneElapsed += Time.deltaTime;
                    stateElapsed += Time.deltaTime;
                    float fadeInT = Mathf.Clamp01(stateElapsed / Mathf.Max(0.01f, fadeInDuration));
                    SetSpriteAlpha(fadeInT);

                    if (fadeInT >= 1f)
                    {
                        currentState = ShardState.Falling;
                        stateElapsed = 0f;
                        if (shardCollider != null) shardCollider.enabled = true;
                    }
                    break;

                case ShardState.Falling:
                    airborneElapsed += Time.deltaTime;
                    if (airborneElapsed >= maxAirborneLifeTime)
                    {
                        DestroySelf(null, null);
                        return;
                    }
                    transform.position += Vector3.down * (fallSpeed * Time.deltaTime);
                    break;

                case ShardState.Embedding:
                    stateElapsed += Time.deltaTime;
                    float embedT = Mathf.Clamp01(stateElapsed / Mathf.Max(0.01f, groundEmbedDuration));
                    float easedEmbed = 1f - Mathf.Pow(1f - embedT, 2f);
                    transform.position = Vector3.Lerp(embedStartPos, embedTargetPos, easedEmbed);

                    if (embedT >= 1f)
                    {
                        transform.position = embedTargetPos;
                        currentState = ShardState.GroundedDissolving;
                        stateElapsed = 0f;
                    }
                    break;

                case ShardState.GroundedDissolving:
                    stateElapsed += Time.deltaTime;
                    if (stateElapsed < groundStickHoldDuration) return;

                    float dissolveElapsed = stateElapsed - groundStickHoldDuration;
                    float dissolveT = Mathf.Clamp01(dissolveElapsed / Mathf.Max(0.01f, groundDissolveDuration));
                    SetSpriteAlpha(1f - dissolveT);

                    if (dissolveT >= 1f)
                    {
                        DestroySelf(null, null);
                    }
                    break;
            }
        }

        /// <summary>Invoked by LightProjectile if this shard is placed on the EnemyProjectile layer.</summary>
        public void CancelByLight()
        {
            if (isDestroyed || currentState == ShardState.Embedding || currentState == ShardState.GroundedDissolving) return;
            DestroySelf(cancelByLightVFX != null ? cancelByLightVFX : impactVFX, cancelSFX);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (isDestroyed || currentState != ShardState.Falling || other == null) return;

            if (other.CompareTag("Player"))
            {
                if (hasDamagedPlayer) return;
                hasDamagedPlayer = true;

                if (other.TryGetComponent<PlayerStats>(out var stats))
                {
                    stats.TakeDamage(damageAmount, transform.position);
                }

                if (destroyOnPlayerHit)
                {
                    DestroySelf(impactVFX, impactSFX);
                }
                else
                {
                    if (impactVFX != null) impactVFX.Play();
                    AudioManager.Instance?.PlaySFX(impactSFX, transform.position);
                }
                return;
            }

            if (!other.isTrigger && (groundObstacleMask.value & (1 << other.gameObject.layer)) != 0)
            {
                BeginGroundEmbed();
            }
        }

        private void BeginGroundEmbed()
        {
            currentState = ShardState.Embedding;
            stateElapsed = 0f;
            embedStartPos = transform.position;
            embedTargetPos = embedStartPos + Vector3.down * groundEmbedDepth;

            if (shardCollider != null)
            {
                shardCollider.enabled = false;
            }

            if (groundEmbedVFX != null)
            {
                groundEmbedVFX.Play();
            }

            SoundData sfx = groundEmbedSFX != null ? groundEmbedSFX : impactSFX;
            AudioManager.Instance?.PlaySFX(sfx, transform.position);
        }

        private void SetSpriteAlpha(float normalizedAlpha)
        {
            if (shardRenderer == null) return;
            Color c = baseColor;
            c.a = baseColor.a * Mathf.Clamp01(normalizedAlpha);
            shardRenderer.color = c;
        }

        private void DestroySelf(ParticleSystem vfx, SoundData sfx)
        {
            if (isDestroyed) return;
            isDestroyed = true;

            if (vfx != null)
            {
                vfx.transform.SetParent(null, true);
                vfx.Play();
                Destroy(vfx.gameObject, vfx.main.duration + vfx.main.startLifetime.constantMax + 0.25f);
            }

            AudioManager.Instance?.PlaySFX(sfx, transform.position);
            Destroy(gameObject);
        }
    }
}
