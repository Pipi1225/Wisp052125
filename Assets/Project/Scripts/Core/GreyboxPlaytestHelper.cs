using System.Collections;
using UnityEngine;
using CradleOfLight.Environment.Hazards;
using CradleOfLight.Environment.Interactables;
using CradleOfLight.Environment.Interfaces;
using CradleOfLight.Environment.Puzzles;
using CradleOfLight.Player;
using WindZone = CradleOfLight.Environment.Puzzles.WindZone;

namespace CradleOfLight.Core
{
    /// <summary>
    /// Script hỗ trợ playtest độc lập Grey-box LVL01 (Khung 3) trên TempPlayer
    /// trước khi Huy merge Phase 1B (PlayerStats, PlayerAbilities, PlayerInteraction, CameraFollow2D).
    /// Gắn trực tiếp lên TempPlayer trong LVL01_AwakeningHollow.unity; Huy sẽ gỡ khi thay bằng Player.prefab.
    /// </summary>
    [DefaultExecutionOrder(50)]
    [RequireComponent(typeof(PlayerController), typeof(PlayerMovement), typeof(Rigidbody2D))]
    public class GreyboxPlaytestHelper : MonoBehaviour
    {
        [Header("Temporary Camera Follow (Khi chưa có CameraFollow2D)")]
        [SerializeField] private Camera targetCamera;
        [SerializeField] private Vector3 cameraOffset = new Vector3(0f, 1.5f, -10f);
        [SerializeField] private float cameraSmoothSpeed = 8f;

        [Header("Temporary Ground Dash (Test Phòng 3 - GDD: 13 u/s x 0.2s)")]
        [SerializeField] private float dashSpeed = 13.0f;
        [SerializeField] private float dashDuration = 0.2f;
        [SerializeField] private float dashCooldown = 0.6f;

        [Header("Temporary Interact [F] (Test Phòng 4)")]
        [SerializeField] private float interactRadius = 1.6f;
        [SerializeField] private LayerMask interactableLayer;

        [Header("Safe Ground Check (Chống trượt mép vực)")]
        [SerializeField] private LayerMask solidGroundLayer;
        [SerializeField] private float safeEdgeMargin = 0.6f;
        [SerializeField] private float safeGroundCheckDepth = 0.75f;

        private PlayerController controller;
        private PlayerMovement movement;
        private Rigidbody2D rb;

        private Vector3 lastSafePosition;
        private WindZone activeWindZone;
        private float currentWindDriftX;
        private bool isDashing;
        private float lastDashTime = -10f;
        private readonly Collider2D[] interactBuffer = new Collider2D[8];

        private void Awake()
        {
            controller = GetComponent<PlayerController>();
            movement = GetComponent<PlayerMovement>();
            rb = GetComponent<Rigidbody2D>();

            lastSafePosition = transform.position;

            if (targetCamera == null) targetCamera = Camera.main;
            if (interactableLayer.value == 0) interactableLayer = LayerMask.GetMask("Interactable");
            if (solidGroundLayer.value == 0) solidGroundLayer = LayerMask.GetMask("Ground");
        }

        private void OnEnable()
        {
            movement.OnSafeGroundUpdated += HandleSafeGroundUpdated;
            controller.OnDashPressed += HandleDashPressed;
            controller.OnInteractPerformed += HandleInteractPerformed;

            DarkAbyss.OnPlayerFellIntoAbyss += HandleAbyssFall;
            DarkSpikes.OnPlayerHitSpikes += HandleSpikeHit;
            CheckpointAltar.OnCheckpointReached += HandleCheckpointReached;
            WindZone.OnPlayerWindZoneStateChanged += HandleWindZoneChanged;
        }

        private void OnDisable()
        {
            if (movement != null) movement.OnSafeGroundUpdated -= HandleSafeGroundUpdated;
            if (controller != null)
            {
                controller.OnDashPressed -= HandleDashPressed;
                controller.OnInteractPerformed -= HandleInteractPerformed;
            }

            DarkAbyss.OnPlayerFellIntoAbyss -= HandleAbyssFall;
            DarkSpikes.OnPlayerHitSpikes -= HandleSpikeHit;
            CheckpointAltar.OnCheckpointReached -= HandleCheckpointReached;
            WindZone.OnPlayerWindZoneStateChanged -= HandleWindZoneChanged;
        }

        private void Update()
        {
            // Cập nhật hệ số tốc độ gió ngang cho PlayerMovement (Phòng 3)
            if (activeWindZone != null && !isDashing)
            {
                float mult = activeWindZone.GetHorizontalSpeedMultiplier(controller.CurrentMoveInput.x, hasZephyrResistance: false);
                movement.SetWindSpeedMultiplier(mult);
            }
            else if (activeWindZone == null)
            {
                movement.SetWindSpeedMultiplier(1.0f);
            }
        }

