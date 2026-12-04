using System.Collections;
using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.Environment.Interfaces;

namespace CradleOfLight.Environment.Puzzles
{
    /// <summary>
    /// Bệ Cần Xoay Gương trên mặt đất an toàn: bấm [F] xoay gương trên cao 45° qua rãnh dây cáp sáng.
    /// </summary>
    public class RemotePedestal : MonoBehaviour, IInteractable
    {
        [Header("Mirror Link")]
        [SerializeField] private ReflectionMirror linkedMirror;
        [SerializeField] private float rotateStepAngle = 45f;

        [Header("Cable & Visual Feedback")]
        [SerializeField] private LineRenderer energyCable;
        [SerializeField] private SpriteRenderer pedestalRenderer;
        [SerializeField] private GameObject promptIndicator; // Icon chữ [F] (nếu gắn trực tiếp)
        [SerializeField] private Color cableIdleColor = new Color(0.2f, 0.45f, 0.55f, 0.6f);
        [SerializeField] private Color cablePulseColor = new Color(1f, 0.9f, 0.4f, 1f);
        [SerializeField] private float pulseDuration = 0.35f;

        [Header("Audio")]
        [SerializeField] private SoundData pedestalTurnSFX;

        private Coroutine pulseRoutine;

        public string InteractionPrompt => "[F] Vặn cần xoay";
        public float HoldDuration => 0f;

        private void Awake()
        {
            if (pedestalRenderer == null) pedestalRenderer = GetComponentInChildren<SpriteRenderer>();
            if (promptIndicator != null) promptIndicator.SetActive(false);
            SetupCableEndpoints();
        }

        private void SetupCableEndpoints()
        {
            if (energyCable == null || linkedMirror == null) return;

            energyCable.positionCount = 2;
            energyCable.SetPosition(0, transform.position);
            energyCable.SetPosition(1, linkedMirror.transform.position);
            SetCableColor(cableIdleColor);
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

            // Placeholder highlight trước khi Huy gắn Shader SG_WhiteOutline
            if (pedestalRenderer != null)
            {
                pedestalRenderer.color = state ? new Color(1f, 1f, 0.85f) : Color.white;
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
    }
}