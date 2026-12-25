using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using CradleOfLight.Environment.Interfaces;

namespace CradleOfLight.Environment.Puzzles
{
    /// <summary>
    /// Energy core that receives LightProjectile hits to activate any IActivatable (SealGate, TravelCannon, etc.).
    /// Supports standard Unity Animator (Bool "IsActive") and pale green Light2D glow when flaring through vines.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class EnergyPylon : MonoBehaviour, IDamageable
    {
        private static readonly int IsActiveHash = Animator.StringToHash("IsActive");

        [Header("Pylon Settings")]
        [SerializeField] private bool isActive = false;
        [SerializeField] private bool isTimed = false;
        [SerializeField] private float timerDuration = 5.0f; // Measured in Game Time (in 0.1x Bullet Time = 50s real time)

        [Header("Targets (Assign SealGate or TravelCannon here)")]
        [SerializeField] private List<MonoBehaviour> targetBehaviours = new List<MonoBehaviour>();

        [Header("Animation & Lighting (Standard Unity Animator)")]
        [SerializeField] private Animator pylonAnimator;
        [SerializeField] private Light2D pylonLight;
        [SerializeField] private Color activeLightColor = new Color(0.6f, 1.0f, 0.82f);
        [SerializeField] private float inactiveLightIntensity = 0.15f;
        [SerializeField] private float activeLightIntensity = 1.25f;

        [Header("Fallback Visuals (When no Animator is assigned)")]
        [SerializeField] private SpriteRenderer pylonRenderer;
        [SerializeField] private Color inactiveColor = new Color(0.25f, 0.25f, 0.35f);
        [SerializeField] private Color activeColor = new Color(0.6f, 1.0f, 0.82f);

        private readonly List<IActivatable> targets = new List<IActivatable>();
        private Coroutine timedRoutine;
        private bool isHintPulsing = false;
        public bool IsActive => isActive;

        private void Awake()
        {
            if (pylonAnimator == null) pylonAnimator = GetComponentInChildren<Animator>();
            if (pylonRenderer == null) pylonRenderer = GetComponentInChildren<SpriteRenderer>();
            if (pylonLight == null) pylonLight = GetComponentInChildren<Light2D>();

            targets.Clear();
            foreach (var mb in targetBehaviours)
            {
                if (mb is IActivatable activatable)
                {
                    targets.Add(activatable);
                }
                else if (mb != null)
                {
                    Debug.LogWarning($"[EnergyPylon] {mb.name} does not implement IActivatable!", this);
                }
            }
            UpdateVisual();
        }

        private void Update()
        {
            if (isHintPulsing && !isActive)
            {
                float t = (Mathf.Sin(Time.unscaledTime * 5f) + 1f) * 0.5f;
                if (pylonLight != null)
                {
                    pylonLight.color = activeLightColor;
                    pylonLight.intensity = Mathf.Lerp(inactiveLightIntensity, activeLightIntensity * 0.85f, t);
                }
                else if (pylonRenderer != null && pylonAnimator == null)
                {
                    pylonRenderer.color = Color.Lerp(inactiveColor, activeColor, t);
                }
            }
        }

        public void SetHintHighlight(bool active)
        {
            isHintPulsing = active;
            if (!active) UpdateVisual();
        }

        public void TakeDamage(int amount)
        {
            TriggerActivation();
        }

        [ContextMenu("Test: Trigger Activation (Simulate Projectile Hit)")]
        public void TriggerActivation()
        {
            if (isActive && !isTimed) return;

            isActive = true;
            isHintPulsing = false;
            UpdateVisual();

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

        public void Deactivate()
        {
            isActive = false;
            UpdateVisual();

            foreach (var target in targets)
            {
                target.Deactivate();
            }
        }

        private IEnumerator TimedCountdownRoutine()
        {
            // Use Game Time (Time.deltaTime) so countdown slows down during 0.1x Bullet Time
            float remaining = timerDuration;
            while (remaining > 0f)
            {
                remaining -= Time.deltaTime;
                yield return null;
            }
            Deactivate();
        }

        private void UpdateVisual()
        {
            if (pylonAnimator != null)
            {
                if (pylonRenderer != null) pylonRenderer.color = Color.white;
                pylonAnimator.SetBool(IsActiveHash, isActive);
            }
            else if (pylonRenderer != null)
            {
                pylonRenderer.color = isActive ? activeColor : inactiveColor;
            }

            if (pylonLight != null)
            {
                pylonLight.color = activeLightColor;
                pylonLight.intensity = isActive ? activeLightIntensity : inactiveLightIntensity;
            }
        }
    }
}