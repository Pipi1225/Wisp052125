using UnityEngine;

namespace CradleOfLight.Enemies.AI
{
    /// <summary>
    /// Cầu nối Animation Event gắn lên object con Visuals (cùng chỗ với Animator của ShadowSpitter):
    /// - Shooting.anim: gọi TriggerShoot() ở frame bắn đạn, gọi EndShoot() ở frame cuối clip.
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

        /// <summary>Animation Event trên clip Shooting: bắn đạn đúng tại frame này.</summary>
        public void TriggerShoot()
        {
            if (shadowSpitter == null) shadowSpitter = GetComponentInParent<ShadowSpitter>();
            shadowSpitter?.TriggerShoot();
        }

        /// <summary>Animation Event ở frame cuối clip Shooting: kết thúc bắn để bắt đầu đếm thời gian nghỉ ở Idle.</summary>
        public void EndShoot()
        {
            if (shadowSpitter == null) shadowSpitter = GetComponentInParent<ShadowSpitter>();
            shadowSpitter?.EndShoot();
        }
    }
}
