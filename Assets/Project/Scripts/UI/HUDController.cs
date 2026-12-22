using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CradleOfLight.Core;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Environment.Interfaces;
using CradleOfLight.Player;

namespace CradleOfLight.UI
{
    /// <summary>
    /// Minimalist HUD (GDD 9.1): 3 HP/Lives light orbs, Mana Bar (auto-generated 20-point ticks),
    /// Light Shards (max 999), [F] interaction prompt + Hold [F] fill bar, wind direction icon,
    /// Bullet Time vignette, and spinning 1.5s autosave indicator.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        [Header("Root & Cutscene Fade")]
        [SerializeField] private CanvasGroup hudRootGroup;
        [SerializeField] private float hudFadeSpeed = 5f;

        [Header("Health / Lives (3 Light Orbs)")]
        [SerializeField] private Image[] healthOrbs;
        [SerializeField] private Color orbActiveColor = new Color(1f, 0.9f, 0.45f, 1f);
        [SerializeField] private Color orbEmptyColor = new Color(0.35f, 0.35f, 0.4f, 0.35f);
        [SerializeField] private Color orbCriticalColor = new Color(1f, 0.3f, 0.3f, 1f);

        [Header("Mana Bar & 20-Point Ticks")]
        [SerializeField] private Slider manaBar;
        [SerializeField] private Image manaBorderImage;
        [SerializeField] private TextMeshProUGUI manaValueText;
        [SerializeField] private RectTransform manaTicksContainer;
        [SerializeField] private float manaPerTick = 20f;
        [SerializeField] private float tickWidth = 2f;
        [SerializeField] private Color tickColor = new Color(0.06f, 0.09f, 0.16f, 0.78f);
        [SerializeField] private Color manaNormalBorder = Color.white;
        [SerializeField] private Color manaLowFlashColor = Color.red;

        [Header("Interaction Prompt ([F] & Hold Bar)")]
        [SerializeField] private GameObject interactionPromptPanel;
        [SerializeField] private Image interactionKeyIcon;
        [SerializeField] private TextMeshProUGUI interactionPromptText;
        [SerializeField] private GameObject holdProgressContainer;
        [SerializeField] private Image holdProgressFill;

        [Header("Counters & Indicators")]
        [SerializeField] private TextMeshProUGUI lightShardCounter;
        [SerializeField] private GameObject windDirectionIcon;
        [SerializeField] private CanvasGroup bulletTimeVignette;
        [SerializeField] private GameObject autosaveIcon;
        [SerializeField] private float autosaveDisplayDuration = 1.5f;
        [SerializeField] private float autosaveSpinSpeed = 240f;

        private bool isCriticalHealth = false;
        private float targetHudAlpha = 1f;
        private float targetVignetteAlpha = 0f;
        private float lastBuiltMaxMana = -1f;
        private Coroutine lowManaRoutine;
        private Coroutine autosaveRoutine;

        private PlayerInteraction cachedInteraction;
        private IInteractable activeInteractTarget;

