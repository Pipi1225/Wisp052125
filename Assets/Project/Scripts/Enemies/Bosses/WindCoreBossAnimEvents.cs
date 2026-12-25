using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.Core.CameraSystem;

namespace CradleOfLight.Enemies.Bosses
{
    /// <summary>
    /// Animation Event bridge attached to the Visuals child object (alongside WindCoreBoss's Animator):
    /// - Attack.anim: calls TriggerShardAttack() on the sky-launch frame and EndAction() near the end of the clip.
    /// - Telegraph.anim: calls TriggerShockwave() on the wave release frame and EndAction() near the end of the clip.
    /// - Dead.anim: optionally calls PlayShatterSFX() on the collapse/fade frame (works even after parent Boss is destroyed).
    /// </summary>
    public class WindCoreBossAnimEvents : MonoBehaviour
    {
        [SerializeField] private WindCoreBoss windCoreBoss;
        [SerializeField] private SoundData detachedDeadSFX;
        [SerializeField] private float deadShakeIntensity = 0.40f;
        [SerializeField] private float deadShakeDuration = 0.40f;

        private void Awake()
        {
            if (windCoreBoss == null)
            {
                windCoreBoss = GetComponentInParent<WindCoreBoss>();
            }
        }

        /// <summary>Called by WindCoreBoss.Die() before detaching Visuals to retain audio after destruction.</summary>
        public void PrepareDetachedShatter(SoundData deadSFX)
        {
            if (deadSFX != null)
            {
                detachedDeadSFX = deadSFX;
            }
        }

        /// <summary>Animation Event on Attack.anim: spawns sky-falling shard projectiles above the Player.</summary>
        public void TriggerShardAttack()
        {
            if (windCoreBoss == null) windCoreBoss = GetComponentInParent<WindCoreBoss>();
            windCoreBoss?.TriggerShardAttack();
        }

        /// <summary>Animation Event on Telegraph.anim: releases the shockwave ring (0 damage during intro cinematic).</summary>
        public void TriggerShockwave()
        {
            if (windCoreBoss == null) windCoreBoss = GetComponentInParent<WindCoreBoss>();
            windCoreBoss?.TriggerShockwave();
        }

        /// <summary>Animation Event near the end of Attack.anim or Telegraph.anim: ends the action and restarts cooldown.</summary>
        public void EndAction()
        {
            if (windCoreBoss == null) windCoreBoss = GetComponentInParent<WindCoreBoss>();
            windCoreBoss?.EndAction();
        }

        /// <summary>Backward-compatible alias for EndAction().</summary>
        public void EndTelegraph() => EndAction();

        /// <summary>Animation Event on Dead.anim if Play Dead SFX By Animation Event is enabled.</summary>
        public void PlayShatterSFX()
        {
            if (windCoreBoss != null)
            {
                windCoreBoss.PlayShatterSFX();
                return;
            }

            AudioManager.Instance?.PlaySFX(detachedDeadSFX, transform.position);
            CameraFollow2D.Instance?.TriggerShake(deadShakeIntensity, deadShakeDuration);
        }
    }
}
