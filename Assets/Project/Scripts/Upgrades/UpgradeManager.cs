using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using CradleOfLight.Core.Audio;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Player;

namespace CradleOfLight.Upgrades
{
    /// <summary>
    /// Quản lý 8 gói nâng cấp tại Lò rèn Boran (MEC-07).
    /// Nên gắn cùng GameManager.prefab (DontDestroyOnLoad) để tự đồng bộ chỉ số qua mọi Scene.
    /// </summary>
    public class UpgradeManager : MonoBehaviour
    {
        public static UpgradeManager Instance { get; private set; }

        [Header("Catalog (Kéo đủ 8 UpgradeItemSO vào đây)")]
        [SerializeField] private List<UpgradeItemSO> catalog = new List<UpgradeItemSO>();

        [Header("Audio")]
        [SerializeField] private SoundData purchaseSuccessSFX;
        [SerializeField] private SoundData purchaseFailedSFX;

        private readonly HashSet<string> purchasedIDs = new HashSet<string>();

        public IReadOnlyList<UpgradeItemSO> Catalog => catalog;
        public IReadOnlyCollection<string> PurchasedIDs => purchasedIDs;

        /// <summary>Sự kiện bắn ra mỗi khi một nâng cấp được áp lên Player (Huy có thể đăng ký gắn VFX/Anim).</summary>
        public static event Action<UpgradeItemSO> OnUpgradeApplied;
        public static event Action<UpgradeItemSO> OnUpgradePurchased;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            SyncFromSaveData();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void Start()
        {
            SyncFromSaveData();
            ApplyAllPurchasedUpgradesToPlayer();
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            SyncFromSaveData();
            ApplyAllPurchasedUpgradesToPlayer();
        }

        public void SyncFromSaveData()
        {
            purchasedIDs.Clear();
            if (SaveManager.Instance == null || SaveManager.Instance.CurrentData == null) return;

            var savedList = SaveManager.Instance.CurrentData.purchasedUpgradeIDs;
            if (savedList == null) return;

            for (int i = 0; i < savedList.Count; i++)
            {
                if (!string.IsNullOrEmpty(savedList[i]))
                {
                    purchasedIDs.Add(savedList[i]);
                }
            }
        }

        public bool IsPurchased(string id)
        {
            return !string.IsNullOrEmpty(id) && purchasedIDs.Contains(id);
        }

        public bool HasPrerequisiteMet(UpgradeItemSO item)
        {
            if (item == null) return false;
            if (string.IsNullOrWhiteSpace(item.requiredUpgradeID)) return true;
            return IsPurchased(item.requiredUpgradeID);
        }

        public UpgradeItemSO FindByID(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < catalog.Count; i++)
            {
                if (catalog[i] != null && catalog[i].upgradeID == id)
                {
                    return catalog[i];
                }
            }
            return null;
        }

        public bool CanPurchase(UpgradeItemSO item, out string failReason)
        {
            failReason = string.Empty;
            if (item == null)
            {
                failReason = "Gói nâng cấp không hợp lệ.";
                return false;
            }

            if (IsPurchased(item.upgradeID))
            {
                failReason = "Đã sở hữu";
                return false;
            }

            if (!HasPrerequisiteMet(item))
            {
                UpgradeItemSO req = FindByID(item.requiredUpgradeID);
                string reqName = req != null ? req.upgradeName : item.requiredUpgradeID;
                failReason = $"Cần mua trước: {reqName}";
                return false;
            }

            PlayerStats stats = FindAnyObjectByType<PlayerStats>();
            int currentLS = stats != null
                ? stats.LightShards
                : (SaveManager.Instance != null ? SaveManager.Instance.CurrentData.lightShardsCount : 0);

            if (currentLS < item.costInShards)
            {
                failReason = "Không đủ Mảnh Sáng (LS)";
                return false;
            }

            return true;
        }

