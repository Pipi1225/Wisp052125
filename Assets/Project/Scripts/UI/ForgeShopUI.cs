using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using CradleOfLight.Core;
using CradleOfLight.Core.Audio;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Player;
using CradleOfLight.Upgrades;

namespace CradleOfLight.UI
{
    /// <summary>
    /// Boran's Forge shop UI (MEC-07):
    /// - When Boran is rescued (or demoUnlockForge is enabled): displays 8 upgrades, deducts LS, and applies stats immediately.
    /// - When Boran is not yet rescued: displays the locked panel with a hint to rescue Boran in LVL-02.
    /// </summary>
    public class ForgeShopUI : MonoBehaviour
    {
        public static ForgeShopUI Instance { get; private set; }

        [Header("Root Panels")]
        [SerializeField] private GameObject shopPanel;
        [SerializeField] private GameObject unlockedContentRoot;
        [SerializeField] private GameObject lockedContentRoot;
        [SerializeField] private TextMeshProUGUI lockedTooltip;

        [Header("Header & Controls")]
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI currentShardsText;
        [SerializeField] private TextMeshProUGUI feedbackText;
        [SerializeField] private Button closeButton;

        [Header("Upgrade List")]
        [SerializeField] private Transform itemSlotContainer;
        [SerializeField] private ForgeUpgradeSlotUI itemSlotPrefab;

        [Header("Locked Tooltip Default")]
        [TextArea(2, 3)]
        [SerializeField] private string defaultLockedMessage =
            "The forge has gone cold...\nFind and rescue Blacksmith Boran trapped in the Whispering Caverns (LVL-02) to unlock upgrades!";

        private readonly List<ForgeUpgradeSlotUI> spawnedSlots = new List<ForgeUpgradeSlotUI>();
        private UpgradeManager currentManager;
        private PlayerController cachedPlayer;
        private bool isOpen = false;
        private int openedFrame = -1;

        public bool IsOpen => isOpen;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (shopPanel != null) shopPanel.SetActive(false);
            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(CloseShop);
            }
        }

        private void Update()
        {
            if (!isOpen) return;
            if (Time.frameCount == openedFrame) return;

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                CloseShop();
            }
        }

        /// <summary>Opens the Forge UI (called by BoranNPC when pressing [F]).</summary>
        public void OpenShop(UpgradeManager mgr, bool isBoranRescued)
        {
            AudioManager.Instance?.PlayUIClick();
            currentManager = mgr != null ? mgr : UpgradeManager.Instance;
            isOpen = true;
            openedFrame = Time.frameCount;

            LockPlayerControl(true);

            if (shopPanel != null) shopPanel.SetActive(true);
            if (titleText != null) titleText.text = isBoranRescued ? "FORGE OF LIGHT - BORAN" : "EXTINGUISHED FORGE";
            if (feedbackText != null) feedbackText.text = string.Empty;

            if (unlockedContentRoot != null) unlockedContentRoot.SetActive(isBoranRescued);
            if (lockedContentRoot != null) lockedContentRoot.SetActive(!isBoranRescued);

            if (!isBoranRescued)
            {
                if (lockedTooltip != null) lockedTooltip.text = defaultLockedMessage;
                UpdateShardsDisplay();
                return;
            }

            RebuildSlots();
            UpdateShardsDisplay();
        }

        public void CloseShop()
        {
            if (!isOpen) return;

            AudioManager.Instance?.PlayUIClick();
            isOpen = false;
            if (shopPanel != null) shopPanel.SetActive(false);
            LockPlayerControl(false);
        }

        private void RebuildSlots()
        {
            ClearSlots();
            if (currentManager == null || itemSlotContainer == null || itemSlotPrefab == null) return;

            int shards = GetCurrentShards();
            var catalog = currentManager.Catalog;

            for (int i = 0; i < catalog.Count; i++)
            {
                UpgradeItemSO item = catalog[i];
                if (item == null) continue;

                ForgeUpgradeSlotUI slot = Instantiate(itemSlotPrefab, itemSlotContainer);
                slot.Setup(item, currentManager, shards, HandleSlotPurchaseClicked);
                spawnedSlots.Add(slot);
            }
        }

        private void HandleSlotPurchaseClicked(UpgradeItemSO item)
        {
            if (currentManager == null || item == null) return;

            if (currentManager.TryPurchaseUpgrade(item))
            {
                if (feedbackText != null)
                {
                    feedbackText.text = $"Successfully forged: {item.upgradeName}!";
                }
            }
            else if (currentManager.CanPurchase(item, out string failReason) == false)
            {
                if (feedbackText != null)
                {
                    feedbackText.text = failReason;
                }
            }

            RefreshAllSlots();
            UpdateShardsDisplay();
        }

        private void RefreshAllSlots()
        {
            int shards = GetCurrentShards();
            for (int i = 0; i < spawnedSlots.Count; i++)
            {
                if (spawnedSlots[i] != null)
                {
                    spawnedSlots[i].RefreshState(currentManager, shards);
                }
            }
        }

        private void ClearSlots()
        {
            for (int i = 0; i < spawnedSlots.Count; i++)
            {
                if (spawnedSlots[i] != null) Destroy(spawnedSlots[i].gameObject);
            }
            spawnedSlots.Clear();
        }

        private void UpdateShardsDisplay()
        {
            if (currentShardsText != null)
            {
                currentShardsText.text = $"Light Shards: {GetCurrentShards()} LS";
            }
        }

        private int GetCurrentShards()
        {
            PlayerStats stats = FindAnyObjectByType<PlayerStats>();
            if (stats != null) return stats.LightShards;
            return SaveManager.Instance != null ? SaveManager.Instance.CurrentData.lightShardsCount : 0;
        }

        private void LockPlayerControl(bool locked)
        {
            if (cachedPlayer == null) cachedPlayer = FindAnyObjectByType<PlayerController>();
            if (cachedPlayer != null)
            {
                cachedPlayer.SetControlEnabled(!locked);
            }
        }

        [ContextMenu("Test: Open Shop (Unlocked - 8 Items)")]
        private void TestOpenUnlocked() => OpenShop(UpgradeManager.Instance, true);
        [ContextMenu("Test: Open Shop (Locked - Boran Not Rescued)")]
        private void TestOpenLocked() => OpenShop(UpgradeManager.Instance, false);
    }
}