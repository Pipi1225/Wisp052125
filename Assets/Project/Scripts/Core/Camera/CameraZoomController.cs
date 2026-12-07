using UnityEngine;

namespace CradleOfLight.Core.CameraSystem
{
    /// <summary>
    /// Điều khiển Dynamic Zoom cho Camera 2D Orthographic:
    /// phóng to +10% (baseOrthoSize * 0.9f) khi vào Bullet Time / thoại NPC,
    /// và thu lùi -15% (baseOrthoSize * 1.15f) khi vào đấu trường Boss.
    /// </summary>
    public class CameraZoomController : MonoBehaviour
    {
        public static CameraZoomController Instance { get; private set; }

        [Header("Camera & Base Size")]
        [SerializeField] private UnityEngine.Camera cam;
        [SerializeField, Min(0.5f)] private float baseOrthoSize = 5.0f;
        [SerializeField] private bool useCurrentOrthoAsBaseOnAwake = false;

        [Header("Dynamic Zoom Multipliers")]
        [SerializeField] private float bulletTimeMultiplier = 0.9f;  // Phóng to +10%
        [SerializeField] private float bossArenaMultiplier = 1.15f;  // Thu lùi -15%
        [SerializeField, Min(0.1f)] private float zoomSmoothSpeed = 6.0f;

        private bool isBulletTimeZoomed;
        private bool isBossArenaZoomed;
        private float targetOrthoSize;

        public float BaseOrthoSize => baseOrthoSize;
        public float TargetOrthoSize => targetOrthoSize;

        private void Awake()
        {
            Instance = this;
            if (cam == null) cam = GetComponent<UnityEngine.Camera>();
            if (cam == null) cam = UnityEngine.Camera.main;

            if (useCurrentOrthoAsBaseOnAwake && cam != null)
            {
                baseOrthoSize = cam.orthographicSize;
            }

            targetOrthoSize = baseOrthoSize;
            if (cam != null)
            {
                cam.orthographicSize = baseOrthoSize;
            }
        }

        private void Start()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnBulletTimeChanged += ZoomBulletTime;
            }
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnBulletTimeChanged -= ZoomBulletTime;
            }

            if (Instance == this) Instance = null;
        }

        private void LateUpdate()
        {
            if (cam == null) return;

            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;

            cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, targetOrthoSize, 1f - Mathf.Exp(-zoomSmoothSpeed * dt));
        }

        /// <summary>Phóng to +10% (baseOrthoSize * 0.9f) khi vào Bullet Time hoặc hội thoại NPC.</summary>
        public void ZoomBulletTime(bool inBulletTime)
        {
            isBulletTimeZoomed = inBulletTime;
            RecalculateTargetZoom();
        }

        /// <summary>Thu phóng lùi -15% (baseOrthoSize * 1.15f) để mở rộng tầm nhìn khi đấu Boss.</summary>
        public void ZoomBossArena(bool inArena)
        {
            isBossArenaZoomed = inArena;
            RecalculateTargetZoom();
        }

        public void SetBaseOrthoSize(float newBaseSize, bool snapImmediately = false)
        {
            baseOrthoSize = Mathf.Max(0.5f, newBaseSize);
            RecalculateTargetZoom();

            if (snapImmediately && cam != null)
            {
                cam.orthographicSize = targetOrthoSize;
            }
        }

        private void RecalculateTargetZoom()
        {
            float mult = 1.0f;
            if (isBossArenaZoomed) mult *= bossArenaMultiplier;
            if (isBulletTimeZoomed) mult *= bulletTimeMultiplier;

            targetOrthoSize = baseOrthoSize * mult;
        }
    }
}
