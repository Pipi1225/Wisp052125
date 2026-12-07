using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CradleOfLight.Player
{
    /// <summary>
    /// Quản lý quầng sáng URP 2D Light của Tinh linh (bán kính gốc 4.0 units, mở rộng 1.5x = 6.0 units)
    /// và hiệu ứng chớp nháy thu hẹp diegetic khi mất máu.
    /// </summary>
    public class PlayerLightAura : MonoBehaviour
    {
        [Header("URP 2D Light Reference")]
        [SerializeField] private Light2D pointLight;

        [Header("Aura Radius Settings")]
        [SerializeField, Min(0.1f)] private float baseRadius = 4.0f;
        [SerializeField, Range(0.05f, 0.9f)] private float innerRadiusRatio = 0.25f;

        [Header("Damage Flicker (Diegetic Feedback)")]
        [SerializeField] private float flickerDuration = 0.45f;
        [SerializeField] private float flickerInterval = 0.06f;
        [SerializeField, Range(0.2f, 1.0f)] private float damageRadiusScale = 0.65f;
        [SerializeField, Range(0.1f, 1.0f)] private float damageIntensityScale = 0.45f;

        private float currentRadius;
        private float baseIntensity = 1.0f;
        private Coroutine flickerRoutine;

        public float BaseRadius => baseRadius;
        public float CurrentRadius => currentRadius;

        private void Awake()
        {
            if (pointLight == null)
            {
                pointLight = GetComponentInChildren<Light2D>();
            }

            currentRadius = baseRadius;

            if (pointLight != null)
            {
                baseIntensity = pointLight.intensity > 0f ? pointLight.intensity : 1.0f;
                ApplyRadius(currentRadius);
            }
        }

        private void OnDisable()
        {
            if (flickerRoutine != null)
            {
                StopCoroutine(flickerRoutine);
                flickerRoutine = null;
            }

            RestoreNormalLight();
        }

        /// <summary>Mở rộng bán kính chiếu sáng (được UpgradeManager gọi với mult = 1.5f -> 6.0 units).</summary>
        public void SetAuraScale(float mult)
        {
            currentRadius = baseRadius * Mathf.Max(0.1f, mult);
            ApplyRadius(currentRadius);
        }

        /// <summary>Thu hẹp nhẹ và chớp nháy quầng sáng khi Tinh linh trúng sát thương (nối với stats.OnDamaged).</summary>
        public void TriggerDamageFlicker()
        {
            if (pointLight == null) return;

            if (flickerRoutine != null)
            {
                StopCoroutine(flickerRoutine);
            }

            flickerRoutine = StartCoroutine(DamageFlickerRoutine());
        }

        private IEnumerator DamageFlickerRoutine()
        {
            float shrunkRadius = currentRadius * damageRadiusScale;
            float dimmedIntensity = baseIntensity * damageIntensityScale;
            float elapsed = 0f;
            bool dimToggle = true;

            while (elapsed < flickerDuration)
            {
                if (pointLight != null)
                {
                    pointLight.intensity = dimToggle ? dimmedIntensity : baseIntensity;
                    ApplyRadius(dimToggle ? shrunkRadius : Mathf.Lerp(shrunkRadius, currentRadius, elapsed / flickerDuration));
                }

                dimToggle = !dimToggle;
                yield return new WaitForSecondsRealtime(flickerInterval);
                elapsed += flickerInterval;
            }

            RestoreNormalLight();
            flickerRoutine = null;
        }

        private void RestoreNormalLight()
        {
            if (pointLight == null) return;

            pointLight.intensity = baseIntensity;
            ApplyRadius(currentRadius);
        }

        private void ApplyRadius(float outerRadius)
        {
            if (pointLight == null) return;

            pointLight.pointLightOuterRadius = outerRadius;
            pointLight.pointLightInnerRadius = outerRadius * innerRadiusRatio;
        }
    }
}
