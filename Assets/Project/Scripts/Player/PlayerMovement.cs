using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CradleOfLight.Player
{
    /// <summary>
    /// Module di chuyển cơ bản của Tinh linh: chạy ngang có gia tốc/ma sát, nhảy (Space),
    /// Coyote Time, rơi xuyên sàn một chiều (S/↓ + Space) và tương tác hệ số tốc độ gió.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public class PlayerMovement : MonoBehaviour
    {
        [Header("Horizontal Movement")]
        [SerializeField] private float moveSpeed = 4.5f;
        [SerializeField, Min(0.001f)] private float accelTime = 0.15f;
        [SerializeField, Min(0.001f)] private float decelTime = 0.10f;

        [Header("Jump & Gravity")]
        [SerializeField] private float jumpForce = 12.0f;
        [SerializeField] private float gravity = 25.0f;
        [SerializeField] private float coyoteDuration = 0.1f;

        [Header("One-Way Platform")]
        [SerializeField] private float dropThroughDuration = 0.3f;
        [SerializeField] private float dropDownNudgeSpeed = 1.5f;

        [Header("Ground Detection")]
        [SerializeField] private LayerMask groundLayer;
        [SerializeField] private LayerMask oneWayPlatformLayer;
        [SerializeField] private float groundCheckDistance = 0.08f;
        [SerializeField, Range(0.5f, 1.0f)] private float groundCheckRadiusScale = 0.9f;
        [SerializeField, Range(0.1f, 0.99f)] private float minGroundNormalY = 0.65f;

        [Header("Visuals")]
        [SerializeField] private Transform visualRoot;

        private Rigidbody2D rb;
        private CircleCollider2D circleCollider;

        private Vector2 moveInput;
        private bool isGrounded;
        private bool wasGrounded;
        private bool isOnSolidGround;
        private bool isOnOneWayPlatform;
        private bool isOneWayDropping;
        private bool isMovementLocked;

        private float coyoteTimer;
        private float windSpeedMultiplier = 1.0f;
        private float gravityMultiplier = 1.0f;
        private int facingDirection = 1;

        private readonly RaycastHit2D[] groundHits = new RaycastHit2D[8];
        private readonly Collider2D[] overlapBuffer = new Collider2D[8];
        private readonly List<Collider2D> currentOneWayColliders = new List<Collider2D>(4);
        private readonly List<Collider2D> ignoredOneWayColliders = new List<Collider2D>(4);
        private Coroutine dropThroughRoutine;

        public bool IsGrounded => isGrounded;
        public bool IsOnOneWayPlatform => isOnOneWayPlatform;
        public bool IsOneWayDropping => isOneWayDropping;
        public bool IsMovementLocked => isMovementLocked;
        public float CoyoteTimer => coyoteTimer;
        public bool CanJump => !isMovementLocked && (isGrounded || coyoteTimer > 0f);
        public int FacingDirection => facingDirection;
        public float WindSpeedMultiplier => windSpeedMultiplier;
        public float MoveSpeed => moveSpeed;
        public float JumpForce => jumpForce;
        public float Gravity => gravity;

        public event Action OnJumped;
        public event Action OnLanded;
        public event Action<Vector2> OnSafeGroundUpdated;

        private void Reset()
        {
            groundLayer = LayerMask.GetMask("Ground");
            oneWayPlatformLayer = LayerMask.GetMask("OneWayPlatform");
        }

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            circleCollider = GetComponent<CircleCollider2D>();

            if (groundLayer.value == 0)
            {
                groundLayer = LayerMask.GetMask("Ground");
            }

            if (oneWayPlatformLayer.value == 0)
            {
                oneWayPlatformLayer = LayerMask.GetMask("OneWayPlatform");
            }

            ApplyGravityScale();
        }

        private void OnDisable()
        {
            RestoreIgnoredOneWayPlatforms();
        }

        private void FixedUpdate()
        {
            if (rb == null || circleCollider == null || !rb.simulated) return;

            UpdateGroundState();
            UpdateCoyoteTime();
            ApplyHorizontalMovement();
        }

        /// <summary>
        /// Cập nhật vector đầu vào di chuyển ngang từ PlayerController.
        /// </summary>
        public void Move(Vector2 input)
        {
            moveInput = input;

            if (!isMovementLocked && Mathf.Abs(moveInput.x) > 0.01f)
            {
                UpdateFacing(moveInput.x > 0f ? 1 : -1);
            }
        }

        /// <summary>
        /// Thực hiện nhảy khi đang đứng đất hoặc còn trong khoảng Coyote Time (0.1s).
        /// </summary>
        public void Jump()
        {
            if (!CanJump) return;

            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
            coyoteTimer = 0f;
            isGrounded = false;
            isOnSolidGround = false;
            isOnOneWayPlatform = false;

            OnJumped?.Invoke();
        }

        /// <summary>
        /// Bỏ qua va chạm với sàn một chiều (OneWayPlatform) trong 0.3s khi bấm S/↓ + Space.
        /// </summary>
        public void DropThroughPlatform()
        {
            if (isMovementLocked || isOneWayDropping || !isOnOneWayPlatform || currentOneWayColliders.Count == 0)
            {
                return;
            }

            if (dropThroughRoutine != null)
            {
                StopCoroutine(dropThroughRoutine);
                RestoreIgnoredOneWayPlatforms();
            }

            dropThroughRoutine = StartCoroutine(DropThroughRoutine());
        }

        /// <summary>
        /// Khóa/mở điều khiển di chuyển ngang và nhảy (dùng cho Bullet Time, Knockback, Dash, Launch).
        /// Không tự xóa vận tốc hiện có để tránh cắt ngang lực đẩy Knockback/Dash/Launch.
        /// </summary>
        public void SetMovementLock(bool isLocked)
        {
            isMovementLocked = isLocked;
        }

        /// <summary>
        /// Dừng vận tốc ngang tức thì (hữu ích khi vào Bullet Time hoặc Cutscene).
        /// </summary>
        public void StopHorizontalVelocity()
        {
            if (rb == null) return;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        }

        /// <summary>
        /// Được WindZone gọi khi Tinh linh đi vào/ra vùng gió ngang (xuôi gió 1.3f, ngược gió 0.5f, bình thường 1.0f).
        /// </summary>
        public void SetWindSpeedMultiplier(float mult)
        {
            windSpeedMultiplier = Mathf.Max(0f, mult);
        }

        /// <summary>
        /// Điều chỉnh hệ số trọng lực tạm thời (VD: 0.1f cho Bullet Time, 0f cho Air Dash / Launch thẳng).
        /// </summary>
        public void SetGravityMultiplier(float mult)
        {
            gravityMultiplier = Mathf.Max(0f, mult);
            ApplyGravityScale();
        }

        public void ResetGravityMultiplier()
        {
            SetGravityMultiplier(1.0f);
        }

        private void ApplyGravityScale()
        {
            if (rb == null) return;

            float worldGravityMag = Mathf.Abs(Physics2D.gravity.y);
            float baseScale = worldGravityMag > 0.001f ? (gravity / worldGravityMag) : 1f;
            rb.gravityScale = baseScale * gravityMultiplier;
        }

        private void ApplyHorizontalMovement()
        {
            if (isMovementLocked) return;

            float effectiveMaxSpeed = moveSpeed * windSpeedMultiplier;
            float targetVelocityX = Mathf.Clamp(moveInput.x, -1f, 1f) * effectiveMaxSpeed;

            float accelRate = accelTime > 0f ? (effectiveMaxSpeed / accelTime) : float.MaxValue;
            float decelRate = decelTime > 0f ? (effectiveMaxSpeed / decelTime) : float.MaxValue;

            bool hasHorizontalInput = Mathf.Abs(moveInput.x) > 0.01f;
            bool isReversing = hasHorizontalInput && (rb.linearVelocity.x * moveInput.x < -0.01f);

            float rate = hasHorizontalInput
                ? (isReversing ? Mathf.Max(accelRate, decelRate) : accelRate)
                : decelRate;

            float nextVelocityX = Mathf.MoveTowards(rb.linearVelocity.x, targetVelocityX, rate * Time.fixedDeltaTime);
            rb.linearVelocity = new Vector2(nextVelocityX, rb.linearVelocity.y);
        }

        private void UpdateGroundState()
        {
            wasGrounded = isGrounded;
            isOnSolidGround = false;
            isOnOneWayPlatform = false;
            currentOneWayColliders.Clear();

            int combinedMask = groundLayer.value | oneWayPlatformLayer.value;
            if (combinedMask == 0)
            {
                isGrounded = false;
                return;
            }

            ContactFilter2D filter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = combinedMask,
                useTriggers = false
            };

            Vector2 origin = circleCollider.bounds.center;
            float worldRadius = circleCollider.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
            float castRadius = worldRadius * groundCheckRadiusScale;
            float castDistance = (worldRadius - castRadius) + groundCheckDistance;

            int hitCount = Physics2D.CircleCast(origin, castRadius, Vector2.down, filter, groundHits, castDistance);

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit2D hit = groundHits[i];
                Collider2D hitCol = hit.collider;

                if (hitCol == null || hitCol == circleCollider) continue;
                if (ignoredOneWayColliders.Contains(hitCol)) continue;
                if (hit.normal.y < minGroundNormalY) continue;

                int hitLayerBit = 1 << hitCol.gameObject.layer;

                if ((groundLayer.value & hitLayerBit) != 0)
                {
                    isOnSolidGround = true;
                }
                else if ((oneWayPlatformLayer.value & hitLayerBit) != 0)
                {
                    if (!isOneWayDropping && rb.linearVelocity.y <= 0.1f && hit.point.y <= origin.y - (worldRadius * 0.5f))
                    {
                        isOnOneWayPlatform = true;
                        if (!currentOneWayColliders.Contains(hitCol))
                        {
                            currentOneWayColliders.Add(hitCol);
                        }
                    }
                }
            }

            isGrounded = (isOnSolidGround || isOnOneWayPlatform) && rb.linearVelocity.y <= 0.1f;

            if (isGrounded && !wasGrounded)
            {
                OnLanded?.Invoke();
            }

            if (isGrounded && isOnSolidGround)
            {
                OnSafeGroundUpdated?.Invoke(rb.position);
            }
        }

        private void UpdateCoyoteTime()
        {
            if (isGrounded)
            {
                coyoteTimer = coyoteDuration;
            }
            else if (coyoteTimer > 0f)
            {
                coyoteTimer = Mathf.Max(0f, coyoteTimer - Time.fixedDeltaTime);
            }
        }

        private IEnumerator DropThroughRoutine()
        {
            isOneWayDropping = true;
            isGrounded = false;
            isOnOneWayPlatform = false;
            coyoteTimer = 0f;

            ignoredOneWayColliders.Clear();
            for (int i = 0; i < currentOneWayColliders.Count; i++)
            {
                Collider2D col = currentOneWayColliders[i];
                if (col == null) continue;

                Physics2D.IgnoreCollision(circleCollider, col, true);
                ignoredOneWayColliders.Add(col);
            }

            if (rb.linearVelocity.y >= 0f)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, -dropDownNudgeSpeed);
            }

            yield return new WaitForSeconds(dropThroughDuration);

            while (IsOverlappingIgnoredPlatform())
            {
                yield return new WaitForFixedUpdate();
            }

            RestoreIgnoredOneWayPlatforms();
            dropThroughRoutine = null;
        }

        private bool IsOverlappingIgnoredPlatform()
        {
            if (circleCollider == null || ignoredOneWayColliders.Count == 0) return false;

            ContactFilter2D filter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = oneWayPlatformLayer,
                useTriggers = false
            };

            Vector2 center = circleCollider.bounds.center;
            float worldRadius = circleCollider.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
            int count = Physics2D.OverlapCircle(center, worldRadius, filter, overlapBuffer);

            for (int i = 0; i < count; i++)
            {
                if (ignoredOneWayColliders.Contains(overlapBuffer[i]))
                {
                    return true;
                }
            }

            return false;
        }

        private void RestoreIgnoredOneWayPlatforms()
        {
            if (circleCollider != null)
            {
                for (int i = 0; i < ignoredOneWayColliders.Count; i++)
                {
                    Collider2D col = ignoredOneWayColliders[i];
                    if (col != null)
                    {
                        Physics2D.IgnoreCollision(circleCollider, col, false);
                    }
                }
            }

            ignoredOneWayColliders.Clear();
            isOneWayDropping = false;
        }

        private void UpdateFacing(int direction)
        {
            if (facingDirection == direction) return;
            facingDirection = direction;

            Transform target = visualRoot != null ? visualRoot : transform;
            Vector3 scale = target.localScale;
            scale.x = Mathf.Abs(scale.x) * facingDirection;
            target.localScale = scale;
        }

    #if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            CircleCollider2D col = circleCollider != null ? circleCollider : GetComponent<CircleCollider2D>();
            if (col == null) return;

            Vector2 origin = col.bounds.center;
            float worldRadius = col.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
            float castRadius = worldRadius * groundCheckRadiusScale;
            float castDistance = (worldRadius - castRadius) + groundCheckDistance;

            Gizmos.color = isGrounded ? Color.green : Color.yellow;
            Gizmos.DrawWireSphere(origin + Vector2.down * castDistance, castRadius);
        }
    #endif
    }
}
