using UnityEngine;

namespace CradleOfLight.Environment.Interactables
{
    /// <summary>
    /// Dữ liệu trạm Đại Bác Dịch Chuyển (Open/Closed: thêm vùng mới chỉ cần tạo thêm 1 asset SO này).
    /// </summary>
    [CreateAssetMenu(fileName = "Cannon_NewStation", menuName = "Cradle of Light/Travel Cannon/Cannon Station")]
    public class CannonStationSO : ScriptableObject
    {
        [Header("Station Identity")]
        public string cannonID = "CANNON_Hub_Base";
        public string displayName = "Cổ Thụ Ánh Sáng (Main Base)";
        public string sceneName = "AREA02_TheCradle_Hub";

        [Header("Base Rule")]
        [Tooltip("Tích True duy nhất cho khẩu Đại Bác đặt tại Main Base: sẽ tự động mở khóa khi mở được bất kỳ khẩu ngoài nào.")]
        public bool isHubBaseCannon = false;

        [Header("Locked Feedback")]
        public string lockedHintMessage = "Tạm chưa mở khóa";
    }
}