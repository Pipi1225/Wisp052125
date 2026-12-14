using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.Core.CameraSystem;

namespace CradleOfLight.Enemies.Bosses
{
    /// <summary>
    /// Cầu nối Animation Event gắn lên object con Visuals (cùng chỗ với Animator của TutorialDarkCore):
    /// - Telegraph.anim: gọi TriggerShockwave() ở frame bung sóng, gọi EndTelegraph() ở frame cuối clip.
    /// - Shatter.anim: gọi PlayShatterSFX() ở frame pha lê nổ tung (hoạt động độc lập cả sau khi Boss cha đã Destroy).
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

        /// <summary>Được TutorialDarkCore.Die() gọi trước khi tách Visuals để giữ lại SFX nổ khi Boss cha bị hủy.</summary>
        public void PrepareDetachedShatter(SoundData shatterSFX)
        {
            if (shatterSFX != null)
            {
                detachedShatterSFX = shatterSFX;
            }
        }

        /// <summary>Animation Event trên clip Telegraph: bung Shockwave đúng tại frame này.</summary>
        public void TriggerShockwave()
        {
            if (darkCore == null) darkCore = GetComponentInParent<TutorialDarkCore>();
            darkCore?.TriggerShockwave();
        }

        /// <summary>Animation Event ở frame cuối clip Telegraph: kết thúc Telegraph để bắt đầu đếm thời gian nghỉ ở Idle.</summary>
        public void EndTelegraph()
        {
            if (darkCore == null) darkCore = GetComponentInParent<TutorialDarkCore>();
            darkCore?.EndTelegraph();
        }

        /// <summary>Animation Event ở frame pha lê nổ tung (VD Frame 5) của clip Shatter.</summary>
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
