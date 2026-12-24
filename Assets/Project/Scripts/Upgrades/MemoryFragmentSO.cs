using UnityEngine;

namespace CradleOfLight.Upgrades
{
    /// <summary>
    /// Data for a single ancient Memory Fragment (Wind Region contains Fragment #01 in LVL-02 and Fragment #02 in LVL-03).
    /// </summary>
    [CreateAssetMenu(fileName = "Fragment_01", menuName = "Cradle of Light/Lore/MemoryFragmentSO")]
    public class MemoryFragmentSO : ScriptableObject
    {
        public int fragmentID = 1;
        public string title = "Memory Fragment #01";
        public string areaName = "Wind Region - Whispering Caverns";

        [TextArea(4, 10)]
        public string loreContent = "Ancient inscription...";
    }
}