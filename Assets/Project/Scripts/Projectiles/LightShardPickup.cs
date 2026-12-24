using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Player;

namespace CradleOfLight.Projectiles
{
    /// <summary>
    /// Light Shard currency dropped by enemies (1-3 LS):
    /// automatically homes toward the Wisp at attractSpeed with a gentle spiral curve when within 2.5 units (GDD 4.3).
    /// </summary>
    [RequireComponent(typeof(CircleCollider2D))]
    public class LightShardPickup : MonoBehaviour
    {
        [Header("Persistence")]
        [Tooltip("If enabled, map-placed Light Shards stay permanently collected across scene transitions and save loads.")]
        [SerializeField] private bool persistCollection = true;
        [Tooltip("Optional manual ID. Leave empty to auto-generate a stable ID from Scene + Name + Spawn Position.")]
        [SerializeField] private string customPickupID = "";

        [Header("Shard Settings (GDD 4.3)")]
        [SerializeField, Min(1)] private int shardValue = 1;
        [SerializeField, Min(0.5f)] private float magnetRadius = 2.5f;
        [SerializeField, Min(1f)] private float attractSpeed = 11.0f;
        [SerializeField, Min(0.1f)] private float collectDistance = 0.25f;
        [SerializeField, Min(0f)] private float pickupDelay = 0.25f;

        [Header("Enemy/Boss Drop Auto-Homing")]
        [Tooltip("When dropped by a defeated enemy or boss, automatically fly straight to the Player from any distance (ignoring terrain) after a short pop-out burst.")]
        [SerializeField] private bool autoHomeOnEnemyDrop = true;
        [Tooltip("Brief pop-out duration before enemy-dropped shards lock onto the Player and fly over.")]
        [SerializeField, Min(0.05f)] private float enemyDropHomingDelay = 0.45f;
        [Tooltip("Base homing speed for enemy/boss-dropped shards flying to the Player.")]
        [SerializeField, Min(2f)] private float enemyDropHomingSpeed = 14.0f;

        [Header("Spiral Absorption Effect")]
        [SerializeField] private bool useSpiralAbsorption = true;
        [Tooltip("Random swirl angle range (deg) per shard. Supports up to 150 deg for a wide arc before pulling into the center.")]
        [SerializeField, Range(0f, 150f)] private float minSwirlAngle = 35f;
        [SerializeField, Range(0f, 150f)] private float maxSwirlAngle = 115f;
        [SerializeField] private bool randomizeOrbitDirection = true;
        [SerializeField] private bool shrinkOnAbsorb = true;

        [Header("Visuals & Audio (Optional)")]
        [SerializeField] private float bobAmplitude = 0.06f;
        [SerializeField] private float bobFrequency = 4.0f;
        [SerializeField] private ParticleSystem collectVFX;
        [SerializeField] private SoundData collectSFX;

        private Rigidbody2D rb;
        private Transform playerTransform;
        private PlayerStats playerStats;

        private float spawnTimer;
        private bool isRuntimeEnemyDrop;
        private bool isAttracting;
        private bool isCollected;
        private string resolvedPickupID;

        private float swirlSign = 1f;
        private float activeSwirlAngle;
        private float attractElapsed;
        private float initialAttractDistance = 2.5f;
        private Vector3 initialScale = Vector3.one;

        public int ShardValue => shardValue;
        public float MagnetRadius => magnetRadius;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.freezeRotation = true;
            }

