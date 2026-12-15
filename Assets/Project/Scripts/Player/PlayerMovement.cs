using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using CradleOfLight.Core.Audio;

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
        [SerializeField, Min(0f)] private float jumpBufferDuration = 0.1f;

        [Header("One-Way Platform")]
        [SerializeField] private float dropThroughDuration = 0.3f;
        [SerializeField] private float dropDownNudgeSpeed = 1.5f;

        [Header("Ground Detection")]
        [SerializeField] private LayerMask groundLayer;
        [SerializeField] private LayerMask oneWayPlatformLayer;
        [SerializeField] private LayerMask hazardLayer;
        [SerializeField] private float groundCheckDistance = 0.08f;
        [SerializeField, Range(0.5f, 1.0f)] private float groundCheckRadiusScale = 0.9f;
        [SerializeField, Range(0.1f, 0.99f)] private float minGroundNormalY = 0.65f;
        [SerializeField, Min(0.1f)] private float safeGroundEdgeMargin = 0.5f;

        [Header("Visuals")]
        [SerializeField] private Transform visualRoot;

        [Header("Audio")]
        [SerializeField] private SoundData jumpSFX;
        [SerializeField] private SoundData landSFX;

        private Rigidbody2D rb;
        private CircleCollider2D circleCollider;

        private Vector2 moveInput;
        private bool isGrounded;
        private bool wasGrounded;
        private bool hasCompletedInitialGroundCheck;
        private bool isOnSolidGround;
        private bool isOnOneWayPlatform;
        private bool isOneWayDropping;
        private bool isMovementLocked;

        private float coyoteTimer;
        private float jumpBufferTimer;
        private float windSpeedMultiplier = 1.0f;
        private float windPushVelocityX = 0f;
        private float gravityMultiplier = 1.0f;
        private int facingDirection = 1;
        private int visualFacingDirection = 1;

        private readonly RaycastHit2D[] groundHits = new RaycastHit2D[8];
        private readonly Collider2D[] overlapBuffer = new Collider2D[8];
        private readonly List<Collider2D> currentOneWayColliders = new List<Collider2D>(4);
        private readonly List<Collider2D> ignoredOneWayColliders = new List<Collider2D>(4);
        private Collider2D lastSavedGroundCollider;
        private Coroutine dropThroughRoutine;

        public bool IsGrounded => isGrounded;
        public bool IsOnOneWayPlatform => isOnOneWayPlatform;
        public bool IsOneWayDropping => isOneWayDropping;
        public bool IsMovementLocked => isMovementLocked;
        public float CoyoteTimer => coyoteTimer;
        public float JumpBufferTimer => jumpBufferTimer;
        public bool CanJump => !isMovementLocked && (isGrounded || coyoteTimer > 0f);
        public int FacingDirection => facingDirection;

        public void SetFacingDirection(int direction)
        {
            int sign = direction >= 0 ? 1 : -1;
            facingDirection = sign;
            ApplyVisualFacing(sign);
        }
        
        public float WindSpeedMultiplier => windSpeedMultiplier;
        public float WindPushVelocityX => windPushVelocityX;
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
            hazardLayer = LayerMask.GetMask("Hazard");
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

            if (hazardLayer.value == 0)
            {
                hazardLayer = LayerMask.GetMask("Hazard");
            }

            ApplyGravityScale();
        }

        private void OnDisable()
        {
            jumpBufferTimer = 0f;
            RestoreIgnoredOneWayPlatforms();
        }

        private void FixedUpdate()
        {
            if (rb == null || circleCollider == null || !rb.simulated) return;

            UpdateGroundState();
            UpdateCoyoteTime();
            ProcessJumpBuffer();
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
                facingDirection = moveInput.x > 0f ? 1 : -1;
            }
        }

        /// <summary>
        /// Thực hiện nhảy khi đang đứng đất hoặc còn trong khoảng Coyote Time (0.1s).
        /// Nếu bấm Space sớm khi còn trên không, lưu vào Jump Buffer (0.1s) để bật nhảy ngay khi chạm đất.
        /// </summary>
        public void Jump()
        {
            if (isMovementLocked) return;

            if (CanJump)
            {
                ExecuteJump();
            }
            else if (jumpBufferDuration > 0f)
            {
                jumpBufferTimer = jumpBufferDuration;
            }
        }

        /// <summary>
        /// Bỏ qua va chạm với sàn một chiều (OneWayPlatform) trong 0.3s khi bấm S/↓ + Space.
        /// </summary>
        public void DropThroughPlatform()
        {
            jumpBufferTimer = 0f;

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
            if (isLocked)
            {
                jumpBufferTimer = 0f;
            }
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
        /// Vận tốc đẩy ngang liên tục từ WindZone (u/s) để thổi lùi Tinh linh ngay cả khi đứng yên hoặc cố đi ngược gió.
        /// </summary>
        public void SetWindPushVelocityX(float pushVelocityX)
        {
            windPushVelocityX = pushVelocityX;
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

        /// <summary>Xóa ghi nhớ Ground đã lưu (dùng khi chuyển phòng/dịch chuyển để cho phép lưu lại Ground mới).</summary>
        public void ResetLastSavedGround()
        {
            lastSavedGroundCollider = null;
        }

        private void ExecuteJump()
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
            coyoteTimer = 0f;
            jumpBufferTimer = 0f;
            isGrounded = false;
            isOnSolidGround = false;
            isOnOneWayPlatform = false;

            AudioManager.Instance?.PlaySFX(jumpSFX, transform.position);
            OnJumped?.Invoke();
        }

        private void ProcessJumpBuffer()
        {
            if (jumpBufferTimer <= 0f) return;

            if (isMovementLocked)
            {
                jumpBufferTimer = 0f;
                return;
            }

            if (CanJump)
            {
                ExecuteJump();
                return;
            }

            jumpBufferTimer = Mathf.Max(0f, jumpBufferTimer - Time.fixedDeltaTime);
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
            float targetVelocityX = Mathf.Clamp(moveInput.x, -1f, 1f) * effectiveMaxSpeed + windPushVelocityX;

            float rateBaseSpeed = Mathf.Max(effectiveMaxSpeed, Mathf.Abs(targetVelocityX), moveSpeed);
            float accelRate = accelTime > 0f ? (rateBaseSpeed / accelTime) : float.MaxValue;
            float decelRate = decelTime > 0f ? (rateBaseSpeed / decelTime) : float.MaxValue;

            bool hasHorizontalInput = Mathf.Abs(moveInput.x) > 0.01f;
            bool isReversing = hasHorizontalInput && (rb.linearVelocity.x * moveInput.x < -0.01f);

            float rate = hasHorizontalInput
                ? (isReversing ? Mathf.Max(accelRate, decelRate) : accelRate)
                : decelRate;

            float nextVelocityX = Mathf.MoveTowards(rb.linearVelocity.x, targetVelocityX, rate * Time.fixedDeltaTime);
            rb.linearVelocity = new Vector2(nextVelocityX, rb.linearVelocity.y);

            UpdateVisualFacing(nextVelocityX);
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
            Collider2D currentSolidGroundCollider = null;
            float closestSolidDist = float.MaxValue;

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
                    if (hit.distance < closestSolidDist)
                    {
                        closestSolidDist = hit.distance;
                        currentSolidGroundCollider = hitCol;
                    }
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
                if (hasCompletedInitialGroundCheck)
                {
                    AudioManager.Instance?.PlaySFX(landSFX, transform.position);
                }
                OnLanded?.Invoke();
            }

            hasCompletedInitialGroundCheck = true;

            // Chỉ lưu lại điểm hồi sinh mới khi nhân vật bước sang 1 Ground Collider mới và đứng vững an toàn
            if (isGrounded && isOnSolidGround &&
                currentSolidGroundCollider != null &&
                currentSolidGroundCollider != lastSavedGroundCollider &&
                HasSafeGroundFooting(origin, worldRadius))
            {
                lastSavedGroundCollider = currentSolidGroundCollider;
                OnSafeGroundUpdated?.Invoke(rb.position);
            }
        }

        /// <summary>
        /// Chỉ coi vị trí hiện tại là mỏm đất an toàn nếu cả 2 mép trái & phải (cách tâm >= safeGroundEdgeMargin)
        /// đều có nền Ground vững bên dưới và không dính gần Hazard (tránh lưu tọa độ chênh vênh sát mép vực).
        /// </summary>
        private bool HasSafeGroundFooting(Vector2 origin, float worldRadius)
        {
            float rayDistance = worldRadius + groundCheckDistance + 0.25f;
            float margin = Mathf.Max(safeGroundEdgeMargin, worldRadius + 0.05f);

            RaycastHit2D leftHit = Physics2D.Raycast(origin + Vector2.left * margin, Vector2.down, rayDistance, groundLayer);
            if (leftHit.collider == null || leftHit.normal.y < minGroundNormalY)
            {
                return false;
            }

            RaycastHit2D rightHit = Physics2D.Raycast(origin + Vector2.right * margin, Vector2.down, rayDistance, groundLayer);
            if (rightHit.collider == null || rightHit.normal.y < minGroundNormalY)
            {
                return false;
            }

            if (hazardLayer.value != 0)
            {
                ContactFilter2D hazardFilter = new ContactFilter2D
                {
                    useLayerMask = true,
                    layerMask = hazardLayer,
                    useTriggers = true
                };

                if (Physics2D.OverlapCircle(origin, worldRadius + 0.15f, hazardFilter, overlapBuffer) > 0)
                {
                    return false;
                }
            }

            return true;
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

        /// <summary>Đồng bộ ngay hướng lật Visuals theo hướng chỉ định (dùng khi bắt đầu Dash).</summary>
        public void SetVisualFacing(int direction)
        {
            if (direction == 0) return;
            ApplyVisualFacing(direction > 0 ? 1 : -1);
        }

        private void UpdateVisualFacing(float currentVelocityX)
        {
            // Khi đang bị gió đẩy (VD: Phòng 3 WindZone), ưu tiên hướng người chơi đang bấm phím để giữ mặt tiến về trước
            if (Mathf.Abs(windPushVelocityX) > 0.01f)
            {
                ApplyVisualFacing(facingDirection);
                return;
            }

            // Di chuyển bình thường: lật mặt theo vận tốc thực để không bị "trượt lùi" khi vừa đảo phím
            if (Mathf.Abs(currentVelocityX) > 0.15f)
            {
                ApplyVisualFacing(currentVelocityX > 0f ? 1 : -1);
            }
            else if (Mathf.Abs(moveInput.x) > 0.01f)
            {
                ApplyVisualFacing(facingDirection);
            }
        }

        private void ApplyVisualFacing(int direction)
        {
            if (visualFacingDirection == direction) return;
            visualFacingDirection = direction;

            Transform target = visualRoot != null ? visualRoot : transform;
            Vector3 scale = target.localScale;
            scale.x = Mathf.Abs(scale.x) * visualFacingDirection;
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
