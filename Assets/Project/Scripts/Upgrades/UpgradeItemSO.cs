using UnityEngine;

namespace CradleOfLight.Upgrades
{
    /// <summary>
    /// Cấu hình dữ liệu cho từng gói nâng cấp tại Lò rèn Boran (và mở rộng cho Ignis/Lyra sau này).
    /// </summary>
    [CreateAssetMenu(fileName = "UPG_NewUpgrade", menuName = "Cradle of Light/Upgrades/Upgrade Item")]
    public class UpgradeItemSO : ScriptableObject
    {
        [Header("Identity")]
        public string upgradeID = "UPG_ManaTank_1";
        public string upgradeName = "Bình Mana Cấp I";
        [TextArea(2, 4)]
        public string description = "Tăng dung lượng Mana tối đa từ 100 lên 125 điểm.";
        public Sprite icon;

        [Header("Cost & Prerequisite")]
        [Min(0)] public int costInShards = 45;
        [Tooltip("Để trống nếu mua được ngay. VD: Mana Tank II điền 'UPG_ManaTank_1'.")]
        public string requiredUpgradeID = "";

        [Header("Gameplay Effect")]
        public UpgradeType type = UpgradeType.MaxManaTank;
        [Tooltip("125/150/200 (MaxMana), 3 (Regen/s), 2 (QuickCharge s), 1.5 (Aura mult), 2 (Pierce Hit), 1.5 (Burst AOE).")]
        public float valueModifier = 125.0f;
    }
}