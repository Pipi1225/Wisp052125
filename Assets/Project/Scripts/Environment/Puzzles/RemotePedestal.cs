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

        [Header("Cable & Visual Feedback")]
        [SerializeField] private LineRenderer energyCable;
        [SerializeField] private Transform cableOriginPoint;
        [SerializeField] private SpriteRenderer pedestalRenderer;
        [SerializeField] private Material defaultMaterial;
        [SerializeField] private Material outlineMaterial;
        [SerializeField] private GameObject promptIndicator;
        [SerializeField] private Color cableIdleColor = new Color(0.2f, 0.45f, 0.55f, 0.6f);
        [SerializeField] private Color cablePulseColor = new Color(1f, 0.9f, 0.4f, 1f);
        [SerializeField] private float pulseDuration = 0.35f;

        [Header("Audio")]
        [SerializeField] private SoundData pedestalTurnSFX;

        private Coroutine pulseRoutine;

        public string InteractionPrompt => "[F] Vặn bánh xoay";
        public float HoldDuration => 0f;

        private void Awake()
        {
            if (pedestalRenderer == null) pedestalRenderer = GetComponentInChildren<SpriteRenderer>();
            if (wheelRenderer == null && wheelTransform != null) wheelRenderer = wheelTransform.GetComponent<SpriteRenderer>();
            if (defaultMaterial == null && pedestalRenderer != null) defaultMaterial = pedestalRenderer.sharedMaterial;
            if (promptIndicator != null) promptIndicator.SetActive(false);

            ApplyHighlightVisual(false);
            SetupCableEndpoints();
            SyncWheelRotation();
        }

        private void LateUpdate()
        {
            SyncWheelRotation();
        }

        private void SetupCableEndpoints()
        {
            if (energyCable == null || linkedMirror == null) return;

            Vector3 startPos = cableOriginPoint != null
                ? cableOriginPoint.position
                : (wheelTransform != null ? wheelTransform.position : transform.position);

            energyCable.positionCount = 2;
            energyCable.SetPosition(0, startPos);
            energyCable.SetPosition(1, linkedMirror.transform.position);
            SetCableColor(cableIdleColor);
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
            PulseCableVFX();
        }

        public void Highlight(bool state)
        {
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
        }

        private void PulseCableVFX()
        {
            if (energyCable == null) return;
            if (pulseRoutine != null) StopCoroutine(pulseRoutine);
            pulseRoutine = StartCoroutine(CablePulseRoutine());
        }

        private IEnumerator CablePulseRoutine()
        {
            SetCableColor(cablePulseColor);
            yield return new WaitForSeconds(pulseDuration);
            SetCableColor(cableIdleColor);
        }

        private void SetCableColor(Color col)
        {
            energyCable.startColor = col;
            energyCable.endColor = col;
        }

        private void OnValidate()
        {
            SyncWheelRotation();
        }
    }
}