            initialScale = transform.localScale;
            resolvedPickupID = BuildPickupPersistenceID();
        }

        private void Start()
        {
            if (persistCollection &&
                SaveManager.Instance != null &&
                SaveManager.Instance.WorldState != null &&
                SaveManager.Instance.WorldState.IsPickupCollected(resolvedPickupID))
            {
                isCollected = true;
                gameObject.SetActive(false);
                return;
            }

            ResolvePlayer();
        }

        /// <summary>
        /// Marks dynamically spawned enemy/boss loot drops so they do not bloat collectedPickupIDs
        /// (their parent enemy is already tracked by defeatedEnemyIDs) and automatically home to the Player.
        /// </summary>
        public void MarkAsRuntimeDrop()
        {
            persistCollection = false;
            isRuntimeEnemyDrop = true;
        }

        private string BuildPickupPersistenceID()
        {
            if (!string.IsNullOrWhiteSpace(customPickupID)) return customPickupID.Trim();
            Vector3 pos = transform.position;
            return $"{gameObject.scene.name}_{gameObject.name}_{Mathf.RoundToInt(pos.x * 10f)}_{Mathf.RoundToInt(pos.y * 10f)}";
        }

        private void Update()
        {
            if (isCollected) return;

            spawnTimer += Time.deltaTime;
            if (spawnTimer < pickupDelay) return;

            if (playerTransform == null)
            {
                ResolvePlayer();
                if (playerTransform == null) return;
            }

            if (isAttracting)
            {
                AttractToPlayer(playerTransform);
                return;
            }

            Vector2 toPlayer = (Vector2)playerTransform.position - (Vector2)transform.position;
            float sqrDist = toPlayer.sqrMagnitude;

            if (sqrDist <= magnetRadius * magnetRadius ||
                (isRuntimeEnemyDrop && autoHomeOnEnemyDrop && spawnTimer >= enemyDropHomingDelay))
            {
                AttractToPlayer(playerTransform);
            }
            else if (rb == null || rb.bodyType == RigidbodyType2D.Kinematic)
            {
                transform.position += new Vector3(0f, Mathf.Sin(Time.time * bobFrequency) * bobAmplitude * Time.deltaTime, 0f);
            }
        }

        /// <summary>
        /// Homes toward the Wisp center at attractSpeed with a gentle swirl offset that fades as it approaches.
        /// </summary>
        public void AttractToPlayer(Transform player)
        {
            if (isCollected || player == null) return;

            Vector2 currentPos = transform.position;
            Vector2 targetPos = player.position;
            Vector2 toPlayer = targetPos - currentPos;
            float dist = toPlayer.magnitude;

            if (!isAttracting)
            {
                BeginAttraction(dist);
            }

            attractElapsed += Time.deltaTime;
            float baseSpeed = isRuntimeEnemyDrop ? Mathf.Max(attractSpeed, enemyDropHomingSpeed) : attractSpeed;
            float currentSpeed = isRuntimeEnemyDrop ? (baseSpeed + attractElapsed * 8.0f) : baseSpeed;
            float step = currentSpeed * Time.deltaTime;
            if (dist <= collectDistance || dist <= step)
            {
                Collect();
                return;
            }

            Vector2 moveDir = toPlayer / dist;

            if (useSpiralAbsorption && activeSwirlAngle > 0.01f)
            {
                // Auto-compute angle straightening time so shards curve gracefully in one arc and lock straight onto the Wisp
                float refDist = Mathf.Max(magnetRadius, initialAttractDistance);
                float autoDecayTime = isRuntimeEnemyDrop
                    ? 0.45f
                    : Mathf.Max(0.25f, (magnetRadius / Mathf.Max(1f, baseSpeed)) * 1.8f);
                float timeFade = 1f - Mathf.Clamp01(attractElapsed / autoDecayTime);
                float distFade = Mathf.Clamp01((dist - collectDistance) / Mathf.Max(0.1f, refDist - collectDistance));
                float angleRad = swirlSign * activeSwirlAngle * timeFade * distFade * Mathf.Deg2Rad;

                float cos = Mathf.Cos(angleRad);
                float sin = Mathf.Sin(angleRad);

                moveDir = new Vector2(
                    moveDir.x * cos - moveDir.y * sin,
                    moveDir.x * sin + moveDir.y * cos
                );
            }

            transform.position = new Vector3(
                currentPos.x + moveDir.x * step,
                currentPos.y + moveDir.y * step,
                transform.position.z
            );

            if (shrinkOnAbsorb)
            {
                float shrinkStartRadius = collectDistance * 3.0f;
                float scaleFactor = dist < shrinkStartRadius
                    ? Mathf.Lerp(0.3f, 1f, Mathf.Clamp01(dist / shrinkStartRadius))
                    : 1f;
                transform.localScale = initialScale * scaleFactor;
            }
        }

        private void BeginAttraction(float startDistance)
        {
            isAttracting = true;
            initialAttractDistance = Mathf.Max(magnetRadius, startDistance);

            // Disable physics collision while homing so shards phase cleanly out of walls/floors/spikes
            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                rb.angularVelocity = 0f;
                rb.gravityScale = 0f;
                rb.bodyType = RigidbodyType2D.Kinematic;
                rb.simulated = false;
            }

            swirlSign = randomizeOrbitDirection
                ? (UnityEngine.Random.value < 0.5f ? 1f : -1f)
                : 1f;

            float low = Mathf.Min(minSwirlAngle, maxSwirlAngle);
            float high = Mathf.Max(minSwirlAngle, maxSwirlAngle);
            activeSwirlAngle = isRuntimeEnemyDrop
                ? UnityEngine.Random.Range(25f, 65f)
                : UnityEngine.Random.Range(low, high);
            attractElapsed = 0f;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (isCollected || spawnTimer < pickupDelay) return;
            if (!other.CompareTag("Player")) return;

            if (playerStats == null) playerStats = other.GetComponent<PlayerStats>();

            if (useSpiralAbsorption)
            {
                if (!isAttracting) AttractToPlayer(other.transform);
            }
            else
            {
                Collect();
            }
        }

        private void Collect()
        {
            if (isCollected) return;
            isCollected = true;

            if (playerStats == null && playerTransform != null)
            {
                playerStats = playerTransform.GetComponent<PlayerStats>();
            }

            if (persistCollection &&
                SaveManager.Instance != null &&
                SaveManager.Instance.WorldState != null)
            {
                SaveManager.Instance.WorldState.RegisterPickupCollected(resolvedPickupID);
            }

            playerStats?.AddLightShards(shardValue);

            if (collectVFX != null)
            {
                collectVFX.transform.SetParent(null);
                collectVFX.Play();
                Destroy(collectVFX.gameObject, collectVFX.main.duration + collectVFX.main.startLifetime.constantMax + 0.25f);
            }

            AudioManager.Instance?.PlaySFX(collectSFX, transform.position);
            Destroy(gameObject);
        }

        private void ResolvePlayer()
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                playerTransform = playerObj.transform;
                playerStats = playerObj.GetComponent<PlayerStats>();
            }
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.92f, 0.35f, 0.45f);
            Gizmos.DrawWireSphere(transform.position, magnetRadius);
        }
#endif
    }
}
