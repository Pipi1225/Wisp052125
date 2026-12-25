using System;
using System.Collections;
using UnityEngine;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Environment.Interfaces;
using CradleOfLight.Projectiles;

namespace CradleOfLight.Enemies.Base
{
    /// <summary>
    /// Base class for all shadow enemies and Bosses (schema_design.md 2.7.1).
    /// </summary>
    public abstract class EnemyBase : MonoBehaviour, IDamageable
    {
        [Header("Persistence")]
        [Tooltip("If enabled, this enemy stays permanently defeated across scene transitions and save loads.")]
        [SerializeField] protected bool persistDefeat = true;
        [Tooltip("Optional manual ID. Leave empty to auto-generate a stable ID from Scene + Name + Spawn Position.")]
        [SerializeField] private string customEnemyID = "";

        [Header("Base Stats")]
        [SerializeField] protected int maxHealth = 2;
        [SerializeField] protected int currentHealth = 2;
        [SerializeField] protected bool hasShadowShield = true;
        [SerializeField] protected float stunDuration = 1.5f;

        [Header("Loot (1-3 Light Shards)")]
        [SerializeField] protected GameObject lightShardPrefab;
        [SerializeField] protected int minShards = 1;
        [SerializeField] protected int maxShards = 3;

        [Header("Visuals & VFX")]
        [SerializeField] protected GameObject shadowShieldVisual;
        [SerializeField] protected SpriteRenderer bodyRenderer;
        [SerializeField] protected Color hitFlashColor = Color.white;
        [SerializeField] protected ParticleSystem shieldBreakVFX;
        [SerializeField] protected ParticleSystem deathVFX;

        protected bool isStunned = false;
        protected bool isDead = false;
        protected string resolvedEnemyID;
        private Coroutine stunRoutine;
        private Coroutine flashRoutine;
        private Color originalColor = Color.white;

        protected virtual bool UseEnemyIDPersistence => persistDefeat;

        public int CurrentHealth => currentHealth;
        public int MaxHealth => maxHealth;
        public bool HasShadowShield => hasShadowShield;
        public bool IsStunned => isStunned;
        public bool IsDead => isDead;

        public event Action<EnemyBase> OnEnemyDied;

        protected virtual void Awake()
        {
            resolvedEnemyID = BuildEnemyPersistenceID();

            if (UseEnemyIDPersistence &&
                SaveManager.Instance != null &&
                SaveManager.Instance.WorldState != null &&
                SaveManager.Instance.WorldState.IsEnemyDefeated(resolvedEnemyID))
            {
                isDead = true;
                gameObject.SetActive(false);
                return;
            }

            currentHealth = maxHealth;
            if (bodyRenderer == null) bodyRenderer = GetComponentInChildren<SpriteRenderer>();
            if (bodyRenderer != null) originalColor = bodyRenderer.color;
            if (shadowShieldVisual != null) shadowShieldVisual.SetActive(hasShadowShield);
        }

        private string BuildEnemyPersistenceID()
        {
            if (!string.IsNullOrWhiteSpace(customEnemyID)) return customEnemyID.Trim();
            Vector3 pos = transform.position;
            return $"{gameObject.scene.name}_{gameObject.name}_{Mathf.RoundToInt(pos.x * 10f)}_{Mathf.RoundToInt(pos.y * 10f)}";
        }

        [ContextMenu("Test: Take 1 Damage (Normal Shot)")]
        private void TestTake1Damage() => TakeDamage(1);

        [ContextMenu("Test: Take 2 Damage (Empowered Light)")]
        private void TestTake2Damage() => TakeDamage(2);

        public virtual void TakeDamage(int amount)
        {
            if (isDead) return;
            int dmg = Mathf.Max(1, amount);

            if (hasShadowShield)
            {
                BreakShield();
            }

            currentHealth = Mathf.Max(0, currentHealth - dmg);
            TriggerHitFlash();

            if (currentHealth <= 0)
            {
                Die();
            }
        }

        public virtual void BreakShield()
        {
            if (!hasShadowShield) return;

            hasShadowShield = false;
            if (shadowShieldVisual != null) shadowShieldVisual.SetActive(false);
            if (shieldBreakVFX != null) shieldBreakVFX.Play();

            ApplyStun(stunDuration);
            Debug.Log($"[EnemyBase] {name} Shadow Shield broken -> Stunned for {stunDuration}s!");
        }

        public void ApplyStun(float dur)
        {
            if (isDead || dur <= 0f) return;
            if (stunRoutine != null) StopCoroutine(stunRoutine);
            stunRoutine = StartCoroutine(StunRoutine(dur));
        }

        private IEnumerator StunRoutine(float dur)
        {
            isStunned = true;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
            isStunned = false;
            stunRoutine = null;
        }

        protected virtual void Die()
        {
            if (isDead) return;
            isDead = true;

            if (UseEnemyIDPersistence &&
                SaveManager.Instance != null &&
                SaveManager.Instance.WorldState != null)
            {
                SaveManager.Instance.WorldState.RegisterEnemyDefeated(resolvedEnemyID);
            }

            if (deathVFX != null)
            {
                deathVFX.transform.SetParent(null);
                deathVFX.Play();
            }

            DropLoot();
            OnEnemyDied?.Invoke(this);
            Debug.Log($"[EnemyBase] {name} was defeated!");
            Destroy(gameObject);
        }

        protected void DropLoot()
        {
            if (lightShardPrefab == null || maxShards <= 0) return;

            int count = UnityEngine.Random.Range(minShards, maxShards + 1);
            for (int i = 0; i < count; i++)
            {
                Vector3 offset = new Vector3(UnityEngine.Random.Range(-0.4f, 0.4f), UnityEngine.Random.Range(0.1f, 0.5f), 0f);
                GameObject shard = Instantiate(lightShardPrefab, transform.position + offset, Quaternion.identity);
                if (shard.TryGetComponent<LightShardPickup>(out var pickup))
                {
                    pickup.MarkAsRuntimeDrop();
                }
                if (shard.TryGetComponent<Rigidbody2D>(out var rb))
                {
                    rb.AddForce(new Vector2(UnityEngine.Random.Range(-2f, 2f), UnityEngine.Random.Range(2.5f, 4.5f)), ForceMode2D.Impulse);
                }
            }
        }

        private void TriggerHitFlash()
        {
            if (bodyRenderer == null) return;
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(HitFlashRoutine());
        }

        private IEnumerator HitFlashRoutine()
        {
            bodyRenderer.color = hitFlashColor;
            yield return new WaitForSeconds(0.1f);
            if (bodyRenderer != null) bodyRenderer.color = originalColor;
        }
    }
}
