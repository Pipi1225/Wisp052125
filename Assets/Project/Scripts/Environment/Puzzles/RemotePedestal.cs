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
    /// Bệ Cần Xoay Gương trên mặt đất an toàn:
    /// - Chế độ mặc định (continuousRotateOnHold = false): bấm Tap [F] xoay gương từng bước rotateStepAngle (45°).
    /// - Chế độ giữ xoay mượt (continuousRotateOnHold = true): giữ [F] xoay cùng chiều kim đồng hồ, giữ [E] xoay ngược chiều kim đồng hồ, thả ra dừng ngay.
    /// Bánh xoay đá (wheelTransform) tự đồng bộ góc xoay 1:1 cùng chiều kim đồng hồ với linkedMirror.
    /// </summary>
    public class RemotePedestal : MonoBehaviour, IInteractable
    {
        [Header("Mirror Link")]
        [SerializeField] private ReflectionMirror linkedMirror;
        [SerializeField] private float rotateStepAngle = 45f;

        [Header("Continuous Hold Rotate (Tùy chọn giữ [F] xuôi / [E] ngược)")]
        [Tooltip("False = bấm [F] từng nhát xoay theo bước (mặc định LVL-01/02). True = giữ [F] xoay xuôi / giữ [E] xoay ngược liên tục, thả ra dừng ngay.")]
        [SerializeField] private bool continuousRotateOnHold = false;
        [Tooltip("Tốc độ xoay liên tục (độ/giây) khi giữ phím [F] hoặc [E].")]
        [SerializeField] private float continuousRotateSpeed = 60f;
        [Tooltip("Chu kỳ phát âm thanh đá cọ xát khi giữ xoay liên tục (giây).")]
        [SerializeField] private float holdSfxInterval = 0.45f;

        [Header("Rotary Wheel (Đồng bộ 1:1 với Gương)")]
        [SerializeField] private Transform wheelTransform;
        [SerializeField] private SpriteRenderer wheelRenderer;

        [Header("Visual Feedback (Sáng viền Bệ & Gương liên kết)")]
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

            // Tắt hẳn dây cáp nối cũ (nếu Prefab vẫn còn component LineRenderer)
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
                if (Keyboard.current.fKey.isPressed) rotateDir += 1f; // Xoay xuôi chiều kim đồng hồ
                if (Keyboard.current.eKey.isPressed) rotateDir -= 1f; // Xoay ngược chiều kim đồng hồ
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

        [ContextMenu("Test: Interact [F] (Xoay gương 45 độ)")]
        public void Interact()
        {
            if (linkedMirror == null)
            {
                Debug.LogWarning($"[RemotePedestal] {name} chưa gán Linked Mirror!", this);
                return;
            }

            // Nếu bật chế độ giữ [F] xoay liên tục thì Update() sẽ lo xoay mượt từng frame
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