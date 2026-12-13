using System.Collections;
using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.Environment.Interfaces;

namespace CradleOfLight.Environment.Puzzles
{
    /// <summary>
    /// Bệ Cần Xoay Gương trên mặt đất an toàn: bấm [F] xoay gương trên cao 45° qua rãnh dây cáp sáng.
    /// Bánh xoay đá (wheelTransform) tự đồng bộ góc xoay 1:1 cùng chiều kim đồng hồ với linkedMirror.
    /// </summary>
    public class RemotePedestal : MonoBehaviour, IInteractable
    {
        [Header("Mirror Link")]
        [SerializeField] private ReflectionMirror linkedMirror;
        [SerializeField] private float rotateStepAngle = 45f;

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
        private Coroutine pulseRoutine;

        public string InteractionPrompt => "Vặn bánh xoay";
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

        private void LateUpdate()
        {
            SyncWheelRotation();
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

            AudioManager.Instance?.PlaySFX(pedestalTurnSFX, transform.position);
            linkedMirror.RotateStep(rotateStepAngle);
            PulseMirrorHighlight();
        }

        public void Highlight(bool state)
        {
            isPlayerHighlighting = state;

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
                linkedMirror.SetLinkedHighlight(isPlayerHighlighting || isMirrorPulseActive, outlineMaterial);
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