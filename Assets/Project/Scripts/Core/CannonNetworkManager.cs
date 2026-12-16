using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Environment.Interactables;
using CradleOfLight.Player;
using CradleOfLight.UI;

namespace CradleOfLight.Core
{
    /// <summary>
    /// Quản lý mạng lưới Khẩu Đại Bác Dịch Chuyển toàn bản đồ Metroidvania.
    /// Gắn chung trên GameManager.prefab (DontDestroyOnLoad).
    /// </summary>
    public class CannonNetworkManager : MonoBehaviour
    {
        public static CannonNetworkManager Instance { get; private set; }

        [Header("All Cannon Stations (Kéo toàn bộ CannonStationSO vào đây)")]
        [SerializeField] private List<CannonStationSO> allStations = new List<CannonStationSO>();

        [Header("Runtime Travel State")]
        [SerializeField] private string pendingArrivalCannonID = "";

        private readonly HashSet<string> fallbackUnlockedIDs = new HashSet<string>();
        private bool isTraveling = false;

        public IReadOnlyList<CannonStationSO> AllStations => allStations;
        public string PendingArrivalCannonID => pendingArrivalCannonID;
        public bool IsTraveling => isTraveling;

        /// <summary>Bắn ra khi một khẩu Đại Bác được mở khóa để các TravelCannon trong Scene tự cập nhật trạng thái.</summary>
        public static event Action<string> OnCannonUnlocked;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        /// <summary>
        /// Đảm bảo trạm Đại Bác có mặt trong allStations (hỗ trợ cả khi GameManager đi từ Scene khác sang).
        /// </summary>
        public void RegisterStation(CannonStationSO station)
        {
            if (station == null || string.IsNullOrEmpty(station.cannonID)) return;
            if (FindStationByID(station.cannonID) == null)
            {
                allStations.Add(station);
            }
        }

        /// <summary>
        /// Mở khóa khẩu Đại Bác theo ID.
        /// Luật Base (schema_design 2.1.3): Khi mở ít nhất 1 khẩu ngoài -> tự mở luôn khẩu có isHubBaseCannon == true.
        /// </summary>
        public void UnlockCannon(string cannonID, bool triggerAutosave = true)
        {
            if (string.IsNullOrEmpty(cannonID)) return;

            bool alreadyUnlocked = IsCannonUnlocked(cannonID);
            RegisterUnlockedInternal(cannonID);

            CannonStationSO unlockedStation = FindStationByID(cannonID);
            if (unlockedStation == null || !unlockedStation.isHubBaseCannon)
            {
                for (int i = 0; i < allStations.Count; i++)
                {
                    CannonStationSO station = allStations[i];
                    if (station != null && station.isHubBaseCannon && !IsCannonUnlocked(station.cannonID))
                    {
                        RegisterUnlockedInternal(station.cannonID);
                        OnCannonUnlocked?.Invoke(station.cannonID);
                        Debug.Log($"[CannonNetworkManager] Luật Base -> Tự động mở khóa khẩu Hub Base: {station.cannonID}");
                    }
                }
            }

            if (!alreadyUnlocked)
            {
                if (triggerAutosave)
                {
                    SaveManager.Instance?.TriggerAutosave();
                }
                OnCannonUnlocked?.Invoke(cannonID);
                Debug.Log($"[CannonNetworkManager] Đã mở khóa trạm Đại Bác: {cannonID}");
            }
        }

        public bool IsCannonUnlocked(string cannonID)
        {
            if (string.IsNullOrEmpty(cannonID)) return false;

            if (SaveManager.Instance != null && SaveManager.Instance.WorldState != null)
            {
                return SaveManager.Instance.WorldState.IsCannonUnlocked(cannonID);
            }

            return fallbackUnlockedIDs.Contains(cannonID);
        }

        /// <summary>Trả về danh sách các trạm đã mở khóa ngoại trừ trạm đang đứng (excludeID).</summary>
        public List<CannonStationSO> GetAvailableDestinations(string excludeID)
        {
            List<CannonStationSO> result = new List<CannonStationSO>();
            for (int i = 0; i < allStations.Count; i++)
            {
                CannonStationSO station = allStations[i];
                if (station == null) continue;
                if (station.cannonID == excludeID) continue;
                if (IsCannonUnlocked(station.cannonID))
                {
                    result.Add(station);
                }
            }
            return result;
        }

