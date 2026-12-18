using System;
using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.Environment.Interfaces;
using CradleOfLight.UI;

namespace CradleOfLight.Environment.Puzzles
{
    /// <summary>
    /// Luồng gió đa năng: Gió ngang (chu kỳ 3s/2s ở LVL-01 Phòng 3, đổi chiều 4s ở LVL-03)
    /// và Gió nâng thẳng đứng (Updraft). Tự cập nhật icon gió trên HUD.
    /// Implement IActivatable để có thể bật/tắt gió qua EnergyPylon hoặc ShadowCage.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class WindZone : MonoBehaviour, IActivatable
    {
        [Header("Wind Configuration")]
        [SerializeField] private WindZoneType zoneType = WindZoneType.Gust_Horizontal;
        [SerializeField] private Vector2 windVector = Vector2.left; // VD: (-1, 0) thổi ngược từ phải sang trái
        [SerializeField] private float windForce = 8.0f;
        [Tooltip("Lực uốn cong đạn ánh sáng (nên để 1.5 - 2.5 ở LVL-02 để tạo đường cong parabol dễ ngắm bù).")]
        [SerializeField] private float projectileDeflectForce = 2.0f;
        [SerializeField] private float playerPushSpeed = 4.0f; // Vận tốc đẩy lùi liên tục khi đứng trong luồng gió ngang
        [SerializeField] private float tailwindMultiplier = 1.3f;
        [SerializeField] private float headwindMultiplier = 0.5f;

        [Header("Periodic / Reversing Cycle")]
        [SerializeField] private bool isPeriodic = true;
        [SerializeField] private float blowTime = 3.0f;
        [SerializeField] private float pauseTime = 2.0f;
        [SerializeField] private bool reverseInsteadOfPause = false; // Dùng cho bão đổi chiều LVL-03

        [Header("Activation Control (IActivatable)")]
        [Tooltip("True = gió bật sẵn lúc vào scene. False = gió tắt sẵn cho tới khi được kích hoạt.")]
        [SerializeField] private bool startEnabled = true;
        [Tooltip("True = khi nhận Activate() (từ EnergyPylon/ShadowCage) thì TẮT gió; False = BẬT gió.")]
        [SerializeField] private bool deactivateOnActivate = false;

        [Header("Visuals & VFX")]
        [SerializeField] private ParticleSystem windParticles;
        [SerializeField] private bool autoSyncParticlesToBounds = true;
        [SerializeField] private float particleSpeed = 12.0f;
        [SerializeField] private float emissionPerUnitWidth = 5.5f;
        [SerializeField] private Vector2 streakLengthRange = new Vector2(1.4f, 2.5f);
        [SerializeField] private Vector2 streakThicknessRange = new Vector2(0.14f, 0.24f);
        [SerializeField] private SpriteRenderer areaTintRenderer;
        [SerializeField] private Color activeTint = new Color(0.6f, 0.9f, 1f, 0.0f);
        [SerializeField] private Color pausedTint = new Color(0.6f, 0.9f, 1f, 0.0f);

        [Header("Audio (Gió rít theo chu kỳ & khoảng cách)")]
        [SerializeField] private SoundData windLoopSFX;
        [SerializeField] private AudioSource windAudioSource;
        [SerializeField] private float audibleRange = 14f;
        [SerializeField] private float audioFadeSpeed = 4.0f;

        private bool isZoneEnabled = true;
        private bool isBlowing = true;
        private bool isPlayerInside = false;
        private GameObject insidePlayerObj;
        private float cycleTimer = 0f;
        private Vector2 currentWindDir;
        private HUDController cachedHud;
        private Collider2D zoneCollider;

        public bool IsZoneEnabled => isZoneEnabled;
        public bool IsBlowing => isZoneEnabled && isBlowing;
        public WindZoneType ZoneType => zoneType;
        public Vector2 CurrentWindDirection => isBlowing ? currentWindDir : Vector2.zero;
        public float WindForce => windForce;
        public float PlayerPushSpeed => playerPushSpeed;
        public float TailwindMultiplier => tailwindMultiplier;
        public float HeadwindMultiplier => headwindMultiplier;

        /// <summary>
        /// Huy đăng ký trong PlayerMovement / LightProjectile khi ghép code:
        /// OnPlayerInWindZone(playerObj, windZone, isInside)
        /// OnProjectileDeflected(projectileObj, windDelta)
        /// </summary>
        public static event Action<GameObject, WindZone, bool> OnPlayerWindZoneStateChanged;
        public static event Action<GameObject, Vector2> OnProjectileWindDeflect;

        private void Awake()
        {
            zoneCollider = GetComponent<Collider2D>();
            zoneCollider.isTrigger = true;
            currentWindDir = windVector.sqrMagnitude > 0.001f ? windVector.normalized : Vector2.right;
            isZoneEnabled = startEnabled;
            isBlowing = startEnabled;
            SetupWindAudio();

            if (windParticles != null && autoSyncParticlesToBounds)
            {
                windParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            UpdateVisuals();
        }

        private void Start()
        {
            cachedHud = FindAnyObjectByType<HUDController>();
        }

        public void Activate()
        {
            SetZoneEnabled(!deactivateOnActivate);
        }

        public void Deactivate()
        {
            SetZoneEnabled(deactivateOnActivate);
        }

        public void SetZoneEnabled(bool enabled)
        {
            if (isZoneEnabled == enabled) return;

            isZoneEnabled = enabled;
            isBlowing = enabled;
            cycleTimer = 0f;
            UpdateVisuals();

            if (isPlayerInside)
            {
                if (cachedHud != null)
                {
                    cachedHud.SetWindIndicator(isBlowing, isBlowing ? currentWindDir : Vector2.zero);
                }

                if (insidePlayerObj != null)
                {
                    OnPlayerWindZoneStateChanged?.Invoke(insidePlayerObj, this, isZoneEnabled);
                }
            }
        }

        private void Update()
        {
            UpdateWindAudio();

            if (!isZoneEnabled || !isPeriodic) return;

            cycleTimer += Time.deltaTime;

            if (reverseInsteadOfPause)
            {
                if (cycleTimer >= blowTime)
                {
                    cycleTimer = 0f;
                    currentWindDir = -currentWindDir;
                    if (windParticles != null) windParticles.Clear();
                    UpdateVisuals();
                    if (isPlayerInside && cachedHud != null) cachedHud.SetWindIndicator(isBlowing, currentWindDir);
                }
                return;
            }

            float threshold = isBlowing ? blowTime : pauseTime;
            if (cycleTimer >= threshold)
            {
                cycleTimer = 0f;
                isBlowing = !isBlowing;
                UpdateVisuals();
                if (isPlayerInside && cachedHud != null) cachedHud.SetWindIndicator(isBlowing, currentWindDir);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.CompareTag("Player"))
            {
                isPlayerInside = true;
                insidePlayerObj = other.gameObject;
                if (isZoneEnabled)
                {
                    OnPlayerWindZoneStateChanged?.Invoke(other.gameObject, this, true);
                    if (cachedHud != null) cachedHud.SetWindIndicator(isBlowing, currentWindDir);
                }
            }
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (!isZoneEnabled) return;

            if (other.CompareTag("Player"))
            {
                if (cachedHud != null) cachedHud.SetWindIndicator(isBlowing, currentWindDir);

                if (!isBlowing) return;

                // Hỗ trợ test trực tiếp lực gió lên Rigidbody2D của Player ngay trên scene thử nghiệm
                if (other.TryGetComponent<Rigidbody2D>(out var rb))
                {
                    if (zoneType == WindZoneType.Updraft_Vertical)
                    {
                        if (currentWindDir.y >= 0f)
                        {
                            // Gió nâng lên trên (Updraft): Wind Vector = (0, 1)
                            float targetY = Mathf.Max(rb.linearVelocity.y, windForce);
                            rb.linearVelocity = new Vector2(rb.linearVelocity.x, Mathf.Lerp(rb.linearVelocity.y, targetY, Time.fixedDeltaTime * 6f));
                        }
                        else
                        {
                            // Gió ép xuống dưới (Downdraft): Wind Vector = (0, -1)
                            float targetY = Mathf.Min(rb.linearVelocity.y, -windForce);
                            rb.linearVelocity = new Vector2(rb.linearVelocity.x, Mathf.Lerp(rb.linearVelocity.y, targetY, Time.fixedDeltaTime * 8f));
                        }
                    }
                    else if (OnPlayerWindZoneStateChanged == null)
                    {
                        // Fallback đẩy nhẹ khi chưa ghép PlayerMovement mới của Huy
                        rb.AddForce(currentWindDir * (windForce * 2f), ForceMode2D.Force);
                    }
                }
            }
            else if (isBlowing && other.gameObject.layer == LayerMask.NameToLayer("LightProjectile"))
            {
                Vector2 windDelta = currentWindDir * (projectileDeflectForce * Time.fixedDeltaTime);
                OnProjectileWindDeflect?.Invoke(other.gameObject, windDelta);
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (other.CompareTag("Player"))
            {
                isPlayerInside = false;
                insidePlayerObj = null;
                OnPlayerWindZoneStateChanged?.Invoke(other.gameObject, this, false);
                if (cachedHud != null) cachedHud.SetWindIndicator(false, Vector2.zero);
            }
        }

        /// <summary>Helper cho PlayerMovement tính hệ số tốc độ (+30% xuôi, -50% ngược; kháng gió khi có Tinh Hoa Gió).</summary>
        public float GetHorizontalSpeedMultiplier(float playerMoveDirX, bool hasZephyrResistance)
        {
            if (!isBlowing || zoneType != WindZoneType.Gust_Horizontal || Mathf.Abs(playerMoveDirX) < 0.01f)
            {
                return 1.0f;
            }

            bool isTailwind = Mathf.Sign(playerMoveDirX) == Mathf.Sign(currentWindDir.x);
            if (isTailwind) return tailwindMultiplier;

            return hasZephyrResistance ? Mathf.Lerp(headwindMultiplier, 1.0f, 0.7f) : headwindMultiplier;
        }

        /// <summary>Trả về vận tốc đẩy ngang liên tục của gió (u/s) khi gió đang thổi để thổi lùi Player ngay cả khi đứng yên.</summary>
        public float GetHorizontalPushVelocityX(bool hasZephyrResistance)
        {
            if (!isBlowing || zoneType != WindZoneType.Gust_Horizontal) return 0f;

            float mult = hasZephyrResistance ? 0.3f : 1.0f;
            return currentWindDir.x * playerPushSpeed * mult;
        }

        private void SetupWindAudio()
        {
            if (windLoopSFX == null || windLoopSFX.clip == null) return;

            if (windAudioSource == null)
            {
                windAudioSource = GetComponent<AudioSource>();
                if (windAudioSource == null) windAudioSource = gameObject.AddComponent<AudioSource>();
            }

            windAudioSource.clip = windLoopSFX.clip;
            windAudioSource.loop = true;
            windAudioSource.playOnAwake = false;
            windAudioSource.spatialBlend = 0f;
            windAudioSource.volume = 0f;
            windAudioSource.pitch = windLoopSFX.pitch;
        }

        private void UpdateWindAudio()
        {
            if (windAudioSource == null || windLoopSFX == null || windLoopSFX.clip == null) return;

            float targetVol = 0f;
            if (isBlowing && Camera.main != null && zoneCollider != null)
            {
                Vector3 camPos = Camera.main.transform.position;
                Vector2 camPos2D = new Vector2(camPos.x, camPos.y);
                Vector3 closest = zoneCollider.bounds.ClosestPoint(new Vector3(camPos2D.x, camPos2D.y, transform.position.z));
                float dist = Vector2.Distance(camPos2D, new Vector2(closest.x, closest.y));

                if (dist < audibleRange)
                {
                    float attenuation = 1f - Mathf.Clamp01(dist / Mathf.Max(0.1f, audibleRange));
                    float globalSfx = AudioManager.Instance != null ? AudioManager.Instance.EffectiveSFXVolume : 1f;
                    targetVol = windLoopSFX.volume * globalSfx * attenuation;

                    float dx = closest.x - camPos.x;
                    windAudioSource.panStereo = Mathf.Clamp(dx / Mathf.Max(1f, audibleRange), -0.8f, 0.8f);
                }
            }

            windAudioSource.volume = Mathf.MoveTowards(windAudioSource.volume, targetVol, audioFadeSpeed * Time.unscaledDeltaTime);
            windAudioSource.pitch = windLoopSFX.pitch * Mathf.Lerp(0.65f, 1f, Mathf.Clamp01(Time.timeScale));

            if (windAudioSource.volume > 0.005f)
            {
                if (!windAudioSource.isPlaying) windAudioSource.Play();
            }
            else if (windAudioSource.isPlaying && targetVol <= 0.001f)
            {
                windAudioSource.Pause();
            }
        }

        private void UpdateVisuals()
        {
            if (areaTintRenderer != null)
            {
                areaTintRenderer.color = isBlowing ? activeTint : pausedTint;
            }

            if (windParticles != null)
            {
                if (autoSyncParticlesToBounds)
                {
                    SyncWindParticles();
                }

                if (isBlowing)
                {
                    if (!windParticles.isPlaying) windParticles.Play();
                }
                else if (windParticles.isPlaying)
                {
                    windParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }
        }

        /// <summary>
        /// Tự động tính đúng kích thước World (kể cả khi WindZone cha bị scale như 5 x 2.4),
        /// xoay vệt gió trùng hướng gió, và thiết lập Billboard 3D Size mảnh dài chuẩn pixel art.
        /// </summary>
        private void SyncWindParticles()
        {
            if (windParticles == null) return;

            Vector2 dir = currentWindDir.sqrMagnitude > 0.001f ? currentWindDir.normalized : Vector2.right;
            Vector2 localSize = new Vector2(4f, 2f);
            Vector2 localOffset = Vector2.zero;

            if (zoneCollider is BoxCollider2D box)
            {
                localSize = box.size;
                localOffset = box.offset;
            }

            // Quy đổi sang kích thước World thực tế (khắc phục lỗi WindZone cha có localScale != 1)
            Vector3 lossy = transform.lossyScale;
            float scaleX = Mathf.Max(0.01f, Mathf.Abs(lossy.x));
            float scaleY = Mathf.Max(0.01f, Mathf.Abs(lossy.y));
            Vector2 worldSize = new Vector2(localSize.x * scaleX, localSize.y * scaleY);
            Vector3 worldCenter = transform.TransformPoint(new Vector3(localOffset.x, localOffset.y, 0f));

            // Chiều dài dọc theo hướng gió và chiều rộng cắt ngang luồng gió (tính theo World units)
            float alongLength = Mathf.Abs(dir.x) * worldSize.x + Mathf.Abs(dir.y) * worldSize.y;
            float crossWidth  = Mathf.Abs(dir.y) * worldSize.x + Mathf.Abs(dir.x) * worldSize.y;
            alongLength = Mathf.Max(0.5f, alongLength);
            crossWidth  = Mathf.Max(0.5f, crossWidth);

            // Tính kích thước vệt gió (dài dọc +X, mảnh theo +Y) và giới hạn để không dài hơn chính vùng gió
            float maxStreakLen = Mathf.Min(streakLengthRange.y, alongLength * 0.45f);
            float minStreakLen = Mathf.Min(streakLengthRange.x, maxStreakLen * 0.7f);

            // Đặt điểm phát lùi vào trong bằng nửa chiều dài vệt gió để đuôi vệt không thò ra ngoài khung
            float inset = Mathf.Min(maxStreakLen * 0.55f, alongLength * 0.25f);
            Vector3 spawnOriginWorld = worldCenter - new Vector3(dir.x, dir.y, 0f) * (alongLength * 0.5f - inset);

            Transform psTr = windParticles.transform;
            psTr.position = spawnOriginWorld;
            float angleDeg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            psTr.rotation = Quaternion.Euler(0f, 0f, angleDeg);
            psTr.localScale = Vector3.one;

            float travelDist   = Mathf.Max(0.3f, alongLength - inset * 2f);
            float safeSpeed    = Mathf.Max(1.5f, particleSpeed);
            float baseLife     = Mathf.Clamp(travelDist / safeSpeed, 0.15f, 4.0f);

            var main = windParticles.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Local; // Không bị méo hạt khi WindZone cha scale lệch trục
            main.startSpeed = 0f; // Di chuyển bằng VelocityOverLifetime trục +X để hạt luôn nằm phẳng trên Z=0
            main.startLifetime = new ParticleSystem.MinMaxCurve(baseLife * 0.88f, baseLife * 1.05f);
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(minStreakLen, maxStreakLen);
            main.startSizeY = new ParticleSystem.MinMaxCurve(streakThicknessRange.x, streakThicknessRange.y);
            main.startSizeZ = new ParticleSystem.MinMaxCurve(1f);
            main.maxParticles = Mathf.Max(main.maxParticles, 120);

            var vel = windParticles.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            // BẮT BUỘC x, y, z cùng chế độ CurveMode (Constant) kẻo Unity không cho hạt di chuyển!
            vel.x = new ParticleSystem.MinMaxCurve(safeSpeed);
            vel.y = new ParticleSystem.MinMaxCurve(0f);
            vel.z = new ParticleSystem.MinMaxCurve(0f);
            vel.speedModifier = new ParticleSystem.MinMaxCurve(0.85f, 1.15f);

            var shape = windParticles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.25f, crossWidth * 0.88f, 0.01f);

            var emission = windParticles.emission;
            emission.enabled = true;
            emission.rateOverTime = Mathf.Clamp(crossWidth * emissionPerUnitWidth, 6f, 60f);

            // Chuyển Renderer sang Billboard + Local Alignment để vệt ngang WindStreak.png không bị Stretched kéo phình thành hạt tròn
            if (windParticles.TryGetComponent<ParticleSystemRenderer>(out var psRenderer))
            {
                psRenderer.renderMode = ParticleSystemRenderMode.Billboard;
                psRenderer.alignment = ParticleSystemRenderSpace.Local;
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = isBlowing ? new Color(0.4f, 0.9f, 1f, 0.12f) : new Color(0.5f, 0.5f, 0.5f, 0.08f);
            BoxCollider2D box = zoneCollider as BoxCollider2D;
            if (box == null) box = GetComponent<BoxCollider2D>();
            if (box != null)
            {
                Vector3 lossy = transform.lossyScale;
                Vector3 worldSize = new Vector3(box.size.x * Mathf.Abs(lossy.x), box.size.y * Mathf.Abs(lossy.y), 0.1f);
                Vector3 worldCenter = transform.TransformPoint(box.offset);
                Gizmos.DrawCube(worldCenter, worldSize);
                Gizmos.color = isBlowing ? new Color(0.4f, 0.95f, 1f, 0.65f) : Color.gray;
                Gizmos.DrawWireCube(worldCenter, worldSize);
            }

            Gizmos.color = isBlowing ? Color.cyan : Color.gray;
            Vector3 dir = (Application.isPlaying ? (Vector3)currentWindDir : (Vector3)windVector.normalized);
            Gizmos.DrawRay(transform.position, dir * 2.0f);
        }
    }
}
