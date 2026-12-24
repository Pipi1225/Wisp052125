using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering.Universal;
using CradleOfLight.Core.Audio;
using CradleOfLight.Environment.Interfaces;

namespace CradleOfLight.Enemies.Bosses
{
    /// <summary>
    /// Interactable arena switch in the WindCoreBoss room.
    /// Multiple switches can be placed across platforms to trigger the overhead WindBossSkylight,
    /// shining light onto WindCoreBoss to shatter its shield.
    /// Supports both [F] interaction (IInteractable) and optional LightProjectile activation (IDamageable).
    /// </summary>
    public class WindBossSwitch : MonoBehaviour, IInteractable, IDamageable
    {
        [Header("Link & Activation Mode")]
        [SerializeField] private WindBossSkylight linkedSkylight;
        [SerializeField] private string interactPromptLabel = "[F] Activate Switch";
        [SerializeField, Min(0f)] private float holdDuration = 0f;
        [Tooltip("If true, hitting this switch with a LightProjectile also activates it.")]
        [SerializeField] private bool allowLightProjectileActivation = false;

        [Header("Visuals & Audio")]
        [SerializeField] private SpriteRenderer switchRenderer;
        [SerializeField] private Sprite offSprite;
        [SerializeField] private Sprite onSprite;
        [SerializeField] private Material outlineMaterial;
        [SerializeField] private Animator switchAnimator;
        [SerializeField] private string isActivatedBoolName = "IsActivated";
        [SerializeField] private Light2D switchLight;
        [SerializeField] private SoundData activateSFX;
        [SerializeField] private SoundData resetSFX;

        [Header("Events")]
        [SerializeField] private UnityEvent onActivated;
        [SerializeField] private UnityEvent onReset;

        private Material defaultMaterial;
        private bool isActivated;

        public bool IsActivated => isActivated;
        public string InteractionPrompt => CanBeActivated() ? interactPromptLabel : string.Empty;
        public float HoldDuration => holdDuration;

        private void Awake()
        {
            if (switchRenderer == null) switchRenderer = GetComponentInChildren<SpriteRenderer>();
            if (switchAnimator == null) switchAnimator = GetComponentInChildren<Animator>();
            if (switchRenderer != null) defaultMaterial = switchRenderer.sharedMaterial;

            ApplyVisualState(false);
        }

        public void Interact()
        {
            if (!CanBeActivated()) return;
            ActivateSwitch();
        }

        public void TakeDamage(int amount)
        {
            if (!allowLightProjectileActivation || !CanBeActivated()) return;
            ActivateSwitch();
        }

        public void Highlight(bool state)
        {
            if (switchRenderer == null || outlineMaterial == null) return;
            bool showHighlight = state && CanBeActivated();
            switchRenderer.sharedMaterial = showHighlight ? outlineMaterial : defaultMaterial;
        }

        public void ActivateSwitch()
        {
            if (isActivated) return;

            isActivated = true;
            ApplyVisualState(true);
            Highlight(false);

            AudioManager.Instance?.PlaySFX(activateSFX, transform.position);
            onActivated?.Invoke();

            linkedSkylight?.NotifySwitchActivated(this);
        }

        public void ResetSwitch(bool playAudio = false)
        {
            if (!isActivated) return;

            isActivated = false;
            ApplyVisualState(false);

            if (playAudio)
            {
                AudioManager.Instance?.PlaySFX(resetSFX, transform.position);
            }
            onReset?.Invoke();
        }

        private bool CanBeActivated()
        {
            if (isActivated) return false;
            if (linkedSkylight != null && !linkedSkylight.CanAcceptSwitchInput) return false;
            return true;
        }

        private void ApplyVisualState(bool activated)
        {
            if (switchRenderer != null)
            {
                if (activated && onSprite != null) switchRenderer.sprite = onSprite;
                else if (!activated && offSprite != null) switchRenderer.sprite = offSprite;
            }

            if (switchLight != null)
            {
                switchLight.enabled = activated;
            }

            if (switchAnimator != null && switchAnimator.runtimeAnimatorController != null && !string.IsNullOrEmpty(isActivatedBoolName))
            {
                switchAnimator.SetBool(isActivatedBoolName, activated);
            }
        }
    }
}