        /// <summary>Kiểm tra điều kiện, trừ LS, lưu SaveData, áp hiệu ứng lên Player và Autosave.</summary>
        public bool TryPurchaseUpgrade(UpgradeItemSO item)
        {
            if (!CanPurchase(item, out string reason))
            {
                AudioManager.Instance?.PlaySFX(purchaseFailedSFX);
                Debug.Log($"[UpgradeManager] Không thể mua '{item?.upgradeName}': {reason}");
                return false;
            }

            PlayerStats stats = FindAnyObjectByType<PlayerStats>();
            if (stats != null)
            {
                if (!stats.SpendLightShards(item.costInShards))
                {
                    AudioManager.Instance?.PlaySFX(purchaseFailedSFX);
                    return false;
                }
            }
            else if (SaveManager.Instance != null)
            {
                if (SaveManager.Instance.CurrentData.lightShardsCount < item.costInShards)
                {
                    AudioManager.Instance?.PlaySFX(purchaseFailedSFX);
                    return false;
                }
                SaveManager.Instance.CurrentData.lightShardsCount -= item.costInShards;
            }

            purchasedIDs.Add(item.upgradeID);

            if (SaveManager.Instance != null && SaveManager.Instance.CurrentData != null)
            {
                var savedList = SaveManager.Instance.CurrentData.purchasedUpgradeIDs;
                if (!savedList.Contains(item.upgradeID))
                {
                    savedList.Add(item.upgradeID);
                }
            }

            ApplyUpgradeEffects(item);
            AudioManager.Instance?.PlaySFX(purchaseSuccessSFX);
            SaveManager.Instance?.TriggerAutosave();

            OnUpgradePurchased?.Invoke(item);
            Debug.Log($"[UpgradeManager] Đã mua thành công: {item.upgradeName} (-{item.costInShards} LS)");
            return true;
        }

        /// <summary>Áp chỉ số của 1 gói nâng cấp trực tiếp lên PlayerStats / PlayerCombat / PlayerLightAura.</summary>
        public void ApplyUpgradeEffects(UpgradeItemSO item)
        {
            if (item == null) return;

            PlayerController player = FindAnyObjectByType<PlayerController>();
            PlayerStats stats = player != null ? player.Stats : FindAnyObjectByType<PlayerStats>();
            PlayerCombat combat = player != null ? player.Combat : FindAnyObjectByType<PlayerCombat>();
            PlayerLightAura aura = player != null ? player.Aura : FindAnyObjectByType<PlayerLightAura>();

            switch (item.type)
            {
                case UpgradeType.MaxManaTank:
                    if (stats != null && item.valueModifier > stats.MaxMana)
                    {
                        stats.SetMaxMana(item.valueModifier, refillToMax: true);
                    }
                    break;

                case UpgradeType.FastRecovery:
                    if (combat != null)
                    {
                        combat.SetNormalRegenRate(item.valueModifier);
                    }
                    break;

                case UpgradeType.QuickChargeDelay:
                    if (combat != null)
                    {
                        combat.SetFastRegenDelay(item.valueModifier);
                    }
                    break;

                case UpgradeType.LightAuraRadius:
                    if (aura != null)
                    {
                        aura.SetAuraScale(item.valueModifier);
                    }
                    break;

                case UpgradeType.EmpoweredPierce:
                    if (combat != null)
                    {
                        combat.SetEmpoweredLight(true);
                    }
                    break;

                case UpgradeType.RadiantBurstAOE:
                    if (combat != null)
                    {
                        combat.SetRadiantBurst(true);
                    }
                    break;
            }

            OnUpgradeApplied?.Invoke(item);
        }

