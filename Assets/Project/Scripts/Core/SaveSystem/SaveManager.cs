using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CradleOfLight.Core.SaveSystem
{
    public class SaveManager : MonoBehaviour
    {
        public static SaveManager Instance { get; private set; }

        [Header("Runtime State")]
        [SerializeField] private GameSaveData currentData = new GameSaveData();

        private readonly WorldState worldState = new WorldState();
        private string savePath;

        public GameSaveData CurrentData => currentData;
        public WorldState WorldState => worldState;

        /// <summary>HUDController sẽ đăng ký sự kiện này để hiện icon đốm sáng xoay 1.5s</summary>
        public event Action OnAutosaveTriggered;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            savePath = Application.persistentDataPath;
            worldState.LoadFromSaveData(currentData);
        }

        public string GetSlotFilePath(int slotIndex)
        {
            int clamped = Mathf.Clamp(slotIndex, 1, 3);
            return Path.Combine(savePath, $"save_slot_{clamped}.json");
        }

        public bool HasSaveFile(int slotIndex) => File.Exists(GetSlotFilePath(slotIndex));

        public void SaveGame(int slotIndex)
        {
            currentData.saveSlotIndex = Mathf.Clamp(slotIndex, 1, 3);
            currentData.currentSceneName = SceneManager.GetActiveScene().name;
            worldState.WriteToSaveData(currentData);

            string json = JsonUtility.ToJson(currentData, true);
            string filePath = GetSlotFilePath(currentData.saveSlotIndex);

            try
            {
                File.WriteAllText(filePath, json);
                Debug.Log($"[SaveManager] Saved slot {currentData.saveSlotIndex} -> {filePath}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveManager] Failed to save file: {e.Message}");
            }
        }

        public GameSaveData LoadGame(int slotIndex)
        {
            string filePath = GetSlotFilePath(slotIndex);

            if (!File.Exists(filePath))
            {
                Debug.LogWarning($"[SaveManager] Slot {slotIndex} không tồn tại, tạo dữ liệu mới.");
                currentData = new GameSaveData { saveSlotIndex = Mathf.Clamp(slotIndex, 1, 3) };
                worldState.LoadFromSaveData(currentData);
                return currentData;
            }

            try
            {
                string json = File.ReadAllText(filePath);
                GameSaveData loaded = JsonUtility.FromJson<GameSaveData>(json);
                if (loaded == null)
                {
                    Debug.LogError($"[SaveManager] File save slot {slotIndex} bị lỗi định dạng JSON!");
                    return null;
                }

                currentData = loaded;
                worldState.LoadFromSaveData(currentData);
                Debug.Log($"[SaveManager] Loaded slot {slotIndex} thành công.");
                return currentData;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveManager] Lỗi đọc file save slot {slotIndex}: {e.Message}");
                return null;
            }
        }

        public void TriggerAutosave()
        {
            SaveGame(currentData.saveSlotIndex);
            OnAutosaveTriggered?.Invoke();
        }
    }
}