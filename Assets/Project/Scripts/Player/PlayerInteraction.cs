using System;
using UnityEngine;
using CradleOfLight.Environment.Interfaces;

namespace CradleOfLight.Player
{
    /// <summary>
    /// Scans for the nearest IInteractable within a 1.8-unit radius (OverlapCircle),
    /// toggles the White Glowing Outline + prompt on only the single closest target, and supports Tap & Hold [F].
    /// </summary>
    public class PlayerInteraction : MonoBehaviour
    {
        [Header("Interaction Scan Settings")]
        [SerializeField, Min(0.1f)] private float interactRadius = 1.8f;
        [SerializeField] private LayerMask interactableLayer;

        private IInteractable currentTarget;
        private Component currentTargetComponent;
        private float holdProgressTimer;
        private bool isHoldingInteract;
        private bool hasTriggeredHold;

        private readonly Collider2D[] scanBuffer = new Collider2D[16];

        public IInteractable CurrentTarget => currentTarget;
        public float HoldProgressTimer => holdProgressTimer;
        public float HoldProgressNormalized =>
            (currentTarget != null && currentTarget.HoldDuration > 0f)
                ? Mathf.Clamp01(holdProgressTimer / currentTarget.HoldDuration)
                : 0f;

        public event Action<IInteractable> OnTargetChanged;
        public event Action<float> OnHoldProgressChanged;

        private void Reset()
        {
            interactableLayer = LayerMask.GetMask("Interactable");
        }

        private void Awake()
        {
            if (interactableLayer.value == 0)
            {
                interactableLayer = LayerMask.GetMask("Interactable", "Default");
            }
        }

        private void OnDisable()
        {
            ClearCurrentTarget();
            ResetHoldState();
        }

        private void Update()
        {
            ScanForInteractables();
            HandleInteractionInput(isHoldingInteract);
        }

        /// <summary>Called when [F] is initially pressed (Interact.started).</summary>
        public void BeginInteractInput()
        {
            if (isHoldingInteract) return;

            isHoldingInteract = true;
            holdProgressTimer = 0f;
            hasTriggeredHold = false;

            if (currentTarget == null) return;

            // Instant interaction (HoldDuration == 0): execute immediately on [F] press
            if (currentTarget.HoldDuration <= 0f)
            {
                hasTriggeredHold = true;
                currentTarget.Interact();
            }
        }

        /// <summary>Called when [F] is released (Interact.canceled).</summary>
        public void EndInteractInput()
        {
            ResetHoldState();
        }

        /// <summary>
        /// Performs an OverlapCircle scan within 1.8 units and selects only the single closest valid IInteractable.
        /// </summary>
        public void ScanForInteractables()
        {
            ContactFilter2D filter = new ContactFilter2D
            {
                useLayerMask = true,
                layerMask = interactableLayer,
                useTriggers = true
            };

            int count = Physics2D.OverlapCircle(transform.position, interactRadius, filter, scanBuffer);

            IInteractable closestTarget = null;
            Component closestComponent = null;
            float closestSqrDist = float.MaxValue;
            Vector2 selfPos = transform.position;

            for (int i = 0; i < count; i++)
            {
                Collider2D col = scanBuffer[i];
                if (col == null || col.gameObject == gameObject) continue;

                IInteractable candidate = col.GetComponent<IInteractable>() ?? col.GetComponentInParent<IInteractable>();
                if (candidate == null) continue;

                // Skip objects that are not currently interactable (e.g., Checkpoint without Hint unlocked, broken ShadowCage)
                if (string.IsNullOrEmpty(candidate.InteractionPrompt)) continue;

                Component candidateComp = candidate as Component;
                Vector2 targetPos = candidateComp != null ? (Vector2)candidateComp.transform.position : (Vector2)col.transform.position;
                float sqrDist = (targetPos - selfPos).sqrMagnitude;

                if (sqrDist < closestSqrDist)
                {
                    closestSqrDist = sqrDist;
                    closestTarget = candidate;
                    closestComponent = candidateComp;
                }
            }

            if (!ReferenceEquals(closestTarget, currentTarget))
            {
                SetCurrentTarget(closestTarget, closestComponent);
            }
        }

        /// <summary>
        /// Advances [F] hold progress (e.g., ShadowCage requires holding for 2.0s).
        /// </summary>
        public void HandleInteractionInput(bool isHeld)
        {
            if (!isHeld || hasTriggeredHold || currentTarget == null)
            {
                if (holdProgressTimer > 0f)
                {
                    holdProgressTimer = 0f;
                    OnHoldProgressChanged?.Invoke(0f);
                }
                return;
            }

            float requiredDuration = currentTarget.HoldDuration;
            if (requiredDuration <= 0f) return;

            holdProgressTimer += Time.deltaTime;
            float normalized = Mathf.Clamp01(holdProgressTimer / requiredDuration);
            OnHoldProgressChanged?.Invoke(normalized);

            if (holdProgressTimer >= requiredDuration)
            {
                hasTriggeredHold = true;
                holdProgressTimer = 0f;
                OnHoldProgressChanged?.Invoke(0f);
                currentTarget.Interact();
            }
        }

        private void SetCurrentTarget(IInteractable newTarget, Component newComponent)
        {
            if (currentTarget != null && (currentTargetComponent == null || currentTargetComponent))
            {
                currentTarget.Highlight(false);
            }

            currentTarget = newTarget;
            currentTargetComponent = newComponent;

            if (holdProgressTimer > 0f)
            {
                holdProgressTimer = 0f;
                OnHoldProgressChanged?.Invoke(0f);
            }

            if (currentTarget != null)
            {
                currentTarget.Highlight(true);
            }

            OnTargetChanged?.Invoke(currentTarget);
        }

        private void ClearCurrentTarget()
        {
            if (currentTarget != null && (currentTargetComponent == null || currentTargetComponent))
            {
                currentTarget.Highlight(false);
            }

            currentTarget = null;
            currentTargetComponent = null;
            OnTargetChanged?.Invoke(null);
        }

        private void ResetHoldState()
        {
            isHoldingInteract = false;
            hasTriggeredHold = false;
            if (holdProgressTimer > 0f)
            {
                holdProgressTimer = 0f;
                OnHoldProgressChanged?.Invoke(0f);
            }
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = currentTarget != null ? Color.cyan : new Color(1f, 1f, 1f, 0.45f);
            Gizmos.DrawWireSphere(transform.position, interactRadius);
        }
#endif
    }
}
