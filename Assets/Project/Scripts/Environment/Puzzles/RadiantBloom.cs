using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using CradleOfLight.Core.Audio;
using CradleOfLight.Environment.Interfaces;

namespace CradleOfLight.Environment.Puzzles
{
    /// <summary>
    /// Hoa Soi Sáng (GDD 5.2 / QA-ENV-01): KHÔNG tương tác [F], chỉ kích hoạt khi trúng LightProjectile.
    /// 8.0s chiếu rọi (1s bùng nổ + 5s sáng cực đại + 2s mờ dần héo xám) -> 60.0s hồi phục về Ready.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class RadiantBloom : MonoBehaviour, IDamageable
    {
        private static readonly int BloomStateHash = Animator.StringToHash("BloomState");

        [Header("Bloom State & Timings (QA-ENV-01)")]
        [SerializeField] private BloomState state = BloomState.Ready;
        [SerializeField] private float burstInDuration = 1.0f;
        [SerializeField] private float peakHoldDuration = 5.0f;
        [SerializeField] private float fadeOutDuration = 2.0f;
        [SerializeField] private float rechargeDuration = 60.0f;

        [Header("Lighting (URP 2D Light)")]
        [SerializeField] private Light2D ambientRoomLight;
        [SerializeField] private float darkIntensity = 0.2f;
        [SerializeField] private float peakIntensity = 1.0f;

        [Header("Local Bloom Glow (Giúp thấy hoa sáng dịu trong phòng tối)")]
        [SerializeField] private Light2D bloomLocalLight;
        [SerializeField] private float readyLocalIntensity = 0.5f;
        [SerializeField] private float flareLocalIntensity = 1.5f;

        [Header("Animation & Visuals (Chuẩn Unity Animator - Int 'BloomState': 0/1/2)")]
        [SerializeField] private Animator bloomAnimator;
        [SerializeField] private SpriteRenderer bloomRenderer;
        [SerializeField] private Color readyColor = new Color(0.25f, 0.95f, 0.85f);
        [SerializeField] private Color flareColor = new Color(1.0f, 0.95f, 0.6f);
        [SerializeField] private Color witheredColor = new Color(0.4f, 0.4f, 0.45f);
        [SerializeField] private ParticleSystem shockwaveVFX;

        [Header("Audio")]
        [SerializeField] private SoundData bloomFlareSFX;

        private Coroutine bloomRoutine;

        public BloomState State => state;
        public float TotalFlareDuration => burstInDuration + peakHoldDuration + fadeOutDuration;

        public event Action<BloomState> OnBloomStateChanged;

        private void Awake()
        {
            if (bloomAnimator == null) bloomAnimator = GetComponentInChildren<Animator>();
            if (bloomRenderer == null) bloomRenderer = GetComponentInChildren<SpriteRenderer>();
            if (bloomLocalLight == null) bloomLocalLight = GetComponentInChildren<Light2D>();

            SetState(BloomState.Ready);
            if (ambientRoomLight != null) ambientRoomLight.intensity = darkIntensity;
        }

        /// <summary>LightProjectile gọi qua IDamageable hoặc gọi thẳng OnHitByLightProjectile().</summary>
        public void TakeDamage(int amount)
        {
            OnHitByLightProjectile();
        }

        [ContextMenu("Test: Hit By LightProjectile (Kích hoạt 8s -> Hồi 60s)")]
        public void OnHitByLightProjectile()
        {
            if (state != BloomState.Ready) return;

            if (bloomRoutine != null) StopCoroutine(bloomRoutine);
            bloomRoutine = StartCoroutine(RadiantFlareRoutine());
        }

        private IEnumerator RadiantFlareRoutine()
        {
            SetState(BloomState.FlareActive);
            AudioManager.Instance?.PlaySFX(bloomFlareSFX, transform.position);
            if (shockwaveVFX != null) shockwaveVFX.Play();

            // Pha 1 (0 -> 1s): Bùng nổ sóng sáng 0.2 -> 1.0
            yield return LerpLightIntensity(darkIntensity, peakIntensity, burstInDuration);

            // Pha 2 (1 -> 6s): Duy trì sáng cực đại đúng 5.0s
            yield return WaitGameTime(peakHoldDuration);

            // Pha 3 (6 -> 8s): Mờ dần về tối 1.0 -> 0.2 và héo xám
            yield return LerpLightIntensity(peakIntensity, darkIntensity, fadeOutDuration);
            SetState(BloomState.Withered);

            // Pha 4: Chờ hồi phục đúng 60.0s rồi trở về Ready
            yield return WaitGameTime(rechargeDuration);
            ResetToReady();
        }

        private IEnumerator LerpLightIntensity(float from, float to, float duration)
        {
            if (duration <= 0f)
            {
                if (ambientRoomLight != null) ambientRoomLight.intensity = to;
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                if (ambientRoomLight != null)
                {
                    ambientRoomLight.intensity = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
                }
                yield return null;
            }

            if (ambientRoomLight != null) ambientRoomLight.intensity = to;
        }

        private IEnumerator WaitGameTime(float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        [ContextMenu("Test: Reset To Ready Ngay Lập Tức")]
        public void ResetToReady()
        {
            if (bloomRoutine != null)
            {
                StopCoroutine(bloomRoutine);
                bloomRoutine = null;
            }
            if (ambientRoomLight != null) ambientRoomLight.intensity = darkIntensity;
            SetState(BloomState.Ready);
        }

        private void SetState(BloomState newState)
        {
            state = newState;
            int stateInt = (int)state; // Ready = 0, FlareActive = 1, Withered = 2

            if (bloomAnimator != null)
            {
                if (bloomRenderer != null) bloomRenderer.color = Color.white;
                bloomAnimator.SetInteger(BloomStateHash, stateInt);
            }
            else if (bloomRenderer != null)
            {
                bloomRenderer.color = state switch
                {
                    BloomState.Ready => readyColor,
                    BloomState.FlareActive => flareColor,
                    BloomState.Withered => witheredColor,
                    _ => Color.white
                };
            }

            if (bloomLocalLight != null)
            {
                switch (state)
                {
                    case BloomState.Ready:
                        bloomLocalLight.color = readyColor;
                        bloomLocalLight.intensity = readyLocalIntensity;
                        break;
                    case BloomState.FlareActive:
                        bloomLocalLight.color = flareColor;
                        bloomLocalLight.intensity = flareLocalIntensity;
                        break;
                    case BloomState.Withered:
                        bloomLocalLight.intensity = 0f;
                        break;
                }
            }

            OnBloomStateChanged?.Invoke(state);
            Debug.Log($"[RadiantBloom] {name} -> {state}");
        }
    }
}
