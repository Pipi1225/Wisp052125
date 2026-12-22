using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.Core.CameraSystem;

namespace CradleOfLight.Enemies.Bosses
{
    /// <summary>
    /// Animation Event bridge attached to the Visuals child object (alongside TutorialDarkCore's Animator):
    /// - Telegraph.anim: calls TriggerShockwave() on the wave release frame and EndTelegraph() on the final frame.
    /// - Shatter.anim: calls PlayShatterSFX() on the crystal explosion frame (works independently even after the parent Boss is destroyed).
    /// </summary>
    public class TutorialDarkCoreAnimEvents : MonoBehaviour
    {
        [SerializeField] private TutorialDarkCore darkCore;
        [SerializeField] private SoundData detachedShatterSFX;
        [SerializeField] private float shatterShakeIntensity = 0.35f;
        [SerializeField] private float shatterShakeDuration = 0.35f;

        private void Awake()
        {
            if (darkCore == null)
            {
                darkCore = GetComponentInParent<TutorialDarkCore>();
            }
        }

        /// <summary>Called by TutorialDarkCore.Die() before detaching Visuals to retain the shatter SFX after the parent Boss is destroyed.</summary>
        public void PrepareDetachedShatter(SoundData shatterSFX)
        {
            if (shatterSFX != null)
            {
                detachedShatterSFX = shatterSFX;
            }
        }

        /// <summary>Animation Event on the Telegraph clip: releases the Shockwave on this exact frame.</summary>
        public void TriggerShockwave()
        {
            if (darkCore == null) darkCore = GetComponentInParent<TutorialDarkCore>();
            darkCore?.TriggerShockwave();
        }

        /// <summary>Animation Event on the final frame of the Telegraph clip: ends Telegraph and begins the Idle rest timer.</summary>
        public void EndTelegraph()
        {
            if (darkCore == null) darkCore = GetComponentInParent<TutorialDarkCore>();
            darkCore?.EndTelegraph();
        }

        /// <summary>Animation Event on the crystal shatter frame (e.g., Frame 5) of the Shatter clip.</summary>
        public void PlayShatterSFX()
        {
            if (darkCore != null)
            {
                darkCore.PlayShatterSFX();
                return;
            }

            AudioManager.Instance?.PlaySFX(detachedShatterSFX, transform.position);
            CameraFollow2D.Instance?.TriggerShake(shatterShakeIntensity, shatterShakeDuration);
        }
    }
}
