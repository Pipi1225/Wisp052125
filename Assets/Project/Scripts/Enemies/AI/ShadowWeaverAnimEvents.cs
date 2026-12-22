using UnityEngine;

namespace CradleOfLight.Enemies.AI
{
    /// <summary>
    /// Cầu nối Animation Event gắn lên object con Visuals (cùng chỗ với Animator của ShadowWeaver):
    /// - Shoot.anim: gọi TriggerShoot() ở frame nhả tơ, gọi EndShoot() ở frame cuối clip.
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

        /// <summary>Animation Event trên clip Shoot: bắn đạn tơ đúng tại frame này.</summary>
        public void TriggerShoot()
        {
            if (shadowWeaver == null) shadowWeaver = GetComponentInParent<ShadowWeaver>();
            shadowWeaver?.TriggerShoot();
        }

        /// <summary>Animation Event ở frame cuối clip Shoot: kết thúc đòn bắn để đếm lại chu kỳ nghỉ.</summary>
        public void EndShoot()
        {
            if (shadowWeaver == null) shadowWeaver = GetComponentInParent<ShadowWeaver>();
            shadowWeaver?.EndShoot();
        }
    }
}
