using System;
using System.Collections;
using UnityEngine;
using CradleOfLight.Core;
using CradleOfLight.Core.Audio;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Environment.Hazards;
using CradleOfLight.Environment.Interactables;
using CradleOfLight.Environment.Interfaces;
using CradleOfLight.UI;

namespace CradleOfLight.Player
{
    /// <summary>
    /// Manages health (3 HP Campaign / 3 Lives Survival), Mana (100-200),
    /// Light Shards (0-999), 1.5s i-frames, 0.2s knockback, and safe respawn coordinates.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerStats : MonoBehaviour, IDamageable
    {
        public const int MaxLightShardsCap = 999;

        [Header("Health & Mana")]
        [SerializeField] private int maxHealth = 3;
        [SerializeField] private int currentHealth = 3;
        [SerializeField] private float maxMana = 100.0f;
        [SerializeField] private float currentMana = 100.0f;

        [Header("Currency")]
        [SerializeField, Range(0, MaxLightShardsCap)] private int lightShards = 0;

        [Header("Damage Feedback & I-Frames")]
        [SerializeField] private float iFrameDuration = 1.5f;
        [SerializeField] private float knockbackDuration = 0.2f;
        [SerializeField] private float respawnControlDelay = 0.15f;
        [SerializeField] private Vector2 knockbackVelocity = new Vector2(6.5f, 5.5f);
        [SerializeField] private float flashInterval = 0.1f;

        [Header("References")]
        [SerializeField] private PlayerMovement movement;
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Color damageFlashColor = new Color(1f, 0.85f, 0.85f, 0.45f);

        [Header("Audio")]
        [SerializeField] private SoundData damageSFX;
        [SerializeField] private SoundData shardPickupSFX;
        [SerializeField] private SoundData lowManaSFX;

        private Rigidbody2D rb;
        private HUDController cachedHud;

        private bool isInvulnerable;
        private bool isDead;
        private Vector2 lastSafeGroundedPos;
        private Color originalSpriteColor = Color.white;

        private Coroutine iFrameRoutine;
        private Coroutine knockbackRoutine;
        private Coroutine spikeRespawnRoutine;
        private Coroutine respawnGraceRoutine;

        public int CurrentHealth => currentHealth;
        public int MaxHealth => maxHealth;
        public float CurrentMana => currentMana;
        public float MaxMana => maxMana;
        public int LightShards => lightShards;
        public bool IsInvulnerable => isInvulnerable;
        public bool IsKnockedBack => knockbackRoutine != null;
        public bool IsDead => isDead;
        public float IFrameDuration => iFrameDuration;
        public Vector2 LastSafeGroundedPos => lastSafeGroundedPos;

        public event Action<int, int> OnHealthChanged;
        public event Action<float, float> OnManaChanged;
        public event Action<int> OnShardsChanged;
        public event Action OnDamaged;
        public event Action OnRespawned;
        public event Action OnPlayerDied;
        public event Action OnInsufficientMana;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            if (movement == null) movement = GetComponent<PlayerMovement>();
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (spriteRenderer != null) originalSpriteColor = spriteRenderer.color;

            lastSafeGroundedPos = transform.position;
            currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
            currentMana = Mathf.Clamp(currentMana, 0f, maxMana);
            lightShards = Mathf.Clamp(lightShards, 0, MaxLightShardsCap);
        }

        private void OnEnable()
        {
            DarkSpikes.OnPlayerHitSpikes += HandleSpikeHit;
            DarkAbyss.OnPlayerFellIntoAbyss += HandleAbyssFall;
            CheckpointAltar.OnCheckpointReached += HandleCheckpointReached;
            SafeRespawnTrigger.OnRespawnPointTriggered += HandleSafeRespawnTriggered;
            RoomController.OnRoomClearedShardReward += HandleRoomClearReward;
        }

        private void OnDisable()
        {
            DarkSpikes.OnPlayerHitSpikes -= HandleSpikeHit;
            DarkAbyss.OnPlayerFellIntoAbyss -= HandleAbyssFall;
            CheckpointAltar.OnCheckpointReached -= HandleCheckpointReached;
            SafeRespawnTrigger.OnRespawnPointTriggered -= HandleSafeRespawnTriggered;
            RoomController.OnRoomClearedShardReward -= HandleRoomClearReward;

            if (spriteRenderer != null)
            {
                spriteRenderer.color = originalSpriteColor;
            }
            isInvulnerable = false;
        }

