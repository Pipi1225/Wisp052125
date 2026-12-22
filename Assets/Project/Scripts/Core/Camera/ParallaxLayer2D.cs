using UnityEngine;

namespace CradleOfLight.Core.CameraSystem
{
    /// <summary>
    /// Lightweight 2D background parallax effect (runs after CameraFollow2D) with optional infinite horizontal looping.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class ParallaxLayer2D : MonoBehaviour
    {
        [SerializeField] private UnityEngine.Camera targetCamera;
        [SerializeField, Range(0f, 1f)] private float parallaxFactorX = 0.6f;
        [SerializeField, Range(0f, 1f)] private float parallaxFactorY = 0.9f;
        [SerializeField] private bool infiniteLoopX = true;

        private Vector3 startLayerPosition;
        private Vector3 startCameraPosition;
        private float loopWidthX;

        private void Start()
        {
            if (targetCamera == null) targetCamera = UnityEngine.Camera.main;
            if (targetCamera == null) return;

            startLayerPosition = transform.position;
            startCameraPosition = targetCamera.transform.position;

            SpriteRenderer sr = GetComponent<SpriteRenderer>();
            if (sr == null) sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null && sr.sprite != null)
            {
                loopWidthX = sr.sprite.bounds.size.x * Mathf.Abs(sr.transform.lossyScale.x);
            }
        }

        private void LateUpdate()
        {
            if (targetCamera == null) return;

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
    }
}
