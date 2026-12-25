using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using CradleOfLight.Core;
using CradleOfLight.Core.Audio;
using CradleOfLight.Environment.Interfaces;
using CradleOfLight.UI;

namespace CradleOfLight.Environment.Puzzles
{
    /// <summary>
    /// Mirror crank pedestal placed on safe ground:
    /// - Default mode (continuousRotateOnHold = false): tap [F] to rotate mirror in steps of rotateStepAngle (45 deg).
    /// - Continuous hold mode (continuousRotateOnHold = true): hold [F] to rotate clockwise, hold [E] to rotate counter-clockwise, release to stop immediately.
    /// Stone wheel (wheelTransform) stays synchronized 1:1 clockwise with linkedMirror.
    /// </summary>
    public class RemotePedestal : MonoBehaviour, IInteractable
    {
        [Header("Mirror Link")]
        [SerializeField] private ReflectionMirror linkedMirror;
        [SerializeField] private float rotateStepAngle = 45f;

        [Header("Continuous Hold Rotate (Optional Hold [F] CW / [E] CCW)")]
        [Tooltip("False = tap [F] to rotate in steps (default LVL-01/02). True = hold [F] CW / hold [E] CCW continuously, release to stop immediately.")]
        [SerializeField] private bool continuousRotateOnHold = false;
        [Tooltip("Continuous rotation speed (deg/sec) while holding [F] or [E].")]
        [SerializeField] private float continuousRotateSpeed = 60f;
        [Tooltip("Interval between stone grinding SFX loops during continuous hold rotation (seconds).")]
        [SerializeField] private float holdSfxInterval = 0.45f;

        [Header("Rotary Wheel (Synced 1:1 with Mirror)")]
        [SerializeField] private Transform wheelTransform;
        [SerializeField] private SpriteRenderer wheelRenderer;

        [Header("Visual Feedback (Outline Highlight on Pedestal & Linked Mirror)")]
        [SerializeField] private SpriteRenderer pedestalRenderer;
        [SerializeField] private Material defaultMaterial;
        [SerializeField] private Material outlineMaterial;
        [SerializeField] private GameObject promptIndicator;
        [SerializeField] private float rotateHighlightDuration = 0.4f;
        [HideInInspector] [SerializeField] private LineRenderer energyCable;

        [Header("Audio")]
        [SerializeField] private SoundData pedestalTurnSFX;

        private bool isPlayerHighlighting;
        private bool isMirrorPulseActive;
        private bool isHoldingRotate;
        private float holdSfxTimer;
        private Coroutine pulseRoutine;

        public string InteractionPrompt => continuousRotateOnHold ? "Hold Rotate ([E] Reverse)" : "Turn Crank";
        public float HoldDuration => 0f;

        private void Awake()
        {
            if (pedestalRenderer == null) pedestalRenderer = GetComponentInChildren<SpriteRenderer>();
            if (wheelRenderer == null && wheelTransform != null) wheelRenderer = wheelTransform.GetComponent<SpriteRenderer>();
            if (defaultMaterial == null && pedestalRenderer != null) defaultMaterial = pedestalRenderer.sharedMaterial;
            if (promptIndicator != null) promptIndicator.SetActive(false);

            // Fully disable legacy energy cable (if prefab still contains a LineRenderer component)
            if (energyCable == null) energyCable = GetComponentInChildren<LineRenderer>();
            if (energyCable != null) energyCable.enabled = false;

            ApplyHighlightVisual(false);
            SyncWheelRotation();
        }

        private void Update()
        {
            if (!continuousRotateOnHold || linkedMirror == null) return;

            float rotateDir = 0f;
            if (isPlayerHighlighting && Keyboard.current != null && CanProcessRotateInput())
            {
                if (Keyboard.current.fKey.isPressed) rotateDir += 1f; // Rotate clockwise
                if (Keyboard.current.eKey.isPressed) rotateDir -= 1f; // Rotate counter-clockwise
            }

            if (Mathf.Abs(rotateDir) > 0.01f)
            {
                if (!isHoldingRotate)
                {
                    isHoldingRotate = true;
                    holdSfxTimer = 0f;
                    AudioManager.Instance?.PlaySFX(pedestalTurnSFX, transform.position);
                    RefreshLinkedMirrorHighlight();
                }

                linkedMirror.RotateContinuous(rotateDir * continuousRotateSpeed * Time.deltaTime);

                holdSfxTimer += Time.deltaTime;
                if (holdSfxInterval > 0.05f && holdSfxTimer >= holdSfxInterval)
                {
                    holdSfxTimer = 0f;
                    AudioManager.Instance?.PlaySFX(pedestalTurnSFX, transform.position);
                }
            }
            else if (isHoldingRotate)
            {
                isHoldingRotate = false;
                holdSfxTimer = 0f;
                RefreshLinkedMirrorHighlight();
            }
        }

