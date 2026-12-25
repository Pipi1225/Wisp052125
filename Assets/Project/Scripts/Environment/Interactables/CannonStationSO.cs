using UnityEngine;

namespace CradleOfLight.Environment.Interactables
{
    /// <summary>
    /// Travel Cannon station data (Open/Closed: adding a new region only requires creating one new SO asset).
    /// </summary>
    [CreateAssetMenu(fileName = "Cannon_NewStation", menuName = "Cradle of Light/Travel Cannon/Cannon Station")]
    public class CannonStationSO : ScriptableObject
    {
        [Header("Station Identity")]
        public string cannonID = "CANNON_Hub_Base";
        public string displayName = "Sacred Tree of Light (Main Base)";
        public string sceneName = "AREA02_TheCradle_Hub";

        [Header("Base Rule")]
        [Tooltip("Set True only for the Travel Cannon located at the Main Base: automatically unlocks once any field cannon is unlocked.")]
        public bool isHubBaseCannon = false;

        [Header("Locked Feedback")]
        public string lockedHintMessage = "Currently Locked";
    }
}