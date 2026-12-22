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
    /// Standalone greybox playtest helper for LVL01 (Frame 3) on TempPlayer
    /// before Phase 1B merge (PlayerStats, PlayerAbilities, PlayerInteraction, CameraFollow2D).
    /// Attached directly to TempPlayer in LVL01_AwakeningHollow.unity; remove when replacing with Player.prefab.
    /// </summary>
    [DefaultExecutionOrder(50)]
    [RequireComponent(typeof(PlayerController), typeof(PlayerMovement), typeof(Rigidbody2D))]
    public class GreyboxPlaytestHelper : MonoBehaviour
    {
        [Header("Temporary Camera Follow (Fallback without CameraFollow2D)")]
        [SerializeField] private Camera targetCamera;
        [SerializeField] private Vector3 cameraOffset = new Vector3(0f, 1.5f, -10f);
        [SerializeField] private float cameraSmoothSpeed = 8f;

        [Header("Temporary Ground Dash (Test Room 3 - GDD: 13 u/s x 0.2s)")]
        [SerializeField] private float dashSpeed = 13.0f;
        [SerializeField] private float dashDuration = 0.2f;
        [SerializeField] private float dashCooldown = 0.6f;

        [Header("Temporary Interact [F] (Test Room 4)")]
        [SerializeField] private float interactRadius = 1.6f;
        [SerializeField] private LayerMask interactableLayer;

        [Header("Safe Ground Check (Prevent Ledge Slip)")]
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
            // Update horizontal wind speed multiplier for PlayerMovement (Room 3)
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
            // Runs after PlayerMovement.FixedUpdate() (DefaultExecutionOrder = 50):
            // Applies horizontal wind pushback so standing still or walking against the wind pushes the player back clearly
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
            // Only record a safe position when BOTH left and right edges (safeEdgeMargin from center) have solid ground beneath
            // (prevents saving right on a ledge where CircleCollider2D could slip off in an infinite fall loop)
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