        private void Start()
        {
            cachedHud = FindAnyObjectByType<HUDController>();
            LoadFromSaveData();
            SyncAllHUD();
        }

        /// <summary>Default IDamageable implementation (when no damage source position is provided).</summary>
        public void TakeDamage(int amount)
        {
            TakeDamage(amount, transform.position);
        }

        /// <summary>
        /// Deducts HP/Lives, triggers 0.2s knockback, enables 1.5s i-frames, and fires OnDamaged to interrupt Bullet Time.
        /// </summary>
        public void TakeDamage(int dmg, Vector2 sourcePos)
        {
            if (isInvulnerable || isDead) return;

            int actualDamage = Mathf.Max(1, dmg);
            currentHealth = Mathf.Max(0, currentHealth - actualDamage);

            AudioManager.Instance?.PlaySFX(damageSFX, transform.position);
            SyncSaveHealth();
            NotifyHealthChanged();
            OnDamaged?.Invoke();

            if (currentHealth <= 0)
            {
                HandleDeath();
                return;
            }

            StartKnockback(sourcePos);
            StartInvulnerability(iFrameDuration);
        }

        /// <summary>
        /// Falling into a bottomless pit (DarkAbyss): Campaign instantly respawns on safe ground (0 HP lost);
        /// Survival deducts 1 Life before respawning.
        /// </summary>
        public void FallIntoAbyss()
        {
            if (isDead) return;

            if (IsSurvivalMode())
            {
                currentHealth = Mathf.Max(0, currentHealth - 1);
                SyncSaveHealth();
                NotifyHealthChanged();
                OnDamaged?.Invoke();

                if (currentHealth <= 0)
                {
                    HandleDeath();
                    return;
                }
            }
            else
            {
                // Campaign Mode: no HP deducted, still interrupts aiming if holding mouse button
                OnDamaged?.Invoke();
            }

            TeleportToSafeGround();
            StartInvulnerability(iFrameDuration);
        }

        /// <summary>Restores the specified amount of HP (clamped to maxHealth).</summary>
        public void Heal(int amount)
        {
            if (amount <= 0 || isDead) return;

            int nextHealth = Mathf.Min(maxHealth, currentHealth + amount);
            if (nextHealth == currentHealth) return;

            currentHealth = nextHealth;
            SyncSaveHealth();
            NotifyHealthChanged();
        }

        /// <summary>
        /// Consumes Mana if sufficient; returns true on success, otherwise flashes the HUD red and plays a warning SFX.
        /// </summary>
        public bool ConsumeMana(float amount)
        {
            if (amount <= 0f) return true;

            if (currentMana < amount)
            {
                NotifyInsufficientMana();
                return false;
            }

            currentMana = Mathf.Max(0f, currentMana - amount);
            NotifyManaChanged();
            return true;
        }

        /// <summary>Notifies insufficient Mana (flashes red border on HUD Mana bar + plays warning sound).</summary>
        public void NotifyInsufficientMana()
        {
            if (cachedHud == null) cachedHud = FindAnyObjectByType<HUDController>();
            cachedHud?.FlashLowMana();
            AudioManager.Instance?.PlaySFX(lowManaSFX, transform.position);
            OnInsufficientMana?.Invoke();
        }

        /// <summary>Regenerates Mana over time (called by PlayerCombat.UpdateManaRegen).</summary>
        public void RestoreMana(float amount)
        {
            if (amount <= 0f || currentMana >= maxMana) return;

            currentMana = Mathf.Min(maxMana, currentMana + amount);
            NotifyManaChanged();
        }

        /// <summary>Updates max Mana capacity (Boran's Forge upgrades: 125 / 150 / 200).</summary>
        public void SetMaxMana(float newMaxMana, bool refillToMax = true)
        {
            maxMana = Mathf.Max(20f, newMaxMana);
            if (refillToMax)
            {
                currentMana = maxMana;
            }
            else
            {
                currentMana = Mathf.Min(currentMana, maxMana);
            }

            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.CurrentData.currentMaxMana = maxMana;
            }

