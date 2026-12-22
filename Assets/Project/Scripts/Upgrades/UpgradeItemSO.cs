using UnityEngine;

namespace CradleOfLight.Upgrades
{
    /// <summary>
    /// Data configuration for each upgrade at Boran's Forge (extensible for Ignis/Lyra later).
    /// </summary>
    [CreateAssetMenu(fileName = "UPG_NewUpgrade", menuName = "Cradle of Light/Upgrades/Upgrade Item")]
    public class UpgradeItemSO : ScriptableObject
    {
        [Header("Identity")]
        public string upgradeID = "UPG_ManaTank_1";
        public string upgradeName = "Mana Tank Tier I";
        [TextArea(2, 4)]
        public string description = "Increases max Mana capacity from 100 to 125.";
        public Sprite icon;

        [Header("Cost & Prerequisite")]
        [Min(0)] public int costInShards = 45;
        [Tooltip("Leave empty if purchasable immediately. Example: Mana Tank II requires 'UPG_ManaTank_1'.")]
        public string requiredUpgradeID = "";

        [Header("Gameplay Effect")]
        public UpgradeType type = UpgradeType.MaxManaTank;
        [Tooltip("125/150/200 (MaxMana), 3 (Regen/s), 2 (QuickCharge s), 1.5 (Aura mult), 2 (Pierce Hit), 1.5 (Burst AOE).")]
        public float valueModifier = 125.0f;
    }
}