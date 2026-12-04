using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.Environment.Interfaces;
using CradleOfLight.NPC;

namespace CradleOfLight.Environment.Interactables
{
    /// <summary>
    /// Lồng hắc thạch giam giữ bất kỳ NPCBase nào (EventNPC, BoranNPC...).
    /// Phá vỡ bằng 2 phát đạn ánh sáng HOẶC giữ phím [F] trong 2.0s.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class ShadowCage : MonoBehaviour, IInteractable, IDamageable
    {
        [Header("Cage Settings")]
        [SerializeField] private int durability = 2;
        [SerializeField] private float holdToBreakDuration = 2.0f;
        [SerializeField] private NPCBase jailedNPC;

        [Header("Visuals & VFX")]
        [SerializeField] private SpriteRenderer cageRenderer;
        [SerializeField] private GameObject promptIndicator;
        [SerializeField] private ParticleSystem shatterVFX;
        [SerializeField] private Color crackedColor = new Color(0.75f, 0.65f, 0.85f);

        [Header("Audio")]
        [SerializeField] private SoundData cageBreakSFX;

        private bool isBroken = false;

        public string InteractionPrompt => isBroken ? string.Empty : "Giữ [F] Giải cứu";
        public float HoldDuration => holdToBreakDuration;

        private void Start()
        {
            if (promptIndicator != null) promptIndicator.SetActive(false);

            // Nếu NPC bên trong đã được cứu (hoặc bị Missed) ở file Save -> ẩn lồng luôn
            if (jailedNPC != null && jailedNPC.State != NPCState.Trapped)
            {
                isBroken = true;
                gameObject.SetActive(false);
            }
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
            else if (cageRenderer != null)
            {
                cageRenderer.color = crackedColor;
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
            if (cageRenderer != null && !isBroken)
            {
                cageRenderer.color = show ? Color.white : (durability < 2 ? crackedColor : new Color(0.85f, 0.85f, 0.9f));
            }
        }

        public void BreakCage()
        {
            if (isBroken) return;
            isBroken = true;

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

            Highlight(false);
            gameObject.SetActive(false);
        }
    }
}
