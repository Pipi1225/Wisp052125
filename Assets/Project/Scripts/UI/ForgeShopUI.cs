using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using CradleOfLight.Core;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Player;
using CradleOfLight.Upgrades;

namespace CradleOfLight.UI
{
    /// <summary>
    /// Giao diện Lò rèn Boran (MEC-07):
    /// - Khi đã cứu Boran (hoặc bật demoUnlockForge): hiện 8 gói nâng cấp, trừ LS & áp chỉ số tức thì.
    /// - Khi chưa cứu Boran: hiện bảng khóa + tooltip gợi ý giải cứu Boran ở LVL-02.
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
            "Lò rèn đã nguội lạnh...\nHãy tìm và giải cứu Thợ rèn Boran bị giam giữ trong Hẻm Núi Thì Thầm (LVL-02) để mở khóa nâng cấp!";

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

        /// <summary>Mở giao diện Lò rèn (được BoranNPC gọi khi bấm [F]).</summary>
        public void OpenShop(UpgradeManager mgr, bool isBoranRescued)
        {
            currentManager = mgr != null ? mgr : UpgradeManager.Instance;
            isOpen = true;
            openedFrame = Time.frameCount;

            LockPlayerControl(true);

            if (shopPanel != null) shopPanel.SetActive(true);
            if (titleText != null) titleText.text = isBoranRescued ? "LÒ RÈN ÁNH SÁNG — BORAN" : "LÒ RÈN ĐÃ TẮT LỬA";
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
                    feedbackText.text = $"Đã rèn thành công: {item.upgradeName}!";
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
                currentShardsText.text = $"Mảnh Sáng: {GetCurrentShards()} LS";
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
        [ContextMenu("Test: Open Shop (Locked - Chưa cứu Boran)")]
        private void TestOpenLocked() => OpenShop(UpgradeManager.Instance, false);
    }
}