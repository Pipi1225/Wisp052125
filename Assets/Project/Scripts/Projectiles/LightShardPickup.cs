using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.Player;

namespace CradleOfLight.Projectiles
{
    /// <summary>
    /// Mảnh Sáng tiền tệ (Light Shards) rơi ra từ kẻ địch (1-3 LS):
    /// tự động bay hút về tâm Tinh linh bằng attractSpeed kèm đường lượn xoáy nhẹ khi trong bán kính 2.5 units (GDD 4.3).
    /// </summary>
    [RequireComponent(typeof(CircleCollider2D))]
    public class LightShardPickup : MonoBehaviour
    {
        [Header("Shard Settings (GDD 4.3)")]
        [SerializeField, Min(1)] private int shardValue = 1;
        [SerializeField, Min(0.5f)] private float magnetRadius = 2.5f;
        [SerializeField, Min(1f)] private float attractSpeed = 11.0f;
        [SerializeField, Min(0.1f)] private float collectDistance = 0.25f;
        [SerializeField, Min(0f)] private float pickupDelay = 0.25f;

        [Header("Spiral Absorption Effect")]
        [SerializeField] private bool useSpiralAbsorption = true;
        [Tooltip("Khoảng góc xoáy ngẫu nhiên (độ) cho từng mảnh. Hỗ trợ tới 150° để lượn vòng rộng trước khi hút vào tâm.")]
        [SerializeField, Range(0f, 150f)] private float minSwirlAngle = 35f;
        [SerializeField, Range(0f, 150f)] private float maxSwirlAngle = 115f;
        [SerializeField] private bool randomizeOrbitDirection = true;
        [SerializeField] private bool shrinkOnAbsorb = true;

        [Header("Visuals & Audio (Tùy chọn)")]
        [SerializeField] private float bobAmplitude = 0.06f;
        [SerializeField] private float bobFrequency = 4.0f;
        [SerializeField] private ParticleSystem collectVFX;
        [SerializeField] private SoundData collectSFX;

        private Rigidbody2D rb;
        private Transform playerTransform;
        private PlayerStats playerStats;

        private float spawnTimer;
        private bool isAttracting;
        private bool isCollected;

        private float swirlSign = 1f;
        private float activeSwirlAngle;
        private float attractElapsed;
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
        }

        private void Start()
        {
            ResolvePlayer();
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

            if (sqrDist <= magnetRadius * magnetRadius)
            {
                AttractToPlayer(playerTransform);
            }
            else if (rb == null || rb.bodyType == RigidbodyType2D.Kinematic)
            {
                transform.position += new Vector3(0f, Mathf.Sin(Time.time * bobFrequency) * bobAmplitude * Time.deltaTime, 0f);
            }
        }

        /// <summary>
        /// Bay hút về tâm Tinh linh bằng đúng tốc độ attractSpeed, kết hợp góc lệch xoáy nhẹ giảm dần khi vào sát người.
        /// </summary>
        public void AttractToPlayer(Transform player)
        {
            if (isCollected || player == null) return;

            if (!isAttracting)
            {
                BeginAttraction();
            }

            Vector2 currentPos = transform.position;
            Vector2 targetPos = player.position;
            Vector2 toPlayer = targetPos - currentPos;
            float dist = toPlayer.magnitude;

            float step = attractSpeed * Time.deltaTime;
            if (dist <= collectDistance || dist <= step)
            {
                Collect();
                return;
            }

            Vector2 moveDir = toPlayer / dist;

            if (useSpiralAbsorption && activeSwirlAngle > 0.01f)
            {
                attractElapsed += Time.deltaTime;

                // Tự tính nhịp duỗi góc từ magnetRadius / attractSpeed để góc > 90° vẫn luôn uốn vòng quay lại tâm
                float autoDecayTime = Mathf.Max(0.25f, (magnetRadius / Mathf.Max(1f, attractSpeed)) * 1.8f);
                float timeFade = 1f - Mathf.Clamp01(attractElapsed / autoDecayTime);
                float distFade = Mathf.Clamp01((dist - collectDistance) / Mathf.Max(0.1f, magnetRadius - collectDistance));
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

        private void BeginAttraction()
        {
            isAttracting = true;

            // Tắt mô phỏng va chạm vật lý khi đang bay hút để không bị vướng cạnh sàn/tường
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
            activeSwirlAngle = UnityEngine.Random.Range(low, high);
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