        public CannonStationSO FindStationByID(string cannonID)
        {
            if (string.IsNullOrEmpty(cannonID)) return null;
            for (int i = 0; i < allStations.Count; i++)
            {
                if (allStations[i] != null && allStations[i].cannonID == cannonID)
                {
                    return allStations[i];
                }
            }
            return null;
        }

        /// <summary>Điều phối toàn bộ chuỗi bay Đại Bác từ trạm origin sang trạm đích dest.</summary>
        public void StartCannonTravel(TravelCannon origin, CannonStationSO dest)
        {
            if (isTraveling || origin == null || dest == null) return;
            StartCoroutine(CannonTravelRoutine(origin, dest));
        }

        private IEnumerator CannonTravelRoutine(TravelCannon origin, CannonStationSO dest)
        {
            bool sameScene = string.Equals(dest.sceneName, SceneManager.GetActiveScene().name, StringComparison.OrdinalIgnoreCase);

            // Nếu bay sang Scene khác nhưng Scene chưa đăng ký Build Settings -> báo nhẹ thay vì crash
            if (!sameScene && !Application.CanStreamedLevelBeLoaded(dest.sceneName))
            {
                Debug.LogWarning($"[CannonNetworkManager] Scene '{dest.sceneName}' chưa có trong Build Settings!");
                DialogueUI.Instance?.ShowNotification($"Khu vực '{dest.displayName}' chưa sẵn sàng.");

                PlayerController p = FindAnyObjectByType<PlayerController>();
                if (p != null) p.SetControlEnabled(true);
                yield break;
            }

            isTraveling = true;
            pendingArrivalCannonID = dest.cannonID;

            GameManager.Instance?.ChangeState(GameState.Cutscene);

            // Pha 1: Xoay nòng -> Hút Tinh linh -> Tụ lực -> Bắn vút lên trời
            yield return origin.PlayLaunchSequence(dest);

            if (sameScene)
            {
                // Bay trực tiếp tới khẩu đích trong cùng 1 Scene (cực tiện test trên Thuan.unity!)
                yield return ExecutePendingLandingInCurrentScene();
            }
            else
            {
                // Lưu điểm đến vào SaveData rồi load Scene đích (HandleSceneLoaded sẽ đón hạ cánh)
                if (SaveManager.Instance != null && SaveManager.Instance.CurrentData != null)
                {
                    SaveManager.Instance.CurrentData.currentSceneName = dest.sceneName;
                }

                if (GameManager.Instance != null)
                {
                    GameManager.Instance.LoadScene(dest.sceneName);
                }
                else
                {
                    SceneManager.LoadScene(dest.sceneName);
                }
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (string.IsNullOrEmpty(pendingArrivalCannonID)) return;
            StartCoroutine(ExecutePendingLandingInCurrentScene());
        }

        private IEnumerator ExecutePendingLandingInCurrentScene()
        {
            // Chờ 1 frame để mọi TravelCannon & Player trong Scene mới Awake() xong
            yield return null;

            string arrivalID = pendingArrivalCannonID;
            pendingArrivalCannonID = string.Empty;

            TravelCannon targetCannon = FindSceneCannonByID(arrivalID);
            PlayerController player = FindAnyObjectByType<PlayerController>();

            if (targetCannon != null && player != null)
            {
                yield return targetCannon.PlayLandingSequence(player);
            }
            else
            {
                Debug.LogWarning($"[CannonNetworkManager] Không tìm thấy khẩu đích '{arrivalID}' hoặc Player trong Scene mới!");
                if (player != null)
                {
                    if (player.Rb != null) player.Rb.simulated = true;
                    player.SetControlEnabled(true);
                }
                GameManager.Instance?.ChangeState(GameState.Gameplay);
            }

            isTraveling = false;
        }

        private TravelCannon FindSceneCannonByID(string cannonID)
        {
            TravelCannon[] cannons = FindObjectsByType<TravelCannon>(FindObjectsSortMode.None);
            for (int i = 0; i < cannons.Length; i++)
            {
                if (cannons[i] != null && cannons[i].StationID == cannonID)
                {
                    return cannons[i];
                }
            }
            return null;
        }

        private void RegisterUnlockedInternal(string cannonID)
        {
            fallbackUnlockedIDs.Add(cannonID);
            if (SaveManager.Instance != null && SaveManager.Instance.WorldState != null)
            {
                SaveManager.Instance.WorldState.RegisterCannonUnlocked(cannonID);
            }
        }
    }
}