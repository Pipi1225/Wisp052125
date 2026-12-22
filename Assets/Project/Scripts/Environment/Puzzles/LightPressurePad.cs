using System.Collections.Generic;
using UnityEngine;
using CradleOfLight.Environment.Interfaces;

namespace CradleOfLight.Environment.Puzzles
{
    /// <summary>
    /// Light Pressure Pad (LVL-01 Room 1): stepping on the pad triggers the standard
    /// Animator (Bool "IsActivated" = true) to depress the button and open the sealed stone gate.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class LightPressurePad : MonoBehaviour
    {
        private static readonly int IsActivatedHash = Animator.StringToHash("IsActivated");

        [Header("Targets (Assign SealGate here)")]
        [SerializeField] private List<MonoBehaviour> targetBehaviours = new List<MonoBehaviour>();

        [Header("Animation (Standard Unity Animator)")]
        [SerializeField] private Animator padAnimator;

        [Header("Fallback Grey-box (Runs only when no Animator is assigned)")]
        [SerializeField] private SpriteRenderer padRenderer;
        [SerializeField] private Color inactiveColor = new Color(0.4f, 0.6f, 0.7f);
        [SerializeField] private Color activeColor = new Color(1f, 0.9f, 0.4f);

        private readonly List<IActivatable> targets = new List<IActivatable>();
        private bool isActivated = false;

        private void Awake()
        {
            GetComponent<Collider2D>().isTrigger = true;
            if (padAnimator == null) padAnimator = GetComponentInChildren<Animator>();
            if (padRenderer == null) padRenderer = GetComponentInChildren<SpriteRenderer>();

            targets.Clear();
            foreach (var mb in targetBehaviours)
            {
                if (mb is IActivatable activatable)
                {
                    targets.Add(activatable);
                }
            }

            if (padAnimator != null)
            {
                if (padRenderer != null) padRenderer.color = Color.white;
                padAnimator.SetBool(IsActivatedHash, false);
            }
            else if (padRenderer != null)
            {
                padRenderer.color = inactiveColor;
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (isActivated) return;
            if (!other.CompareTag("Player")) return;

            ActivatePad();
        }

        [ContextMenu("Test: Activate Pad (Simulate Stepping On Pad)")]
        public void ActivatePad()
        {
            if (isActivated) return;
            isActivated = true;

            if (padAnimator != null)
            {
                padAnimator.SetBool(IsActivatedHash, true);
            }
            else if (padRenderer != null)
            {
                padRenderer.color = activeColor;
            }

            foreach (var target in targets)
            {
                target.Activate();
            }
        }
    }
}