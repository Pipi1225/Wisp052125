using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using CradleOfLight.Core;
using CradleOfLight.Core.Audio;
using CradleOfLight.Core.CameraSystem;
using CradleOfLight.Enemies.Base;
using CradleOfLight.Player;

namespace CradleOfLight.Enemies.Bosses
{
    /// <summary>
    /// Trùm sơ khai LVL-01 Phòng 5 (M06.04): Lõi Bóng Tối (3 HP),
    /// phát sóng xung kích chu kỳ 3.0s có báo hiệu (telegraph); khi vỡ lõi sẽ mở Cánh Cổng Cổ Đại
    /// (qua BossBase.onDefeatTargetBehaviours) và thắp sáng toàn bộ căn phòng.
    /// </summary>
    [RequireComponent(typeof(CircleCollider2D))]
    public class TutorialDarkCore : BossBase
    {
        [Header("Arena & Activation")]
        [SerializeField, Min(1f)] private float arenaDetectRadius = 10.0f;
        [SerializeField] private bool zoomCameraInArena = true;

        [Header("Shockwave Attack (Chu kỳ 3.0s)")]
        [SerializeField, Min(0.5f)] private float shockwaveInterval = 3.0f;
        [SerializeField, Min(0.1f)] private float telegraphDuration = 0.6f;
        [SerializeField, Min(1f)] private float shockwaveMaxRadius = 6.5f;
        [SerializeField, Min(1f)] private float shockwaveExpandSpeed = 7.0f;
        [SerializeField, Min(0.1f)] private float shockwaveBandThickness = 0.5f;
        [SerializeField, Min(1)] private int shockwaveDamage = 1;
        [SerializeField, Min(1)] private int contactDamage = 1;

        [Header("Room Purification (Khi hạ Boss)")]
        [SerializeField] private RoomController linkedRoomController;
        [SerializeField] private Light2D arenaAmbientLight;
        [SerializeField] private float purifiedLightIntensity = 1.0f;

        [Header("Visuals, VFX & Audio (Tùy chọn)")]
        [SerializeField] private Color telegraphColor = new Color(0.85f, 0.25f, 1.0f, 1f);
        [SerializeField] private Color shockwaveRingColor = new Color(0.7f, 0.2f, 0.95f, 0.9f);
        [SerializeField] private LineRenderer shockwaveRingRenderer;
        [SerializeField] private int ringSegments = 36;
        [SerializeField] private ParticleSystem shockwaveVFX;
        [SerializeField] private SoundData telegraphSFX;
        [SerializeField] private SoundData shockwaveSFX;
        [SerializeField] private SoundData coreShatterSFX;

        private Transform playerTransform;
        private PlayerStats playerStats;

        private bool isEncounterActive;
        private float shockwaveTimer;
        private Vector3 baseLocalScale;
        private Coroutine attackRoutine;

        private void Reset()
        {
            maxHealth = 3;
            currentHealth = 3;
            hasShadowShield = false;
            areaID = "AREA_Tutorial";
            currentPhase = BossPhase.Phase1_Shockwaves;
        }

        protected override void Awake()
        {
            maxHealth = Mathf.Max(1, maxHealth);
            hasShadowShield = false;
            base.Awake();

            baseLocalScale = transform.localScale;
            EnsureShockwaveRingRenderer();
            HideShockwaveRing();
        }

        private void Start()
        {
            ResolvePlayer();
        }

        private void OnDisable()
        {
            if (isEncounterActive && zoomCameraInArena)
            {
                CameraZoomController.Instance?.ZoomBossArena(false);
                isEncounterActive = false;
            }
        }

        private void Update()
        {
            if (isDead || isStunned) return;

            if (playerTransform == null)
            {
                ResolvePlayer();
                if (playerTransform == null) return;
            }

            float distToPlayer = Vector2.Distance(transform.position, playerTransform.position);

            if (!isEncounterActive)
            {
                if (distToPlayer <= arenaDetectRadius)
                {
                    StartEncounter();
                }
                return;
            }

            // Dùng Time.deltaTime (Game Time) để chu kỳ sóng xung kích tự chậm 90% trong Bullet Time
            if (attackRoutine == null)
            {
                shockwaveTimer += Time.deltaTime;
                if (shockwaveTimer >= shockwaveInterval)
                {
                    shockwaveTimer = 0f;
                    attackRoutine = StartCoroutine(ShockwaveCycleRoutine());
                }
            }
        }

        public override void TakeDamage(int amount)
        {
            if (isDead) return;

            if (!isEncounterActive)
            {
                StartEncounter();
            }

            CameraFollow2D.Instance?.TriggerShake(0.22f, 0.16f);
            base.TakeDamage(amount);
        }

        protected override void Die()
        {
            if (isDead) return;

            if (attackRoutine != null)
            {
                StopCoroutine(attackRoutine);
                attackRoutine = null;
            }

            HideShockwaveRing();
            transform.localScale = baseLocalScale;

            if (zoomCameraInArena)
            {
                CameraZoomController.Instance?.ZoomBossArena(false);
            }

            isEncounterActive = false;

            AudioManager.Instance?.PlaySFX(coreShatterSFX, transform.position);
            CameraFollow2D.Instance?.TriggerShake(0.35f, 0.35f);

            // Thắp sáng căn phòng & đánh dấu hoàn thành Phòng 5
            if (arenaAmbientLight != null)
            {
                arenaAmbientLight.intensity = purifiedLightIntensity;
            }

            linkedRoomController?.ClearRoom();

            // BossBase.Die() tự kích hoạt Cánh Cổng Cổ Đại (onDefeatTargets), thanh tẩy areaID & Autosave
            base.Die();
        }

