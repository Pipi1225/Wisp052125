using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CradleOfLight.Player
{
    /// <summary>
    /// Manages the Wisp's URP 2D Point Light aura (base radius 4.0 units, expandable 1.5x to 6.0 units)
    /// and diegetic shrink/flicker feedback when taking damage.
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

        /// <summary>Scales the light aura radius (called by UpgradeManager with mult = 1.5f -> 6.0 units).</summary>
        public void SetAuraScale(float mult)
        {
            currentRadius = baseRadius * Mathf.Max(0.1f, mult);
            ApplyRadius(currentRadius);
        }

        /// <summary>Briefly shrinks and flickers the light aura when the Wisp takes damage (wired to stats.OnDamaged).</summary>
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
