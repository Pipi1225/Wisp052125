using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using CradleOfLight.Environment.Interfaces;

namespace CradleOfLight.Environment.Puzzles
{
    /// <summary>
    /// Lõi năng lượng tiếp nhận LightProjectile để kích hoạt bất kỳ IActivatable nào (SealGate, TravelCannon...).
    /// </summary>
    public class EnergyPylon : MonoBehaviour, IDamageable
    {
        [Header("Pylon Settings")]
        [SerializeField] private bool isActive = false;
        [SerializeField] private bool isTimed = false;
        [SerializeField] private float timerDuration = 5.0f; // Tính theo Game Time (trong Bullet Time 0.1x = 50s thực)

        [Header("Targets (Kéo SealGate hoặc TravelCannon vào đây)")]
        [SerializeField] private List<MonoBehaviour> targetBehaviours = new List<MonoBehaviour>();

        [Header("Visual Feedback (Tùy chọn)")]
        [SerializeField] private SpriteRenderer pylonRenderer;
        [SerializeField] private Color inactiveColor = new Color(0.25f, 0.25f, 0.35f);
        [SerializeField] private Color activeColor = new Color(1f, 0.82f, 0.4f);

        private readonly List<IActivatable> targets = new List<IActivatable>();
        private Coroutine timedRoutine;
        private bool isHintPulsing = false;
        public bool IsActive => isActive;

        private void Awake()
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
                    Debug.LogWarning($"[EnergyPylon] {mb.name} không implement IActivatable!", this);
                }
            }
            UpdateVisual();
        }

        private void Update()
        {
            if (isHintPulsing && !isActive && pylonRenderer != null)
            {
                float t = (Mathf.Sin(Time.unscaledTime * 5f) + 1f) * 0.5f;
                pylonRenderer.color = Color.Lerp(inactiveColor, activeColor, t);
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

        [ContextMenu("Test: Trigger Activation (Giả lập trúng đạn)")]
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
            // Dùng WaitForSeconds / Time.deltaTime (Game Time) để chịu tác động Bullet Time 0.1x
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
            if (pylonRenderer != null)
            {
                pylonRenderer.color = isActive ? activeColor : inactiveColor;
            }
        }
    }
}