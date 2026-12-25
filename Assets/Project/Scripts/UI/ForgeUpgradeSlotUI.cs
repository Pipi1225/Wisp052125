using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CradleOfLight.Upgrades;

namespace CradleOfLight.UI
{
    /// <summary>
    /// Single upgrade entry row (slot) displayed inside ForgeShopUI.
    /// </summary>
    public class ForgeUpgradeSlotUI : MonoBehaviour
    {
        [Header("UI Elements")]
        [SerializeField] private Image iconImage;
        [SerializeField] private TextMeshProUGUI nameText;
        [SerializeField] private TextMeshProUGUI descriptionText;
        [SerializeField] private TextMeshProUGUI costText;
        [SerializeField] private Button buyButton;
        [SerializeField] private TextMeshProUGUI buyButtonLabel;

        [Header("Status Colors")]
        [SerializeField] private Color affordableColor = new Color(1f, 0.82f, 0.4f, 1f);
        [SerializeField] private Color unaffordableColor = new Color(0.95f, 0.35f, 0.35f, 1f);
        [SerializeField] private Color purchasedColor = new Color(0.25f, 0.85f, 0.65f, 1f);
        [SerializeField] private Color lockedColor = new Color(0.6f, 0.65f, 0.72f, 1f);

        private UpgradeItemSO boundItem;
        private Action<UpgradeItemSO> onPurchaseClicked;

        public void Setup(UpgradeItemSO item, UpgradeManager manager, int currentShards, Action<UpgradeItemSO> onClick)
        {
            boundItem = item;
            onPurchaseClicked = onClick;

            if (item == null) return;

            if (iconImage != null)
            {
                iconImage.sprite = item.icon;
                iconImage.enabled = item.icon != null;
            }
            if (nameText != null) nameText.text = item.upgradeName;
            if (descriptionText != null) descriptionText.text = item.description;

            if (buyButton != null)
            {
                buyButton.onClick.RemoveAllListeners();
                buyButton.onClick.AddListener(HandleBuyClicked);
            }

            RefreshState(manager, currentShards);
        }

        public void RefreshState(UpgradeManager manager, int currentShards)
        {
            if (boundItem == null || manager == null) return;

            bool isOwned = manager.IsPurchased(boundItem.upgradeID);
            bool prereqMet = manager.HasPrerequisiteMet(boundItem);
            bool canAfford = currentShards >= boundItem.costInShards;

            if (isOwned)
            {
                if (costText != null)
                {
                    costText.text = "OWNED";
                    costText.color = purchasedColor;
                }
                if (buyButton != null) buyButton.interactable = false;
                if (buyButtonLabel != null) buyButtonLabel.text = "Purchased";
            }
            else if (!prereqMet)
            {
                UpgradeItemSO req = manager.FindByID(boundItem.requiredUpgradeID);
                string reqName = req != null ? req.upgradeName : boundItem.requiredUpgradeID;
                if (costText != null)
                {
                    costText.text = $"{boundItem.costInShards} LS";
                    costText.color = lockedColor;
                }
                if (buyButton != null) buyButton.interactable = false;
                if (buyButtonLabel != null) buyButtonLabel.text = $"Needs {reqName}";
            }
            else
            {
                if (costText != null)
                {
                    costText.text = $"{boundItem.costInShards} LS";
                    costText.color = canAfford ? affordableColor : unaffordableColor;
                }
                if (buyButton != null) buyButton.interactable = canAfford;
                if (buyButtonLabel != null) buyButtonLabel.text = canAfford ? "Upgrade" : "Not Enough LS";
            }
        }

        private void HandleBuyClicked()
        {
            if (boundItem != null)
            {
                onPurchaseClicked?.Invoke(boundItem);
            }
        }
    }
}