        private void StartEncounter()
        {
            isEncounterActive = true;
            shockwaveTimer = shockwaveInterval * 0.5f; // Ra đòn đầu tiên nhanh hơn 1 chút cho kịch tính

            if (zoomCameraInArena)
            {
                CameraZoomController.Instance?.ZoomBossArena(true);
            }

            Debug.Log($"[TutorialDarkCore] Bắt đầu trận đấu với {name} (HP: {currentHealth}/{maxHealth})!");
        }

        private IEnumerator ShockwaveCycleRoutine()
        {
            // Pha 1: Báo hiệu (Telegraph) - phồng nhẹ & đổi màu cảnh báo trước khi nổ sóng
            AudioManager.Instance?.PlaySFX(telegraphSFX, transform.position);

            Color originalColor = bodyRenderer != null ? bodyRenderer.color : Color.white;
            float elapsed = 0f;
            while (elapsed < telegraphDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / telegraphDuration);
                float pulse = 1f + Mathf.Sin(t * Mathf.PI) * 0.22f;
                transform.localScale = baseLocalScale * pulse;

                if (bodyRenderer != null)
                {
                    bodyRenderer.color = Color.Lerp(originalColor, telegraphColor, t);
                }

                yield return null;
            }

            transform.localScale = baseLocalScale;
            if (bodyRenderer != null)
            {
                bodyRenderer.color = originalColor;
            }

            // Pha 2: Phát sóng xung kích lan tròn ra ngoài
            AudioManager.Instance?.PlaySFX(shockwaveSFX, transform.position);
            CameraFollow2D.Instance?.TriggerShake(0.16f, 0.14f);
            if (shockwaveVFX != null) shockwaveVFX.Play();

            float currentRadius = 0.5f;
            bool hasHitPlayerThisWave = false;

            if (shockwaveRingRenderer != null)
            {
                shockwaveRingRenderer.enabled = true;
            }

            while (currentRadius < shockwaveMaxRadius && !isDead)
            {
                currentRadius += shockwaveExpandSpeed * Time.deltaTime;
                DrawShockwaveRing(currentRadius, 1f - Mathf.Clamp01(currentRadius / shockwaveMaxRadius));

                if (!hasHitPlayerThisWave && playerTransform != null)
                {
                    float dist = Vector2.Distance(transform.position, playerTransform.position);
                    if (Mathf.Abs(dist - currentRadius) <= shockwaveBandThickness * 0.5f)
                    {
                        hasHitPlayerThisWave = true;
                        DamagePlayer(shockwaveDamage);
                    }
                }

                yield return null;
            }

            HideShockwaveRing();
            attackRoutine = null;
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (isDead) return;
            if (collision.gameObject.CompareTag("Player"))
            {
                DamagePlayer(contactDamage);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (isDead) return;
            if (other.CompareTag("Player"))
            {
                DamagePlayer(contactDamage);
            }
        }

        private void DamagePlayer(int amount)
        {
            if (playerStats == null && playerTransform != null)
            {
                playerStats = playerTransform.GetComponent<PlayerStats>();
            }

            playerStats?.TakeDamage(amount, transform.position);
        }

        private void EnsureShockwaveRingRenderer()
        {
            if (shockwaveRingRenderer != null) return;

            GameObject ringObj = new GameObject("ShockwaveRing");
            ringObj.transform.SetParent(transform, false);

            shockwaveRingRenderer = ringObj.AddComponent<LineRenderer>();
            shockwaveRingRenderer.useWorldSpace = false;
            shockwaveRingRenderer.loop = true;
            shockwaveRingRenderer.startWidth = 0.12f;
            shockwaveRingRenderer.endWidth = 0.12f;
            shockwaveRingRenderer.positionCount = ringSegments;
            shockwaveRingRenderer.sortingLayerName = "VFX_Foreground";

            Shader defaultSpriteShader = Shader.Find("Sprites/Default");
            if (defaultSpriteShader != null)
            {
                shockwaveRingRenderer.material = new Material(defaultSpriteShader);
            }
        }

        private void DrawShockwaveRing(float radius, float alphaFactor)
        {
            if (shockwaveRingRenderer == null) return;

            int count = Mathf.Max(12, ringSegments);
            if (shockwaveRingRenderer.positionCount != count)
            {
                shockwaveRingRenderer.positionCount = count;
            }

            float angleStep = (Mathf.PI * 2f) / count;
            for (int i = 0; i < count; i++)
            {
                float angle = i * angleStep;
                shockwaveRingRenderer.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f));
            }

            Color c = shockwaveRingColor;
            c.a *= Mathf.Clamp01(alphaFactor + 0.15f);
            shockwaveRingRenderer.startColor = c;
            shockwaveRingRenderer.endColor = c;
        }

        private void HideShockwaveRing()
        {
            if (shockwaveRingRenderer != null)
            {
                shockwaveRingRenderer.enabled = false;
            }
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
            Gizmos.color = new Color(1f, 0.35f, 0.35f, 0.35f);
            Gizmos.DrawWireSphere(transform.position, arenaDetectRadius);

            Gizmos.color = new Color(0.8f, 0.25f, 1f, 0.55f);
            Gizmos.DrawWireSphere(transform.position, shockwaveMaxRadius);
        }
#endif
    }
}
