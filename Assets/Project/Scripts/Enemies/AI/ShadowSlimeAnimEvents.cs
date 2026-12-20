using UnityEngine;

namespace CradleOfLight.Enemies.AI
{
    /// <summary>
    /// Cầu nối Animation Event gắn lên object con Visuals (cùng chỗ với Animator của ShadowSlime):
    /// - Spawning.anim: gọi TriggerShoot() ở frame bắn đạn, gọi EndTelegraph() ở frame cuối clip.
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

        /// <summary>Animation Event trên clip Spawning: bắn đạn đúng tại frame này.</summary>
        public void TriggerShoot()
        {
            if (shadowSlime == null) shadowSlime = GetComponentInParent<ShadowSlime>();
            shadowSlime?.TriggerShoot();
        }

        /// <summary>Animation Event ở frame cuối clip Spawning: kết thúc Telegraph để bắt đầu đếm thời gian nghỉ ở Idle.</summary>
        public void EndTelegraph()
        {
            if (shadowSlime == null) shadowSlime = GetComponentInParent<ShadowSlime>();
            shadowSlime?.EndTelegraph();
        }
    }
}
