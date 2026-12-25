using UnityEngine;

namespace CradleOfLight.Enemies.AI
{
    /// <summary>
    /// Animation Event bridge attached to the Visuals child object (alongside ShadowSlime's Animator):
    /// - Spawning.anim: calls TriggerShoot() on the firing frame and EndTelegraph() on the final frame.
    /// </summary>
    public class ShadowSlimeAnimEvents : MonoBehaviour
    {
        [SerializeField] private ShadowSlime shadowSlime;

        private void Awake()
        {
            if (shadowSlime == null)
            {
                shadowSlime = GetComponentInParent<ShadowSlime>();
            }
        }

        /// <summary>Animation Event on the Spawning clip: fires the projectile on this exact frame.</summary>
        public void TriggerShoot()
        {
            if (shadowSlime == null) shadowSlime = GetComponentInParent<ShadowSlime>();
            shadowSlime?.TriggerShoot();
        }

        /// <summary>Animation Event on the final frame of the Spawning clip: ends Telegraph and begins the Idle rest timer.</summary>
        public void EndTelegraph()
        {
            if (shadowSlime == null) shadowSlime = GetComponentInParent<ShadowSlime>();
            shadowSlime?.EndTelegraph();
        }
    }
}
