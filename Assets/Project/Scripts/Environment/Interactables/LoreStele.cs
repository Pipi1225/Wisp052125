using UnityEngine;
using UnityEngine.Rendering.Universal;
using CradleOfLight.Core.Audio;
using CradleOfLight.Environment.Interfaces;
using CradleOfLight.UI;
using CradleOfLight.Upgrades;

namespace CradleOfLight.Environment.Interactables
{
    /// <summary>
    /// Bia Ký Ức cổ đại đặt ở nhánh phụ (LVL-02: Mảnh #01, LVL-03: Mảnh #02).
    /// Bấm [F] mở DialogueUI đọc cốt truyện, nạp vào CodexManager và làm dịu ánh sáng bia đá.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class LoreStele : MonoBehaviour, IInteractable
    {
        [Header("Lore Data")]
        [SerializeField] private int fragmentID = 1;
        [SerializeField] private MemoryFragmentSO fallbackFragment;
        [SerializeField] private string promptLabel = "Read Memory Stele";

        [Header("Visuals & Outline")]
        [SerializeField] private SpriteRenderer steleRenderer;
        [SerializeField] private Light2D steleLight;
        [SerializeField] private float unreadLightIntensity = 1.2f;
        [SerializeField] private float readLightIntensity = 0.35f;
        [SerializeField] private Material defaultMaterial;
        [SerializeField] private Material outlineMaterial;
        [SerializeField] private SoundData readSFX;

        public string InteractionPrompt => promptLabel;
        public float HoldDuration => 0f;

        private void Awake()
        {
            GetComponent<Collider2D>().isTrigger = true;
            if (steleRenderer == null) steleRenderer = GetComponentInChildren<SpriteRenderer>();
            if (steleLight == null) steleLight = GetComponentInChildren<Light2D>();
            if (defaultMaterial == null && steleRenderer != null) defaultMaterial = steleRenderer.sharedMaterial;
        }

        private void Start()
        {
            RefreshReadVisual();
        }

        public void Interact()
        {
            MemoryFragmentSO frag = CodexManager.Instance != null
                ? CodexManager.Instance.FindFragmentByID(fragmentID)
                : null;

            if (frag == null) frag = fallbackFragment;

            string title = frag != null ? frag.title : $"Mảnh Ký Ức #{fragmentID:00}";
            string content = frag != null ? frag.loreContent : "Những dòng cổ ngữ mờ nhạt về Cội Nguồn Ánh Sáng...";

            AudioManager.Instance?.PlaySFX(readSFX, transform.position);

            DialogueUI.Instance?.ShowDialogue(title, content, () =>
            {
                CodexManager.Instance?.UnlockFragment(fragmentID);
                RefreshReadVisual();
            });
        }

        public void Highlight(bool state)
        {
            if (steleRenderer == null) return;

            if (outlineMaterial != null && defaultMaterial != null)
            {
                steleRenderer.sharedMaterial = state ? outlineMaterial : defaultMaterial;
                steleRenderer.color = Color.white;
            }
            else
            {
                steleRenderer.color = state ? new Color(1f, 0.96f, 0.8f) : Color.white;
            }
        }

        private void RefreshReadVisual()
        {
            bool alreadyRead = CodexManager.Instance != null && CodexManager.Instance.IsUnlocked(fragmentID);
            if (steleLight != null)
            {
                steleLight.intensity = alreadyRead ? readLightIntensity : unreadLightIntensity;
            }
        }
    }
}