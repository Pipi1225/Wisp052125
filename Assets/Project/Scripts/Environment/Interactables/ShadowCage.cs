using System.Collections.Generic;
using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.Environment.Interfaces;
using CradleOfLight.NPC;

namespace CradleOfLight.Environment.Interactables
{
    /// <summary>
    /// Lồng hắc thạch giam giữ bất kỳ NPCBase nào (EventNPC, BoranNPC...).
    /// Phá vỡ bằng 2 phát đạn ánh sáng HOẶC giữ phím [F] trong 2.0s.
    /// Hỗ trợ chuẩn Unity Animator (Int "CageState": 0=Intact, 1=Cracked, 2=Broken)
    /// để chạy hiệu ứng nổ tung và để lại tàn tích đá vỡ trên sàn.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class ShadowCage : MonoBehaviour, IInteractable, IDamageable
    {
        private static readonly int CageStateHash = Animator.StringToHash("CageState");

        [Header("Cage Settings")]
        [SerializeField] private int durability = 2;
        [SerializeField] private float holdToBreakDuration = 2.0f;
        [SerializeField] private NPCBase jailedNPC;
        [Tooltip("Các đối tượng IActivatable sẽ tự động kích hoạt khi lồng vỡ (VD: WindZone để ngắt gió, SealGate...).")]
        [SerializeField] private List<MonoBehaviour> onBreakTargets = new List<MonoBehaviour>();

        [Header("Animation & Materials (Chuẩn Unity Animator - Int 'CageState': 0/1/2)")]
        [SerializeField] private Animator cageAnimator;
        [SerializeField] private SpriteRenderer cageRenderer;
        [SerializeField] private Material defaultMaterial;
        [SerializeField] private Material outlineMaterial;

        [Header("Visuals & VFX")]
        [SerializeField] private GameObject promptIndicator;
        [SerializeField] private ParticleSystem shatterVFX;
        [SerializeField] private Color crackedColor = new Color(0.75f, 0.65f, 0.85f);

        [Header("Audio")]
        [SerializeField] private SoundData cageBreakSFX;

        private Collider2D cageCollider;
        private int initialDurability;
        private bool isBroken = false;

        public string InteractionPrompt => isBroken ? string.Empty : "Hold to Rescue";
        public float HoldDuration => holdToBreakDuration;

        private void Awake()
        {
            cageCollider = GetComponent<Collider2D>();
            initialDurability = Mathf.Max(1, durability);

            if (cageAnimator == null) cageAnimator = GetComponentInChildren<Animator>();
            if (cageRenderer == null) cageRenderer = GetComponentInChildren<SpriteRenderer>();
            if (defaultMaterial == null && cageRenderer != null) defaultMaterial = cageRenderer.sharedMaterial;

            if (cageAnimator != null && cageRenderer != null)
            {
                cageRenderer.color = Color.white;
            }
        }

        private void Start()
        {
            if (promptIndicator != null) promptIndicator.SetActive(false);

            // Nếu NPC bên trong đã được cứu (hoặc bị Missed) ở file Save -> xử lý trạng thái lồng
            if (jailedNPC != null && jailedNPC.State != NPCState.Trapped)
            {
                isBroken = true;
                if (cageCollider != null) cageCollider.enabled = false;

                if (jailedNPC.State == NPCState.Rescued)
                {
                    TriggerBreakTargets();
                }

                if (jailedNPC.State == NPCState.Rescued && cageAnimator != null)
                {
                    cageAnimator.SetInteger(CageStateHash, 2);
                }
                else
                {
                    gameObject.SetActive(false);
                }
                return;
            }

            if (cageAnimator != null)
            {
                cageAnimator.SetInteger(CageStateHash, 0);
            }
            ApplyHighlightVisual(false);
        }

        [ContextMenu("Test: Hit By LightProjectile (-1 Durability)")]
        private void TestHitOnce() => TakeDamage(1);

        public void TakeDamage(int amount)
        {
            if (isBroken) return;

            durability -= Mathf.Max(1, amount);
            Debug.Log($"[ShadowCage] {name} trúng đạn! Độ bền còn: {Mathf.Max(0, durability)}");

            if (durability <= 0)
            {
                BreakCage();
            }
            else
            {
                if (cageAnimator != null)
                {
                    cageAnimator.SetInteger(CageStateHash, 1);
                }
                else if (cageRenderer != null)
                {
                    cageRenderer.color = crackedColor;
                }
            }
        }

        [ContextMenu("Test: Interact Hold [F] 2.0s (Phá lồng)")]
        public void Interact()
        {
            if (isBroken) return;
            BreakCage();
        }

        public void Highlight(bool state)
        {
            bool show = state && !isBroken;
            if (promptIndicator != null) promptIndicator.SetActive(show);
            ApplyHighlightVisual(show);
        }

        public void BreakCage()
        {
            if (isBroken) return;
            isBroken = true;

            Highlight(false);
            if (cageCollider != null) cageCollider.enabled = false;

            AudioManager.Instance?.PlaySFX(cageBreakSFX, transform.position);

            if (shatterVFX != null)
            {
                shatterVFX.transform.SetParent(null);
                shatterVFX.Play();
            }

            if (jailedNPC != null)
            {
                jailedNPC.OnRescued();
            }

            TriggerBreakTargets();

            if (cageAnimator != null)
            {
                cageAnimator.SetInteger(CageStateHash, 2);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

        private void TriggerBreakTargets()
        {
            if (onBreakTargets == null) return;

            for (int i = 0; i < onBreakTargets.Count; i++)
            {
                if (onBreakTargets[i] is IActivatable activatable)
                {
                    activatable.Activate();
                }
            }
        }

        private void ApplyHighlightVisual(bool highlighted)
        {
            if (cageRenderer == null) return;

            if (outlineMaterial != null && defaultMaterial != null)
            {
                cageRenderer.sharedMaterial = highlighted ? outlineMaterial : defaultMaterial;
                cageRenderer.color = Color.white;
            }
            else if (cageAnimator == null && !isBroken)
            {
                cageRenderer.color = highlighted ? Color.white : (durability < initialDurability ? crackedColor : new Color(0.85f, 0.85f, 0.9f));
            }
        }
    }
}
