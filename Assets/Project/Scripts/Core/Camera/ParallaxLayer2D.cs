using UnityEngine;

namespace CradleOfLight.Core.CameraSystem
{
    /// <summary>
    /// Lightweight 2D background parallax effect (runs after CameraFollow2D) with optional infinite horizontal looping
    /// and automatic snap-to-player alignment upon entering a scene.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class ParallaxLayer2D : MonoBehaviour
    {
        [SerializeField] private UnityEngine.Camera targetCamera;
        [SerializeField, Range(0f, 1f)] private float parallaxFactorX = 0.6f;
        [SerializeField, Range(0f, 1f)] private float parallaxFactorY = 0.9f;
        [SerializeField] private bool infiniteLoopX = true;

        [Header("Initial Snap on Scene Entry")]
        [Tooltip("Automatically teleports this background layer to the Player's position when entering the scene.")]
        [SerializeField] private bool snapToPlayerOnStart = true;
        [SerializeField] private bool snapX = true;
        [SerializeField] private bool snapY = true;
        [Tooltip("Optional offset added to the Player position when snapping on start.")]
        [SerializeField] private Vector2 snapOffset = Vector2.zero;

        [Header("Auto Scale Y for Camera Zoom-Out")]
        [Tooltip("Automatically stretches only localScale.y so this background fills the full camera height when zooming out (e.g. Boss Room).")]
        [SerializeField] private bool autoScaleYToCameraHeight = true;
        [Tooltip("Extra vertical margin ratio (0.08 = +8%) so camera shake never reveals top/bottom edges.")]
        [SerializeField, Range(0f, 0.5f)] private float scaleYPaddingRatio = 0.08f;

        private Vector3 startLayerPosition;
        private Vector3 startCameraPosition;
        private Vector3 baseLocalScale;
        private float startOrthoSize = 5.0f;
        private float baseWorldHeightY;
        private float loopWidthX;
        private bool hasFinalizedInitialSnap;

        private void Start()
        {
            if (targetCamera == null) targetCamera = UnityEngine.Camera.main;
            if (targetCamera == null) return;

            startLayerPosition = transform.position;
            startCameraPosition = targetCamera.transform.position;
            baseLocalScale = transform.localScale;
            startOrthoSize = Mathf.Max(0.5f, targetCamera.orthographicSize);

            SpriteRenderer sr = GetComponent<SpriteRenderer>();
            if (sr == null) sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null && sr.sprite != null)
            {
                loopWidthX = sr.sprite.bounds.size.x * Mathf.Abs(sr.transform.lossyScale.x);
                float localSpriteH = sr.drawMode == SpriteDrawMode.Simple ? sr.sprite.bounds.size.y : sr.size.y;
                baseWorldHeightY = localSpriteH * Mathf.Abs(sr.transform.lossyScale.y);
            }

            if (snapToPlayerOnStart)
            {
                SnapToPlayerNow();
            }
        }

        private void LateUpdate()
        {
            if (targetCamera == null)
            {
                targetCamera = UnityEngine.Camera.main;
                if (targetCamera == null) return;
            }

            // Re-sync once on the first LateUpdate after portal/checkpoint spawn & CameraFollow2D snap finish
            if (snapToPlayerOnStart && !hasFinalizedInitialSnap)
            {
                hasFinalizedInitialSnap = true;
                SnapToPlayerNow();
            }

            if (autoScaleYToCameraHeight)
            {
                UpdateScaleYForCamera();
            }

            Vector3 camPos = targetCamera.transform.position;
            float offsetX = (camPos.x - startCameraPosition.x) * parallaxFactorX;
            float offsetY = (camPos.y - startCameraPosition.y) * parallaxFactorY;

            if (infiniteLoopX && loopWidthX > 0.01f)
            {
                float relativeDistX = camPos.x - (startLayerPosition.x + offsetX);
                if (Mathf.Abs(relativeDistX) >= loopWidthX)
                {
                    float steps = Mathf.Floor(Mathf.Abs(relativeDistX) / loopWidthX) * Mathf.Sign(relativeDistX);
                    startLayerPosition.x += steps * loopWidthX;
                }
            }

            transform.position = new Vector3(
                startLayerPosition.x + offsetX,
                startLayerPosition.y + offsetY,
                startLayerPosition.z
            );
        }

        private void UpdateScaleYForCamera()
        {
            if (targetCamera == null || !targetCamera.orthographic) return;

            float scaleFactorY;
            if (baseWorldHeightY > 0.01f)
            {
                float requiredHeight = 2f * targetCamera.orthographicSize * (1f + scaleYPaddingRatio);
                scaleFactorY = Mathf.Max(1f, requiredHeight / baseWorldHeightY);
            }
            else
            {
                float baseOrtho = CameraZoomController.Instance != null
                    ? CameraZoomController.Instance.BaseOrthoSize
                    : startOrthoSize;
                scaleFactorY = Mathf.Max(1f, (targetCamera.orthographicSize / Mathf.Max(0.1f, baseOrtho)) * (1f + scaleYPaddingRatio));
            }

            transform.localScale = new Vector3(baseLocalScale.x, baseLocalScale.y * scaleFactorY, baseLocalScale.z);
        }

        /// <summary>Teleports this parallax layer's anchor to the Player (or Camera fallback) and resets the parallax reference origin.</summary>
        public void SnapToPlayerNow()
        {
            if (targetCamera == null) targetCamera = UnityEngine.Camera.main;

            Vector3 anchorPos;
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                anchorPos = playerObj.transform.position;
            }
            else if (targetCamera != null)
            {
                anchorPos = targetCamera.transform.position;
            }
            else
            {
                return;
            }

            float targetX = snapX ? anchorPos.x + snapOffset.x : startLayerPosition.x;
            float targetY = snapY ? anchorPos.y + snapOffset.y : startLayerPosition.y;

            startLayerPosition = new Vector3(targetX, targetY, transform.position.z);
            transform.position = startLayerPosition;

            if (targetCamera != null)
            {
                startCameraPosition = targetCamera.transform.position;
            }
        }
    }
}