            NotifyManaChanged();
        }

        /// <summary>Adds Light Shards (capped at 999 LS).</summary>
        public void AddLightShards(int amount)
        {
            if (amount <= 0) return;

            lightShards = Mathf.Clamp(lightShards + amount, 0, MaxLightShardsCap);
            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.CurrentData.lightShardsCount = lightShards;
            }

            AudioManager.Instance?.PlaySFX(shardPickupSFX, transform.position);
            NotifyShardsChanged();
        }

        /// <summary>Spends Light Shards when purchasing upgrades at Boran's Forge.</summary>
        public bool SpendLightShards(int cost)
        {
            if (cost <= 0) return true;
            if (lightShards < cost) return false;

            lightShards -= cost;
            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.CurrentData.lightShardsCount = lightShards;
            }

            NotifyShardsChanged();
            return true;
        }

        /// <summary>Restores 100% HP/Lives and 100% Mana (when touching a CheckpointAltar or respawning).</summary>
        public void RestoreFullStats()
        {
            isDead = false;
            currentHealth = maxHealth;
            currentMana = maxMana;

            SyncSaveHealth();
            NotifyHealthChanged();
            NotifyManaChanged();
        }

        /// <summary>Updates the safe ground coordinate whenever standing steadily on the Ground layer.</summary>
        public void SetSafeGroundedPos(Vector2 pos)
        {
            lastSafeGroundedPos = pos;
        }

        private void HandleSpikeHit(GameObject playerObj, int damage, Vector2 sourcePos, bool respawnToSafeGround)
        {
            if (playerObj != gameObject) return;
            if (isInvulnerable || isDead) return;

            TakeDamage(damage, sourcePos);

            if (!isDead && respawnToSafeGround)
            {
                if (spikeRespawnRoutine != null) StopCoroutine(spikeRespawnRoutine);
                spikeRespawnRoutine = StartCoroutine(DelayedSpikeRespawnRoutine());
            }
        }

        private void HandleAbyssFall(GameObject playerObj)
        {
            if (playerObj != gameObject) return;
            FallIntoAbyss();
        }

        private void HandleCheckpointReached(GameObject playerObj, Vector3 respawnPos)
        {
            if (playerObj != gameObject) return;
            SetSafeGroundedPos(respawnPos);
            RestoreFullStats();
        }

        private void HandleSafeRespawnTriggered(GameObject playerObj, Vector2 respawnPos)
        {
            if (playerObj != gameObject) return;
            SetSafeGroundedPos(respawnPos);
        }

        private void HandleRoomClearReward(int rewardShards)
        {
            // RoomController already adds to SaveManager.CurrentData.lightShardsCount; sync local state & UI only
            lightShards = Mathf.Clamp(lightShards + rewardShards, 0, MaxLightShardsCap);
            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.CurrentData.lightShardsCount = lightShards;
            }
            AudioManager.Instance?.PlaySFX(shardPickupSFX, transform.position);
            NotifyShardsChanged();
        }

        private void HandleDeath()
        {
            isDead = true;
            OnPlayerDied?.Invoke();

            if (IsSurvivalMode())
            {
                if (rb != null) rb.linearVelocity = Vector2.zero;
                movement?.SetMovementLock(true);
                GameManager.Instance?.TriggerGameOver();
            }
            else
            {
                // Campaign Mode: respawn at nearest Checkpoint (or lastSafeGroundedPos if no Checkpoint reached yet)
                Vector2 respawnPos = (SaveManager.Instance != null && SaveManager.Instance.CurrentData.lastCheckpointPosition != Vector3.zero)
                    ? (Vector2)SaveManager.Instance.CurrentData.lastCheckpointPosition
                    : lastSafeGroundedPos;

                SetSafeGroundedPos(respawnPos);
                TeleportToSafeGround();
                RestoreFullStats();
                StartInvulnerability(iFrameDuration);
            }
        }

        private void TeleportToSafeGround()
        {
            if (knockbackRoutine != null)
            {
                StopCoroutine(knockbackRoutine);
                knockbackRoutine = null;
            }

            if (respawnGraceRoutine != null)
            {
                StopCoroutine(respawnGraceRoutine);
                respawnGraceRoutine = null;
            }

            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                rb.angularVelocity = 0f;
                rb.position = lastSafeGroundedPos;
            }

            transform.position = lastSafeGroundedPos;
            Physics2D.SyncTransforms();

            movement?.ResetGravityMultiplier();

            if (respawnControlDelay > 0f && gameObject.activeInHierarchy)
            {
                respawnGraceRoutine = StartCoroutine(RespawnGraceRoutine());
            }
            else
            {
                movement?.SetMovementLock(false);
            }

            OnRespawned?.Invoke();
        }

        private IEnumerator RespawnGraceRoutine()
        {
            movement?.SetMovementLock(true);
            movement?.StopHorizontalVelocity();

            yield return new WaitForSeconds(respawnControlDelay);

            if (!isDead)
            {
                movement?.SetMovementLock(false);
            }

            respawnGraceRoutine = null;
        }

        private void StartKnockback(Vector2 sourcePos)
        {
            if (knockbackRoutine != null) StopCoroutine(knockbackRoutine);
            knockbackRoutine = StartCoroutine(KnockbackRoutine(sourcePos));
        }

        private IEnumerator KnockbackRoutine(Vector2 sourcePos)
        {
            movement?.SetMovementLock(true);

            if (rb != null)
            {
                float awayDirX = transform.position.x >= sourcePos.x ? 1f : -1f;
                rb.linearVelocity = new Vector2(awayDirX * knockbackVelocity.x, knockbackVelocity.y);
            }

            yield return new WaitForSeconds(knockbackDuration);

            if (!isDead)
            {
                movement?.SetMovementLock(false);
            }
            knockbackRoutine = null;
        }

        private IEnumerator DelayedSpikeRespawnRoutine()
        {
            yield return new WaitForSeconds(knockbackDuration);

            if (!isDead)
            {
                TeleportToSafeGround();
            }
            spikeRespawnRoutine = null;
        }

        private void StartInvulnerability(float duration)
        {
            if (iFrameRoutine != null) StopCoroutine(iFrameRoutine);
            iFrameRoutine = StartCoroutine(InvulnerabilityRoutine(duration));
        }

        private IEnumerator InvulnerabilityRoutine(float duration)
        {
            isInvulnerable = true;
            float elapsed = 0f;
            bool flashToggle = false;

            while (elapsed < duration)
            {
                if (spriteRenderer != null)
                {
                    flashToggle = !flashToggle;
                    spriteRenderer.color = flashToggle ? damageFlashColor : originalSpriteColor;
                }

                yield return new WaitForSeconds(flashInterval);
                elapsed += flashInterval;
            }

            if (spriteRenderer != null)
            {
                spriteRenderer.color = originalSpriteColor;
            }

            isInvulnerable = false;
            iFrameRoutine = null;
        }

        private void LoadFromSaveData()
        {
            if (SaveManager.Instance == null) return;

            GameSaveData data = SaveManager.Instance.CurrentData;
            if (data == null) return;

            maxMana = Mathf.Max(100f, data.currentMaxMana);
            currentMana = maxMana;
            currentHealth = Mathf.Clamp(data.currentHealth > 0 ? data.currentHealth : maxHealth, 1, maxHealth);
            lightShards = Mathf.Clamp(data.lightShardsCount, 0, MaxLightShardsCap);
        }

        private bool IsSurvivalMode()
        {
            return SaveManager.Instance != null
                && SaveManager.Instance.CurrentData != null
                && string.Equals(SaveManager.Instance.CurrentData.gameMode, "Survival", StringComparison.OrdinalIgnoreCase);
        }

        private void SyncSaveHealth()
        {
            if (SaveManager.Instance != null && SaveManager.Instance.CurrentData != null)
            {
                SaveManager.Instance.CurrentData.currentHealth = currentHealth;
            }
        }

        private void SyncAllHUD()
        {
            NotifyHealthChanged();
            NotifyManaChanged();
            NotifyShardsChanged();
        }

        private void NotifyHealthChanged()
        {
            if (cachedHud == null) cachedHud = FindAnyObjectByType<HUDController>();
            cachedHud?.UpdateHealth(currentHealth);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        private void NotifyManaChanged()
        {
            if (cachedHud == null) cachedHud = FindAnyObjectByType<HUDController>();
            cachedHud?.UpdateMana(currentMana, maxMana);
            OnManaChanged?.Invoke(currentMana, maxMana);
        }

        private void NotifyShardsChanged()
        {
            if (cachedHud == null) cachedHud = FindAnyObjectByType<HUDController>();
            cachedHud?.UpdateShards(lightShards);
            OnShardsChanged?.Invoke(lightShards);
        }
    }
}
