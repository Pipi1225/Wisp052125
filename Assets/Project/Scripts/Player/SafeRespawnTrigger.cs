using System;
using UnityEngine;

namespace CradleOfLight.Player
{
    /// <summary>
    /// Trigger line using EdgeCollider2D (IsTrigger) linked to an intentional Respawn point.
    /// When the Wisp enters or exits this line, PlayerStats's safe respawn point (lastSafeGroundedPos)
    /// is updated accurately to respawnPoint.
    /// </summary>
    [RequireComponent(typeof(EdgeCollider2D))]
    public class SafeRespawnTrigger : MonoBehaviour
    {
        [Header("Respawn Point")]
        [Tooltip("Drag a Transform marking the safe respawn position here. Leave empty to use this object's position.")]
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

        /// <summary>PlayerStats subscribes to this event to explicitly update lastSafeGroundedPos.</summary>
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

            // Draw connecting line between the EdgeCollider2D trigger and the Respawn point
            if (respawnPoint != null)
            {
                Gizmos.color = new Color(pointColor.r, pointColor.g, pointColor.b, 0.5f);
                Gizmos.DrawLine(transform.position, target);
            }
        }
#endif
    }
}