        /// <summary>Áp lại toàn bộ nâng cấp đã mua khi mới vào Scene (xếp tăng dần theo valueModifier cho MaxManaTank).</summary>
        public void ApplyAllPurchasedUpgradesToPlayer()
        {
            List<UpgradeItemSO> owned = new List<UpgradeItemSO>();
            for (int i = 0; i < catalog.Count; i++)
            {
                UpgradeItemSO item = catalog[i];
                if (item != null && purchasedIDs.Contains(item.upgradeID))
                {
                    owned.Add(item);
                }
            }

            owned.Sort((a, b) => a.valueModifier.CompareTo(b.valueModifier));

            for (int i = 0; i < owned.Count; i++)
            {
                ApplyUpgradeEffects(owned[i]);
            }
        }

        [ContextMenu("Debug: +200 Light Shards (Demo)")]
        public void DebugAdd200Shards()
        {
            PlayerStats stats = FindAnyObjectByType<PlayerStats>();
            if (stats != null)
            {
                stats.AddLightShards(200);
                Debug.Log("[UpgradeManager] Debug: Đã cộng +200 LS cho Player.");
            }
        }

        [ContextMenu("Debug: Unlock FULL Player (All Abilities + All 8 Upgrades)")]
        public void DebugUnlockFullPlayer()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[UpgradeManager] Hãy bấm Play trước khi chạy Debug Unlock!");
                return;
            }

            // 1. Mở toàn bộ kỹ năng cơ động (Launch, Air Dash, Kháng Gió)
            PlayerAbilities abilities = FindAnyObjectByType<PlayerAbilities>();
            if (abilities != null)
            {
                abilities.UnlockAbility(PlayerAbilities.AbilityLaunch);
                abilities.UnlockAbility(PlayerAbilities.AbilityAirDash);
                abilities.UnlockAbility(PlayerAbilities.AbilityZephyrResistance);
            }

            // 2. Mở toàn bộ 8 gói nâng cấp Lò rèn trong catalog (chỉ lưu trong RAM, không ghi đè file save)
            for (int i = 0; i < catalog.Count; i++)
            {
                UpgradeItemSO item = catalog[i];
                if (item == null || string.IsNullOrEmpty(item.upgradeID)) continue;

                purchasedIDs.Add(item.upgradeID);
                if (SaveManager.Instance != null && SaveManager.Instance.CurrentData != null)
                {
                    var savedList = SaveManager.Instance.CurrentData.purchasedUpgradeIDs;
                    if (!savedList.Contains(item.upgradeID))
                    {
                        savedList.Add(item.upgradeID);
                    }
                }
            }

            // 3. Áp toàn bộ chỉ số lên Player & hồi đầy HP/Mana
            ApplyAllPurchasedUpgradesToPlayer();

            PlayerStats stats = FindAnyObjectByType<PlayerStats>();
            stats?.RestoreFullStats();

            Debug.Log($"[UpgradeManager] Debug: Đã mở FULL kỹ năng + {purchasedIDs.Count} nâng cấp Lò rèn cho Player!");
        }

        [ContextMenu("Debug: Unlock Launch + AirDash Only (Test LVL-02/03)")]
        public void DebugUnlockMobilityOnly()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[UpgradeManager] Hãy bấm Play trước khi chạy Debug Unlock!");
                return;
            }

            PlayerAbilities abilities = FindAnyObjectByType<PlayerAbilities>();
            if (abilities != null)
            {
                abilities.UnlockAbility(PlayerAbilities.AbilityLaunch);
                abilities.UnlockAbility(PlayerAbilities.AbilityAirDash);
                Debug.Log("[UpgradeManager] Debug: Đã mở Launch + AirDash (giữ nguyên sát thương/gió gốc để test chuẩn).");
            }
        }

        [ContextMenu("Debug: Reset All Purchased Upgrades")]
        public void DebugResetUpgrades()
        {
            purchasedIDs.Clear();
            if (SaveManager.Instance != null && SaveManager.Instance.CurrentData != null)
            {
                SaveManager.Instance.CurrentData.purchasedUpgradeIDs.Clear();
                SaveManager.Instance.CurrentData.currentMaxMana = 100f;
            }
            Debug.Log("[UpgradeManager] Debug: Đã xóa danh sách nâng cấp đã mua.");
        }
    }
}