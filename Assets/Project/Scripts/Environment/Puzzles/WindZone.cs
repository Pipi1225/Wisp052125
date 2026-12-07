using System;
using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.UI;

namespace CradleOfLight.Environment.Puzzles
{
    /// <summary>
    /// Luồng gió đa năng: Gió ngang (chu kỳ 3s/2s ở LVL-01 Phòng 3, đổi chiều 4s ở LVL-03)
    /// và Gió nâng thẳng đứng (Updraft). Tự cập nhật icon gió trên HUD.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class WindZone : MonoBehaviour
    {
        [Header("Wind Configuration")]
        [SerializeField] private WindZoneType zoneType = WindZoneType.Gust_Horizontal;
        [SerializeField] private Vector2 windVector = Vector2.left; // VD: (-1, 0) thổi ngược từ phải sang trái
        [SerializeField] private float windForce = 8.0f;
        [SerializeField] private float playerPushSpeed = 4.0f; // Vận tốc đẩy lùi liên tục khi đứng trong luồng gió ngang
        [SerializeField] private float tailwindMultiplier = 1.3f;
        [SerializeField] private float headwindMultiplier = 0.5f;

        [Header("Periodic / Reversing Cycle")]
        [SerializeField] private bool isPeriodic = true;
        [SerializeField] private float blowTime = 3.0f;
        [SerializeField] private float pauseTime = 2.0f;
        [SerializeField] private bool reverseInsteadOfPause = false; // Dùng cho bão đổi chiều LVL-03

        [Header("Visuals & VFX")]
        [SerializeField] private ParticleSystem windParticles;
        [SerializeField] private SpriteRenderer areaTintRenderer;
        [SerializeField] private Color activeTint = new Color(0.6f, 0.9f, 1f, 0.2f);
        [SerializeField] private Color pausedTint = new Color(0.6f, 0.9f, 1f, 0.04f);

        [Header("Audio (Gió rít theo chu kỳ & khoảng cách)")]
        [SerializeField] private SoundData windLoopSFX;
        [SerializeField] private AudioSource windAudioSource;
        [SerializeField] private float audibleRange = 14f;
        [SerializeField] private float audioFadeSpeed = 4.0f;

        private bool isBlowing = true;
        private bool isPlayerInside = false;
        private float cycleTimer = 0f;
        private Vector2 currentWindDir;
        private HUDController cachedHud;
        private Collider2D zoneCollider;

        public bool IsBlowing => isBlowing;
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
            SetupWindAudio();
            UpdateVisuals();
        }

        private void Start()
        {
            cachedHud = FindAnyObjectByType<HUDController>();
        }

        private void Update()
        {
            UpdateWindAudio();

            if (!isPeriodic) return;

            cycleTimer += Time.deltaTime;

            if (reverseInsteadOfPause)
            {
                if (cycleTimer >= blowTime)
                {
                    cycleTimer = 0f;
                    currentWindDir = -currentWindDir;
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
                OnPlayerWindZoneStateChanged?.Invoke(other.gameObject, this, true);
                if (cachedHud != null) cachedHud.SetWindIndicator(isBlowing, currentWindDir);
            }
        }

        private void OnTriggerStay2D(Collider2D other)
        {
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
                Vector2 windDelta = currentWindDir * (windForce * Time.fixedDeltaTime);
                OnProjectileWindDeflect?.Invoke(other.gameObject, windDelta);
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (other.CompareTag("Player"))
            {
                isPlayerInside = false;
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
                if (isBlowing && !windParticles.isPlaying) windParticles.Play();
                else if (!isBlowing && windParticles.isPlaying) windParticles.Stop();
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = isBlowing ? Color.cyan : Color.gray;
            Vector3 dir = (Application.isPlaying ? (Vector3)currentWindDir : (Vector3)windVector.normalized);
            Gizmos.DrawRay(transform.position, dir * 2.0f);
        }
    }
}