        private void Start()
        {
            if (autosaveIcon != null) autosaveIcon.SetActive(false);
            if (windDirectionIcon != null) windDirectionIcon.SetActive(false);
            if (bulletTimeVignette != null) bulletTimeVignette.alpha = 0f;
            if (interactionPromptPanel != null) interactionPromptPanel.SetActive(false);
            if (holdProgressContainer != null) holdProgressContainer.SetActive(false);
            if (holdProgressFill != null) holdProgressFill.fillAmount = 0f;

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnStateChanged += HandleGameStateChanged;
                GameManager.Instance.OnBulletTimeChanged += HandleBulletTimeChanged;
            }

            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.OnAutosaveTriggered += ShowAutosaveIndicator;
            }

            BindPlayerInteraction();

            // Initialize default HUD values on launch (PlayerStats.Start will sync right after)
            UpdateHealth(3);
            UpdateMana(100f, 100f);
            UpdateShards(0);
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnStateChanged -= HandleGameStateChanged;
                GameManager.Instance.OnBulletTimeChanged -= HandleBulletTimeChanged;
            }

            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.OnAutosaveTriggered -= ShowAutosaveIndicator;
            }

            UnbindPlayerInteraction();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (hudRootGroup != null)
            {
                hudRootGroup.alpha = Mathf.MoveTowards(hudRootGroup.alpha, targetHudAlpha, hudFadeSpeed * dt);
            }

            if (bulletTimeVignette != null)
            {
                bulletTimeVignette.alpha = Mathf.MoveTowards(bulletTimeVignette.alpha, targetVignetteAlpha, 6f * dt);
            }

            // Pulse red gently when down to 1 critical HP (GDD 9.1)
            if (isCriticalHealth && healthOrbs != null && healthOrbs.Length > 0 && healthOrbs[0] != null)
            {
                float pulse = (Mathf.Sin(Time.unscaledTime * 8f) + 1f) * 0.5f;
                healthOrbs[0].color = Color.Lerp(orbActiveColor, orbCriticalColor, pulse);
            }

            if (autosaveIcon != null && autosaveIcon.activeSelf)
            {
                autosaveIcon.transform.Rotate(0f, 0f, -autosaveSpinSpeed * dt);
            }

            // Automatically hide interaction prompt during dialogue or pause to prevent UI overlap
            RefreshInteractionPromptVisibility();
        }

        public void UpdateHealth(int currentHP)
        {
            isCriticalHealth = (currentHP == 1);

            if (healthOrbs == null) return;
            for (int i = 0; i < healthOrbs.Length; i++)
            {
                if (healthOrbs[i] == null) continue;
                healthOrbs[i].color = (i < currentHP) ? orbActiveColor : orbEmptyColor;
            }
        }

        public void UpdateMana(float currentMana, float maxMana = 100f)
        {
            float safeMax = Mathf.Max(1f, maxMana);
            float clamped = Mathf.Clamp(currentMana, 0f, safeMax);

            if (manaBar != null)
            {
                manaBar.maxValue = safeMax;
                manaBar.value = clamped;
            }

            if (manaValueText != null)
            {
                manaValueText.text = $"{Mathf.FloorToInt(clamped)}/{Mathf.RoundToInt(safeMax)}";
            }

            if (!Mathf.Approximately(lastBuiltMaxMana, safeMax))
            {
                RebuildManaTicks(safeMax);
            }
        }

        public void UpdateShards(int count)
        {
            if (lightShardCounter != null)
            {
                lightShardCounter.text = Mathf.Clamp(count, 0, 999).ToString();
            }
        }

        /// <summary>Called when firing with Mana &lt; 20: flashes red border for 0.4s (GDD 9.6).</summary>
        [ContextMenu("Test: Low Mana Flash")]
        public void FlashLowMana()
        {
            if (manaBorderImage == null) return;
            if (lowManaRoutine != null) StopCoroutine(lowManaRoutine);
            lowManaRoutine = StartCoroutine(LowManaFlashRoutine());
        }

        public void SetWindIndicator(bool active, Vector2 windDirection)
        {
            if (windDirectionIcon == null) return;
            windDirectionIcon.SetActive(active);
            if (active && windDirection.sqrMagnitude > 0.01f)
            {
                float angle = Mathf.Atan2(windDirection.y, windDirection.x) * Mathf.Rad2Deg;
                windDirectionIcon.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            }
        }

        public void SetHUDVisible(bool visible)
        {
            targetHudAlpha = visible ? 1f : 0f;
        }

        [ContextMenu("Test: Show Autosave Indicator")]
        public void ShowAutosaveIndicator()
        {
            if (autosaveIcon == null) return;
            if (autosaveRoutine != null) StopCoroutine(autosaveRoutine);
            autosaveRoutine = StartCoroutine(AutosaveIndicatorRoutine());
        }

        // =====================================================================
        // Interaction Prompt ([F] & Hold Bar)
        // =====================================================================

        private void BindPlayerInteraction()
        {
            cachedInteraction = FindAnyObjectByType<PlayerInteraction>();
            if (cachedInteraction == null) return;

            cachedInteraction.OnTargetChanged += HandleInteractionTargetChanged;
            cachedInteraction.OnHoldProgressChanged += HandleInteractionHoldProgressChanged;
            HandleInteractionTargetChanged(cachedInteraction.CurrentTarget);
        }

        private void UnbindPlayerInteraction()
        {
            if (cachedInteraction == null) return;

            cachedInteraction.OnTargetChanged -= HandleInteractionTargetChanged;
            cachedInteraction.OnHoldProgressChanged -= HandleInteractionHoldProgressChanged;
            cachedInteraction = null;
        }

        private void HandleInteractionTargetChanged(IInteractable target)
        {
            activeInteractTarget = target;

            if (target == null || string.IsNullOrEmpty(target.InteractionPrompt))
            {
                if (interactionPromptPanel != null) interactionPromptPanel.SetActive(false);
                if (holdProgressContainer != null) holdProgressContainer.SetActive(false);
                if (holdProgressFill != null) holdProgressFill.fillAmount = 0f;
                return;
            }

            if (interactionPromptText != null)
            {
                string prompt = target.InteractionPrompt;
                // If an [F] key icon is assigned on the HUD, strip the "[F]" text to avoid duplicate display
                if (interactionKeyIcon != null)
                {
                    prompt = prompt.Replace("[F] ", string.Empty).Replace(" [F]", string.Empty).Replace("[F]", string.Empty).Trim();
                }
                interactionPromptText.text = prompt;
            }

            bool needsHold = target.HoldDuration > 0f;
            if (holdProgressContainer != null) holdProgressContainer.SetActive(needsHold);
            if (holdProgressFill != null) holdProgressFill.fillAmount = 0f;

            RefreshInteractionPromptVisibility();
        }

        private void HandleInteractionHoldProgressChanged(float normalizedProgress)
        {
            if (holdProgressFill != null)
            {
                holdProgressFill.fillAmount = Mathf.Clamp01(normalizedProgress);
            }
        }

        private void RefreshInteractionPromptVisibility()
        {
            if (interactionPromptPanel == null) return;

            bool hasValidTarget = activeInteractTarget != null && !string.IsNullOrEmpty(activeInteractTarget.InteractionPrompt);
            bool dialogueOpen = DialogueUI.Instance != null && DialogueUI.Instance.IsShowingDialogue;
            bool forgeOpen = ForgeShopUI.Instance != null && ForgeShopUI.Instance.IsOpen;
            bool cannonOpen = CannonSelectUI.Instance != null && CannonSelectUI.Instance.IsOpen;
            bool pausedOrCutscene = GameManager.Instance != null &&
                (GameManager.Instance.CurrentState == GameState.Paused ||
                 GameManager.Instance.CurrentState == GameState.Cutscene ||
                 GameManager.Instance.CurrentState == GameState.MainMenu);

            bool shouldShow = hasValidTarget && !dialogueOpen && !forgeOpen && !cannonOpen && !pausedOrCutscene;
            if (interactionPromptPanel.activeSelf != shouldShow)
            {
                interactionPromptPanel.SetActive(shouldShow);
            }
        }

        // =====================================================================
        // Auto-generate tick dividers every 20 Mana (GDD 9.1)
        // =====================================================================

        private void RebuildManaTicks(float maxMana)
        {
            lastBuiltMaxMana = maxMana;
            if (manaTicksContainer == null || manaPerTick <= 0f) return;

            for (int i = manaTicksContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(manaTicksContainer.GetChild(i).gameObject);
            }

            int tickCount = Mathf.FloorToInt((maxMana - 0.01f) / manaPerTick);
            for (int i = 1; i <= tickCount; i++)
            {
                float normalizedX = (i * manaPerTick) / maxMana;

                GameObject tickObj = new GameObject($"ManaTick_{i * (int)manaPerTick}", typeof(RectTransform), typeof(Image));
                tickObj.transform.SetParent(manaTicksContainer, false);

                RectTransform rt = tickObj.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(normalizedX, 0f);
                rt.anchorMax = new Vector2(normalizedX, 1f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(tickWidth, 0f);

                Image img = tickObj.GetComponent<Image>();
                img.color = tickColor;
                img.raycastTarget = false;
            }
        }

        private void HandleGameStateChanged(GameState newState)
        {
            bool show = (newState != GameState.Cutscene && newState != GameState.MainMenu && newState != GameState.Boot);
            SetHUDVisible(show);
        }

        private void HandleBulletTimeChanged(bool active)
        {
            targetVignetteAlpha = active ? 1f : 0f;
        }

        private IEnumerator LowManaFlashRoutine()
        {
            manaBorderImage.color = manaLowFlashColor;
            yield return new WaitForSecondsRealtime(0.4f);
            manaBorderImage.color = manaNormalBorder;
        }

        private IEnumerator AutosaveIndicatorRoutine()
        {
            autosaveIcon.SetActive(true);
            yield return new WaitForSecondsRealtime(autosaveDisplayDuration);
            autosaveIcon.SetActive(false);
        }

        [ContextMenu("Test: Set HP = 1 (Critical Pulse)")]
        private void TestCriticalHP() => UpdateHealth(1);

        [ContextMenu("Test: Set HP = 3 (Full HP)")]
        private void TestFullHP() => UpdateHealth(3);

        [ContextMenu("Test: Max Mana = 150 (Check Tick Dividers)")]
        private void TestMana150() => UpdateMana(120f, 150f);
    }
}