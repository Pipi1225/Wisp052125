using UnityEngine;

namespace CradleOfLight.Enemies.AI
{
    /// <summary>
    /// Animation Event bridge attached to the Visuals child object (alongside ShadowSpitter's Animator):
    /// - Shooting.anim: calls TriggerShoot() on the firing frame and EndShoot() on the final frame.
    /// </summary>
    public class ShadowSpitterAnimEvents : MonoBehaviour
    {
        [SerializeField] private ShadowSpitter shadowSpitter;

        private void Awake()
        {
            if (shadowSpitter == null)
            {
                shadowSpitter = GetComponentInParent<ShadowSpitter>();
            }
        }

        /// <summary>Animation Event on the Shooting clip: fires the projectile on this exact frame.</summary>
        public void TriggerShoot()
        {
            if (shadowSpitter == null) shadowSpitter = GetComponentInParent<ShadowSpitter>();
            shadowSpitter?.TriggerShoot();
        }

        /// <summary>Animation Event on the final frame of the Shooting clip: finishes shooting and starts the Idle rest timer.</summary>
        public void EndShoot()
        {
            if (shadowSpitter == null) shadowSpitter = GetComponentInParent<ShadowSpitter>();
            shadowSpitter?.EndShoot();
        }
    }
}
