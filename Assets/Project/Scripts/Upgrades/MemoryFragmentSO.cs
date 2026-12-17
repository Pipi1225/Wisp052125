using UnityEngine;

namespace CradleOfLight.Upgrades
{
    /// <summary>
    /// Dữ liệu 1 Mảnh Ký Ức cổ đại (Vùng Gió gồm Mảnh #01 tại LVL-02 và Mảnh #02 tại LVL-03).
    /// </summary>
    [CreateAssetMenu(fileName = "Fragment_01", menuName = "CradleOfLight/Lore/MemoryFragmentSO")]
    public class MemoryFragmentSO : ScriptableObject
    {
        public int fragmentID = 1;
        public string title = "Mảnh Ký Ức #01";
        public string areaName = "Vùng Gió — Hẻm Núi Thì Thầm";

        [TextArea(4, 10)]
        public string loreContent = "Nội dung cổ ngữ...";
    }
}