        private void LateUpdate()
        {
            SyncWheelRotation();
        }

        private bool CanProcessRotateInput()
        {
            if (Time.timeScale <= 0f) return false;
            if (GameManager.Instance != null)
            {
                GameState st = GameManager.Instance.CurrentState;
                if (st == GameState.Paused || st == GameState.Cutscene || st == GameState.GameOver) return false;
            }
            if (DialogueUI.Instance != null && DialogueUI.Instance.IsShowingDialogue) return false;
            return true;
        }

        private void SyncWheelRotation()
        {
            if (wheelTransform != null && linkedMirror != null)
            {
                wheelTransform.localRotation = linkedMirror.SurfaceLocalRotation;
            }
        }

        [ContextMenu("Test: Interact [F] (Rotate Mirror 45 deg)")]
        public void Interact()
        {
            if (linkedMirror == null)
            {
                Debug.LogWarning($"[RemotePedestal] {name} has no Linked Mirror assigned!", this);
                return;
            }

            // If continuous hold rotation is enabled, Update() handles smooth per-frame rotation
            if (continuousRotateOnHold)
            {
                PulseMirrorHighlight();
                return;
            }

            AudioManager.Instance?.PlaySFX(pedestalTurnSFX, transform.position);
            linkedMirror.RotateStep(rotateStepAngle);
            PulseMirrorHighlight();
        }

        public void Highlight(bool state)
        {
            isPlayerHighlighting = state;

            if (!state && isHoldingRotate)
            {
                isHoldingRotate = false;
                holdSfxTimer = 0f;
            }

            if (promptIndicator != null)
            {
                promptIndicator.SetActive(state);
            }

            ApplyHighlightVisual(state);
        }

        private void ApplyHighlightVisual(bool highlighted)
        {
            if (outlineMaterial != null && defaultMaterial != null)
            {
                Material targetMat = highlighted ? outlineMaterial : defaultMaterial;
                if (pedestalRenderer != null) pedestalRenderer.sharedMaterial = targetMat;
                if (wheelRenderer != null) wheelRenderer.sharedMaterial = targetMat;
            }
            else
            {
                Color tint = highlighted ? new Color(1f, 1f, 0.85f) : Color.white;
                if (pedestalRenderer != null) pedestalRenderer.color = tint;
                if (wheelRenderer != null) wheelRenderer.color = tint;
            }

            RefreshLinkedMirrorHighlight();
        }

        private void PulseMirrorHighlight()
        {
            if (linkedMirror == null) return;
            if (pulseRoutine != null) StopCoroutine(pulseRoutine);
            pulseRoutine = StartCoroutine(MirrorPulseRoutine());
        }

        private IEnumerator MirrorPulseRoutine()
        {
            isMirrorPulseActive = true;
            RefreshLinkedMirrorHighlight();
            yield return new WaitForSeconds(rotateHighlightDuration);
            isMirrorPulseActive = false;
            RefreshLinkedMirrorHighlight();
            pulseRoutine = null;
        }

        private void RefreshLinkedMirrorHighlight()
        {
            if (linkedMirror != null)
            {
                linkedMirror.SetLinkedHighlight(isPlayerHighlighting || isMirrorPulseActive || isHoldingRotate, outlineMaterial);
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (linkedMirror == null) return;
            Gizmos.color = new Color(0.4f, 0.95f, 1f, 0.75f);
            Gizmos.DrawLine(transform.position, linkedMirror.transform.position);
        }

        private void OnValidate()
        {
            SyncWheelRotation();
        }
    }
}