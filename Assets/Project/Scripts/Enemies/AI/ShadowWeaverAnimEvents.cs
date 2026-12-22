using UnityEngine;

namespace CradleOfLight.Enemies.AI
{
    /// <summary>
    /// Animation Event bridge attached to the Visuals child GameObject (alongside ShadowWeaver's Animator):
    /// - Shoot.anim: calls TriggerShoot() on the web-release frame and EndShoot() at the end of the clip.
    /// </summary>
    public class ShadowWeaverAnimEvents : MonoBehaviour
    {
        [SerializeField] private ShadowWeaver shadowWeaver;

        private void Awake()
        {
            if (shadowWeaver == null)
            {
                shadowWeaver = GetComponentInParent<ShadowWeaver>();
            }
        }

        /// <summary>Animation Event on Shoot.anim: fires the web projectile on this frame.</summary>
        public void TriggerShoot()
        {
            if (shadowWeaver == null) shadowWeaver = GetComponentInParent<ShadowWeaver>();
            shadowWeaver?.TriggerShoot();
        }

        /// <summary>Animation Event at the end of Shoot.anim: finishes the attack to restart the hover cooldown.</summary>
        public void EndShoot()
        {
            if (shadowWeaver == null) shadowWeaver = GetComponentInParent<ShadowWeaver>();
            shadowWeaver?.EndShoot();
        }
    }
}
