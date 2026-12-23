using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.Core.CameraSystem;

namespace CradleOfLight.Enemies.Bosses
{
    /// <summary>
    /// Animation Event bridge attached to the Visuals child object (alongside WindCoreBoss's Animator):
    /// - Telegraph.anim: calls TriggerShockwave() on the wave release frame and EndTelegraph() near the end of the clip.
    /// - Shatter.anim: calls PlayShatterSFX() on the core explosion frame (works even after the parent Boss is destroyed).
    /// </summary>
    public class WindCoreBossAnimEvents : MonoBehaviour
    {
        [SerializeField] private WindCoreBoss windCoreBoss;
        [SerializeField] private SoundData detachedShatterSFX;
        [SerializeField] private float shatterShakeIntensity = 0.40f;
        [SerializeField] private float shatterShakeDuration = 0.40f;

        private void Awake()
        {
            if (windCoreBoss == null)
            {
                windCoreBoss = GetComponentInParent<WindCoreBoss>();
            }
        }

        /// <summary>Called by WindCoreBoss.Die() before detaching Visuals to retain shatter audio after destruction.</summary>
        public void PrepareDetachedShatter(SoundData shatterSFX)
        {
            if (shatterSFX != null)
            {
                detachedShatterSFX = shatterSFX;
            }
        }

        /// <summary>Animation Event on the Telegraph clip: releases the shockwave ring (and optional Phase 2 volley).</summary>
        public void TriggerShockwave()
        {
            if (windCoreBoss == null) windCoreBoss = GetComponentInParent<WindCoreBoss>();
            windCoreBoss?.TriggerShockwave();
        }

        /// <summary>Animation Event near the end of the Telegraph clip: ends Telegraph and resumes the attack timer.</summary>
        public void EndTelegraph()
        {
            if (windCoreBoss == null) windCoreBoss = GetComponentInParent<WindCoreBoss>();
            windCoreBoss?.EndTelegraph();
        }

        /// <summary>Animation Event on the explosion frame of the Shatter clip.</summary>
        public void PlayShatterSFX()
        {
            if (windCoreBoss != null)
            {
                windCoreBoss.PlayShatterSFX();
                return;
            }

            AudioManager.Instance?.PlaySFX(detachedShatterSFX, transform.position);
            CameraFollow2D.Instance?.TriggerShake(shatterShakeIntensity, shatterShakeDuration);
        }
    }
}
