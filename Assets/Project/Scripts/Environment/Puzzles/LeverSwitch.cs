using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using CradleOfLight.Core.Audio;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Environment.Interfaces;

namespace CradleOfLight.Environment.Puzzles
{
    /// <summary>
    /// Interactive ancient lever mechanism:
    /// Player approaches within interaction range and presses [F] to flip the lever,
    /// triggering any linked IActivatable objects (SealGate, TravelCannon, WindZone, etc.)
    /// in the exact same way as EnergyPylon.
    /// Supports Unity Animator (Bool "IsActive"), White Outline Highlight, Light2D glow,
    /// one-shot / toggle / timed modes, and automatic sync with saved SealGates.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class LeverSwitch : MonoBehaviour, IInteractable
    {
        private static readonly int IsActiveHash = Animator.StringToHash("IsActive");

        [Header("Lever Settings")]
        [SerializeField] private bool isActive = false;
        [Tooltip("False = one-shot lever (stays active once pulled, hides [F] prompt). True = player can press [F] again to toggle OFF.")]
        [SerializeField] private bool canToggle = false;
        [Tooltip("If true, the lever automatically resets to OFF after timerDuration (Game Time, slowed by Bullet Time).")]
        [SerializeField] private bool isTimed = false;
        [SerializeField] private float timerDuration = 5.0f;
        [Tooltip("0 = instant tap [F]; > 0 = hold [F] duration in seconds.")]
        [SerializeField, Min(0f)] private float holdDuration = 0f;
        [Tooltip("If true and linked to SealGate(s), automatically starts ON when reloading a save where those gate(s) are already open.")]
        [SerializeField] private bool syncWithSavedGates = true;

        [Header("Interaction Prompt")]
        [SerializeField] private string pullPromptText = "Pull Lever";
        [SerializeField] private string resetPromptText = "Reset Lever";

        [Header("Targets (Assign SealGate, TravelCannon, etc. here)")]
        [SerializeField] private List<MonoBehaviour> targetBehaviours = new List<MonoBehaviour>();

        [Header("Animation & Lighting (Standard Unity Animator)")]
        [SerializeField] private Animator leverAnimator;
        [SerializeField] private Light2D leverLight;
        [SerializeField] private Color activeLightColor = new Color(0.6f, 1.0f, 0.82f);
        [SerializeField] private float inactiveLightIntensity = 0.15f;
        [SerializeField] private float activeLightIntensity = 1.25f;

        [Header("Visual Feedback & Highlight")]
        [SerializeField] private SpriteRenderer leverRenderer;
        [SerializeField] private Material defaultMaterial;
        [SerializeField] private Material outlineMaterial;
        [SerializeField] private GameObject promptIndicator;

        [Header("Fallback Visuals (Used only when no Animator is assigned)")]
        [SerializeField] private Sprite offSprite;
        [SerializeField] private Sprite onSprite;
        [SerializeField] private Color inactiveColor = new Color(0.75f, 0.75f, 0.85f);
        [SerializeField] private Color activeColor = new Color(0.6f, 1.0f, 0.82f);

        [Header("Audio")]
        [SerializeField] private SoundData leverPullSFX;
        [SerializeField] private SoundData leverResetSFX;

        private readonly List<IActivatable> targets = new List<IActivatable>();
        private Coroutine timedRoutine;
        private bool isHighlighted = false;

        public bool IsActive => isActive;
        public float HoldDuration => holdDuration;

        public string InteractionPrompt
        {
            get
            {
                if (!isActive) return pullPromptText;
                if (canToggle && !isTimed) return resetPromptText;
                return string.Empty;
            }
        }

        private void Awake()
        {
            Collider2D col = GetComponent<Collider2D>();
            if (col != null) col.isTrigger = true;

            if (leverAnimator == null) leverAnimator = GetComponentInChildren<Animator>();
            if (leverRenderer == null) leverRenderer = GetComponentInChildren<SpriteRenderer>();
            if (leverLight == null) leverLight = GetComponentInChildren<Light2D>();
            if (defaultMaterial == null && leverRenderer != null) defaultMaterial = leverRenderer.sharedMaterial;
            if (promptIndicator != null) promptIndicator.SetActive(false);

            CacheTargets();
            ApplyHighlightVisual(false);
            UpdateVisual();
        }

        private void Start()
        {
            if (syncWithSavedGates && !isActive && !canToggle && !isTimed)
            {
                SyncStateFromSavedGates();
            }
        }

        private void CacheTargets()
        {
            targets.Clear();
            foreach (var mb in targetBehaviours)
            {
                if (mb is IActivatable activatable)
                {
                    targets.Add(activatable);
                }
                else if (mb != null)
                {
                    Debug.LogWarning($"[LeverSwitch] {mb.name} does not implement IActivatable!", this);
                }
            }
        }

        private void SyncStateFromSavedGates()
        {
            if (SaveManager.Instance == null || targetBehaviours.Count == 0) return;

            bool hasSavedGate = false;
            bool allGatesOpened = true;

            foreach (var mb in targetBehaviours)
            {
                if (mb is SealGate gate && !string.IsNullOrEmpty(gate.GateID))
                {
                    hasSavedGate = true;
                    if (!SaveManager.Instance.WorldState.IsGateOpened(gate.GateID))
                    {
                        allGatesOpened = false;
                        break;
                    }
                }
            }

            if (hasSavedGate && allGatesOpened)
            {
                isActive = true;
                UpdateVisual();
            }
        }

        [ContextMenu("Test: Pull Lever [F]")]
        public void Interact()
        {
            if (!isActive)
            {
                ActivateLever();
            }
            else if (canToggle && !isTimed)
            {
                DeactivateLever();
            }
        }

        public void ActivateLever()
        {
            if (isActive && !isTimed) return;

            isActive = true;
            UpdateVisual();
            AudioManager.Instance?.PlaySFX(leverPullSFX, transform.position);

            // Immediately remove highlight if lever is no longer interactable
            if (string.IsNullOrEmpty(InteractionPrompt))
            {
                Highlight(false);
            }

            foreach (var target in targets)
            {
                target.Activate();
            }

            if (isTimed)
            {
                if (timedRoutine != null) StopCoroutine(timedRoutine);
                timedRoutine = StartCoroutine(TimedCountdownRoutine());
            }
        }

        public void DeactivateLever()
        {
            if (!isActive) return;

            isActive = false;
            UpdateVisual();

            SoundData sfx = leverResetSFX != null ? leverResetSFX : leverPullSFX;
            AudioManager.Instance?.PlaySFX(sfx, transform.position);

            foreach (var target in targets)
            {
                target.Deactivate();
            }
        }

        public void Highlight(bool state)
        {
            // Prevent highlighting a one-shot lever that has already been activated
            bool shouldHighlight = state && !string.IsNullOrEmpty(InteractionPrompt);
            isHighlighted = shouldHighlight;

            if (promptIndicator != null)
            {
                promptIndicator.SetActive(shouldHighlight);
            }

            ApplyHighlightVisual(shouldHighlight);
        }

        private IEnumerator TimedCountdownRoutine()
        {
            // Uses Game Time (Time.deltaTime) so countdown slows down during 0.1x Bullet Time
            float remaining = timerDuration;
            while (remaining > 0f)
            {
                remaining -= Time.deltaTime;
                yield return null;
            }

            timedRoutine = null;
            DeactivateLever();
        }

        private void ApplyHighlightVisual(bool highlighted)
        {
            if (leverRenderer == null) return;

            if (outlineMaterial != null && defaultMaterial != null)
            {
                leverRenderer.sharedMaterial = highlighted ? outlineMaterial : defaultMaterial;
            }
            else if (leverAnimator != null)
            {
                leverRenderer.color = highlighted ? new Color(1f, 1f, 0.85f) : Color.white;
            }
        }

        private void UpdateVisual()
        {
            if (leverAnimator != null)
            {
                if (leverRenderer != null && !isHighlighted) leverRenderer.color = Color.white;
                leverAnimator.SetBool(IsActiveHash, isActive);
            }
            else if (leverRenderer != null)
            {
                if (offSprite != null && onSprite != null)
                {
                    leverRenderer.sprite = isActive ? onSprite : offSprite;
                    leverRenderer.color = Color.white;
                }
                else
                {
                    leverRenderer.color = isActive ? activeColor : inactiveColor;
                }
            }

            if (leverLight != null)
            {
                leverLight.color = activeLightColor;
                leverLight.intensity = isActive ? activeLightIntensity : inactiveLightIntensity;
            }
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (targetBehaviours == null) return;
            Gizmos.color = isActive ? new Color(0.45f, 1f, 0.78f, 0.9f) : new Color(0.4f, 0.95f, 1f, 0.75f);
            foreach (var mb in targetBehaviours)
            {
                if (mb == null) continue;
                Gizmos.DrawLine(transform.position + Vector3.up * 0.45f, mb.transform.position);
            }
        }
#endif
    }
}