        private void FixedUpdate()
        {
            // Chạy sau PlayerMovement.FixedUpdate() (DefaultExecutionOrder = 50):
            // Cộng thêm vận tốc đẩy lùi của luồng gió ngang để đứng yên hoặc đi bộ ngược gió đều bị thổi lùi rõ rệt
            if (isDashing)
            {
                currentWindDriftX = 0f;
                return;
            }

            float targetPushX = (activeWindZone != null && activeWindZone.IsBlowing)
                ? activeWindZone.GetHorizontalPushVelocityX(hasZephyrResistance: false)
                : 0f;

            currentWindDriftX = Mathf.MoveTowards(currentWindDriftX, targetPushX, 25f * Time.fixedDeltaTime);

            if (Mathf.Abs(currentWindDriftX) > 0.01f)
            {
                float inputX = Mathf.Clamp(controller.CurrentMoveInput.x, -1f, 1f);
                float walkMult = activeWindZone != null
                    ? activeWindZone.GetHorizontalSpeedMultiplier(inputX, hasZephyrResistance: false)
                    : 1.0f;
                float targetX = (inputX * movement.MoveSpeed * walkMult) + currentWindDriftX;
                rb.linearVelocity = new Vector2(targetX, rb.linearVelocity.y);
            }
        }

        private void LateUpdate()
        {
            if (targetCamera == null) return;

            Vector3 desired = transform.position + cameraOffset;
            targetCamera.transform.position = Vector3.Lerp(
                targetCamera.transform.position,
                desired,
                cameraSmoothSpeed * Time.unscaledDeltaTime
            );
        }

        private void HandleSafeGroundUpdated(Vector2 safePos)
        {
            // Chỉ lưu điểm an toàn khi CẢ 2 mép trái & phải cách tâm safeEdgeMargin đều có sàn cứng bên dưới
            // (tránh lưu đúng mép vực làm CircleCollider2D trượt rơi vòng lặp vô hạn)
            Vector2 leftOrigin = safePos + Vector2.left * safeEdgeMargin;
            Vector2 rightOrigin = safePos + Vector2.right * safeEdgeMargin;

            bool leftSolid = Physics2D.Raycast(leftOrigin, Vector2.down, safeGroundCheckDepth, solidGroundLayer);
            bool rightSolid = Physics2D.Raycast(rightOrigin, Vector2.down, safeGroundCheckDepth, solidGroundLayer);

            if (leftSolid && rightSolid)
            {
                lastSafePosition = new Vector3(safePos.x, safePos.y + 0.1f, transform.position.z);
            }
        }

        private void HandleCheckpointReached(GameObject player, Vector3 respawnPos)
        {
            if (player != gameObject) return;
            lastSafePosition = respawnPos;
        }

        private void HandleAbyssFall(GameObject player)
        {
            if (player != gameObject) return;
            RespawnAtSafePosition();
        }

        private void HandleSpikeHit(GameObject player, int damage, Vector2 sourcePos, bool respawnSafe)
        {
            if (player != gameObject) return;
            if (respawnSafe) RespawnAtSafePosition();
        }

        private void HandleWindZoneChanged(GameObject player, WindZone zone, bool isInside)
        {
            if (player != gameObject) return;
            if (isInside) activeWindZone = zone;
            else if (activeWindZone == zone) activeWindZone = null;
        }

        private void HandleDashPressed()
        {
            if (isDashing || !movement.IsGrounded) return;
            if (Time.time - lastDashTime < dashCooldown) return;

            StartCoroutine(TempGroundDashRoutine());
        }

        private IEnumerator TempGroundDashRoutine()
        {
            isDashing = true;
            lastDashTime = Time.time;
            movement.SetMovementLock(true);

            int dir = movement.FacingDirection != 0 ? movement.FacingDirection : 1;
            float elapsed = 0f;
            while (elapsed < dashDuration)
            {
                rb.linearVelocity = new Vector2(dir * dashSpeed, rb.linearVelocity.y);
                elapsed += Time.deltaTime;
                yield return null;
            }

            movement.SetMovementLock(false);
            isDashing = false;
        }

        private void HandleInteractPerformed()
        {
            ContactFilter2D filter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = interactableLayer,
                useTriggers = true
            };

            int count = Physics2D.OverlapCircle(transform.position, interactRadius, filter, interactBuffer);
            IInteractable nearest = null;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                Collider2D col = interactBuffer[i];
                if (col == null) continue;

                IInteractable interactable = col.GetComponentInParent<IInteractable>();
                if (interactable == null || string.IsNullOrEmpty(interactable.InteractionPrompt)) continue;

                float distSq = ((Vector2)col.transform.position - (Vector2)transform.position).sqrMagnitude;
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    nearest = interactable;
                }
            }

            if (nearest != null)
            {
                nearest.Interact();
            }
        }

        private void RespawnAtSafePosition()
        {
            rb.linearVelocity = Vector2.zero;
            transform.position = lastSafePosition;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 1f, 0.8f, 0.4f);
            Gizmos.DrawWireSphere(transform.position, interactRadius);
        }
#endif
    }
}
