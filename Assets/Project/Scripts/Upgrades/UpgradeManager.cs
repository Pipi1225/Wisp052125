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
    /// Manages the 8 upgrades at Boran's Forge (MEC-07).
    /// Should be attached alongside GameManager.prefab (DontDestroyOnLoad) to automatically sync stats across all scenes.
    /// </summary>
    public class UpgradeManager : MonoBehaviour
    {
        public static UpgradeManager Instance { get; private set; }

        [Header("Catalog (Assign all 8 UpgradeItemSO assets here)")]
        [SerializeField] private List<UpgradeItemSO> catalog = new List<UpgradeItemSO>();

        [Header("Audio")]
        [SerializeField] private SoundData purchaseSuccessSFX;
        [SerializeField] private SoundData purchaseFailedSFX;

        private readonly HashSet<string> purchasedIDs = new HashSet<string>();

        public IReadOnlyList<UpgradeItemSO> Catalog => catalog;
        public IReadOnlyCollection<string> PurchasedIDs => purchasedIDs;

        /// <summary>Invoked whenever an upgrade is applied to the Player (can be subscribed to for VFX/Anim).</summary>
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
                failReason = "Invalid upgrade item.";
                return false;
            }

            if (IsPurchased(item.upgradeID))
            {
                failReason = "Already owned";
                return false;
            }

            if (!HasPrerequisiteMet(item))
            {
                UpgradeItemSO req = FindByID(item.requiredUpgradeID);
                string reqName = req != null ? req.upgradeName : item.requiredUpgradeID;
                failReason = $"Requires: {reqName}";
                return false;
            }

            PlayerStats stats = FindAnyObjectByType<PlayerStats>();
            int currentLS = stats != null
                ? stats.LightShards
                : (SaveManager.Instance != null ? SaveManager.Instance.CurrentData.lightShardsCount : 0);

            if (currentLS < item.costInShards)
            {
                failReason = "Not enough Light Shards (LS)";
                return false;
            }

            return true;
        }

        /// <summary>Validates requirements, deducts LS, saves data, applies effects to the Player, and triggers autosave.</summary>
        public bool TryPurchaseUpgrade(UpgradeItemSO item)
        {
            if (!CanPurchase(item, out string reason))
            {
                AudioManager.Instance?.PlaySFX(purchaseFailedSFX);
                Debug.Log($"[UpgradeManager] Cannot purchase '{item?.upgradeName}': {reason}");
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
            Debug.Log($"[UpgradeManager] Purchased upgrade: {item.upgradeName} (-{item.costInShards} LS)");
            return true;
        }

        /// <summary>Applies a single upgrade's stat modifiers directly to PlayerStats / PlayerCombat / PlayerLightAura.</summary>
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

        /// <summary>Reapplies all purchased upgrades on scene load (sorted ascending by valueModifier for MaxManaTank).</summary>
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
                Debug.Log("[UpgradeManager] Debug: Added +200 LS to Player.");
            }
        }

        [ContextMenu("Debug: Unlock FULL Player (All Abilities + All 8 Upgrades)")]
        public void DebugUnlockFullPlayer()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[UpgradeManager] Enter Play Mode before running Debug Unlock!");
                return;
            }

            // 1. Unlock all mobility abilities (Launch, Air Dash, Zephyr Resistance)
            PlayerAbilities abilities = FindAnyObjectByType<PlayerAbilities>();
            if (abilities != null)
            {
                abilities.UnlockAbility(PlayerAbilities.AbilityLaunch);
                abilities.UnlockAbility(PlayerAbilities.AbilityAirDash);
                abilities.UnlockAbility(PlayerAbilities.AbilityZephyrResistance);
            }

            // 2. Unlock all 8 Forge upgrades in the catalog (in memory only, without overwriting the save file)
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

            // 3. Apply all stat modifiers to the Player and restore full HP/Mana
            ApplyAllPurchasedUpgradesToPlayer();

            PlayerStats stats = FindAnyObjectByType<PlayerStats>();
            stats?.RestoreFullStats();

            Debug.Log($"[UpgradeManager] Debug: Unlocked FULL abilities + {purchasedIDs.Count} Forge upgrades for Player!");
        }

        [ContextMenu("Debug: Unlock Launch + AirDash Only (Test LVL-02/03)")]
        public void DebugUnlockMobilityOnly()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[UpgradeManager] Enter Play Mode before running Debug Unlock!");
                return;
            }

            PlayerAbilities abilities = FindAnyObjectByType<PlayerAbilities>();
            if (abilities != null)
            {
                abilities.UnlockAbility(PlayerAbilities.AbilityLaunch);
                abilities.UnlockAbility(PlayerAbilities.AbilityAirDash);
                Debug.Log("[UpgradeManager] Debug: Unlocked Launch + AirDash (keeping base damage/wind physics for standard testing).");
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
            Debug.Log("[UpgradeManager] Debug: Cleared all purchased upgrades.");
        }
    }
}