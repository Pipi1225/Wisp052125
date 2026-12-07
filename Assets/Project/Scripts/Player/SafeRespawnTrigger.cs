using System;
using UnityEngine;

namespace CradleOfLight.Player
{
    /// <summary>
    /// Vạch kích hoạt bằng EdgeCollider2D (IsTrigger) nối với 1 điểm Respawn đặt có chủ đích.
    /// Khi Tinh linh đi vào hoặc rời khỏi vạch này, điểm respawn an toàn (lastSafeGroundedPos)
    /// của PlayerStats sẽ được cập nhật chính xác tới respawnPoint.
    /// </summary>
    [RequireComponent(typeof(EdgeCollider2D))]
    public class SafeRespawnTrigger : MonoBehaviour
    {
        [Header("Respawn Point")]
        [Tooltip("Kéo Transform đánh dấu vị trí hồi sinh an toàn vào đây. Để trống sẽ dùng vị trí của chính object này.")]
        [SerializeField] private Transform respawnPoint;

        [Header("Trigger Settings")]
        [SerializeField] private bool triggerOnEnter = true;
        [SerializeField] private bool triggerOnExit = true;
        [SerializeField] private bool oneTimeOnly = false;

        [Header("Scene View Gizmos")]
        [SerializeField] private Color edgeColor = new Color(0.2f, 1f, 0.55f, 0.9f);
        [SerializeField] private Color pointColor = new Color(1f, 0.9f, 0.25f, 0.95f);

        private EdgeCollider2D edgeCollider;
        private bool hasTriggered;

        public Vector2 RespawnPosition => respawnPoint != null ? (Vector2)respawnPoint.position : (Vector2)transform.position;

        /// <summary>PlayerStats lắng nghe sự kiện này để cập nhật lastSafeGroundedPos có chủ đích.</summary>
        public static event Action<GameObject, Vector2> OnRespawnPointTriggered;

        private void Reset()
        {
            edgeCollider = GetComponent<EdgeCollider2D>();
            if (edgeCollider != null)
            {
                edgeCollider.isTrigger = true;
            }
        }

        private void Awake()
        {
            edgeCollider = GetComponent<EdgeCollider2D>();
            if (edgeCollider != null)
            {
                edgeCollider.isTrigger = true;
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!triggerOnEnter) return;
            TryApplyRespawnPoint(other);
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (!triggerOnExit) return;
            TryApplyRespawnPoint(other);
        }

        private void TryApplyRespawnPoint(Collider2D other)
        {
            if (oneTimeOnly && hasTriggered) return;
            if (!other.CompareTag("Player")) return;

            hasTriggered = true;
            Vector2 targetPos = RespawnPosition;
            OnRespawnPointTriggered?.Invoke(other.gameObject, targetPos);
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            EdgeCollider2D edge = edgeCollider != null ? edgeCollider : GetComponent<EdgeCollider2D>();
            if (edge != null && edge.pointCount >= 2)
            {
                Gizmos.color = edgeColor;
                Vector2[] pts = edge.points;
                for (int i = 0; i < pts.Length - 1; i++)
                {
                    Vector3 a = transform.TransformPoint(pts[i]);
                    Vector3 b = transform.TransformPoint(pts[i + 1]);
                    Gizmos.DrawLine(a, b);
                }
            }

            Vector3 target = RespawnPosition;
            Gizmos.color = pointColor;
            Gizmos.DrawWireSphere(target, 0.35f);
            Gizmos.DrawLine(target + Vector3.left * 0.2f, target + Vector3.right * 0.2f);
            Gizmos.DrawLine(target + Vector3.down * 0.2f, target + Vector3.up * 0.2f);

            // Vẽ dây nối giữa vạch EdgeCollider2D và điểm Respawn
            if (respawnPoint != null)
            {
                Gizmos.color = new Color(pointColor.r, pointColor.g, pointColor.b, 0.5f);
                Gizmos.DrawLine(transform.position, target);
            }
        }
#endif
    }
}
