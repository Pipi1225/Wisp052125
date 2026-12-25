using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CradleOfLight.Core.SaveSystem
{
    [Serializable]
    public struct SaveSlotSummary
    {
        public int slotIndex;
        public bool exists;
        public bool isCorrupted;
        public string gameMode;
        public string currentSceneName;
        public int lightShards;
        public int purifiedAreasCount;
        public int rescuedNPCsCount;
        public DateTime lastWriteLocal;
    }

    public class SaveManager : MonoBehaviour
    {
        public static SaveManager Instance { get; private set; }

        private const string EncryptedHeader = "COL1:";
        private const string ObfuscationKey = "CradleOfLight_Team3009_SaveKey";

        [Header("Save Configuration")]
        [SerializeField] private bool encryptSaveFiles = true;

        [Header("Runtime State")]
        [SerializeField] private GameSaveData currentData = new GameSaveData();

        private readonly WorldState worldState = new WorldState();
        private string savePath;

        public GameSaveData CurrentData => currentData;
        public WorldState WorldState => worldState;

        /// <summary>HUDController subscribes to this event to display the spinning light orb icon for 1.5s.</summary>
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
            if (string.IsNullOrEmpty(savePath)) savePath = Application.persistentDataPath;
            return Path.Combine(savePath, $"save_slot_{clamped}.json");
        }

        public bool HasSaveFile(int slotIndex) => File.Exists(GetSlotFilePath(slotIndex));

        public GameSaveData CreateNewSave(int slotIndex, string gameMode = "Campaign", string startScene = "LVL01_AwakeningHollow")
        {
            int clamped = Mathf.Clamp(slotIndex, 1, 3);
            currentData = new GameSaveData
            {
                saveSlotIndex = clamped,
                gameMode = string.IsNullOrWhiteSpace(gameMode) ? "Campaign" : gameMode,
                currentSceneName = startScene,
                lastCheckpointPosition = Vector3.zero,
                currentHealth = 3,
                currentMaxMana = 100f,
                lightShardsCount = 0
            };

            worldState.LoadFromSaveData(currentData);
            WriteDataToDisk(currentData, clamped);
            return currentData;
        }

        public void SaveGame(int slotIndex)
        {
            int clamped = Mathf.Clamp(slotIndex, 1, 3);
            currentData.saveSlotIndex = clamped;

            string activeScene = SceneManager.GetActiveScene().name;
            if (!string.IsNullOrEmpty(activeScene) && !string.Equals(activeScene, "MainMenu", StringComparison.OrdinalIgnoreCase))
            {
                currentData.currentSceneName = activeScene;
            }

            worldState.WriteToSaveData(currentData);
            WriteDataToDisk(currentData, clamped);
        }

        public GameSaveData LoadGame(int slotIndex)
        {
            int clamped = Mathf.Clamp(slotIndex, 1, 3);
            string filePath = GetSlotFilePath(clamped);

            if (!File.Exists(filePath))
            {
                Debug.LogWarning($"[SaveManager] Slot {clamped} does not exist; creating fresh save data.");
                currentData = new GameSaveData { saveSlotIndex = clamped };
                worldState.LoadFromSaveData(currentData);
                return currentData;
            }

            GameSaveData loaded = ReadDataFromDisk(filePath, out bool corrupted);
            if (corrupted || loaded == null)
            {
                Debug.LogError($"[SaveManager] Save slot {clamped} file is corrupted!");
                return null;
            }

            loaded.saveSlotIndex = clamped;
            currentData = loaded;
            worldState.LoadFromSaveData(currentData);
            Debug.Log($"[SaveManager] Loaded slot {clamped} successfully (Scene: {currentData.currentSceneName}).");
            return currentData;
        }

        public void DeleteSlot(int slotIndex)
        {
            string filePath = GetSlotFilePath(slotIndex);
            if (File.Exists(filePath))
            {
                try
                {
                    File.Delete(filePath);
                    Debug.Log($"[SaveManager] Deleted save slot {slotIndex}.");
                }
                catch (Exception e)
                {
                    Debug.LogError($"[SaveManager] Failed to delete slot {slotIndex}: {e.Message}");
                }
            }
        }

        public SaveSlotSummary GetSlotSummary(int slotIndex)
        {
            int clamped = Mathf.Clamp(slotIndex, 1, 3);
            string filePath = GetSlotFilePath(clamped);

            SaveSlotSummary summary = new SaveSlotSummary
            {
                slotIndex = clamped,
                exists = File.Exists(filePath)
            };

            if (!summary.exists) return summary;

            summary.lastWriteLocal = File.GetLastWriteTime(filePath);
            GameSaveData data = ReadDataFromDisk(filePath, out bool corrupted);
            summary.isCorrupted = corrupted || data == null;

            if (!summary.isCorrupted)
            {
                summary.gameMode = string.IsNullOrEmpty(data.gameMode) ? "Campaign" : data.gameMode;
                summary.currentSceneName = data.currentSceneName;
                summary.lightShards = data.lightShardsCount;
                summary.purifiedAreasCount = data.purifiedAreaIDs != null ? data.purifiedAreaIDs.Count : 0;
                summary.rescuedNPCsCount = data.rescuedNPCIDs != null ? data.rescuedNPCIDs.Count : 0;
            }

            return summary;
        }

        /// <summary>Finds the most recently saved valid slot for the MainMenuUI Continue button (returns -1 if none).</summary>
        public int GetMostRecentValidSlot()
        {
            int bestSlot = -1;
            DateTime latestTime = DateTime.MinValue;

            for (int i = 1; i <= 3; i++)
            {
                SaveSlotSummary s = GetSlotSummary(i);
                if (s.exists && !s.isCorrupted && s.lastWriteLocal >= latestTime)
                {
                    latestTime = s.lastWriteLocal;
                    bestSlot = i;
                }
            }

            return bestSlot;
        }

        public void TriggerAutosave()
        {
            SaveGame(currentData.saveSlotIndex);
            OnAutosaveTriggered?.Invoke();
        }

        private void WriteDataToDisk(GameSaveData data, int slotIndex)
        {
            string filePath = GetSlotFilePath(slotIndex);
            try
            {
                string json = JsonUtility.ToJson(data, true);
                string payload = encryptSaveFiles ? EncryptPayload(json) : json;
                File.WriteAllText(filePath, payload, Encoding.UTF8);
                Debug.Log($"[SaveManager] Saved slot {slotIndex} -> {filePath}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveManager] Failed to save file: {e.Message}");
            }
        }

        private GameSaveData ReadDataFromDisk(string filePath, out bool isCorrupted)
        {
            isCorrupted = false;
            try
            {
                string raw = File.ReadAllText(filePath, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(raw))
                {
                    isCorrupted = true;
                    return null;
                }

                string json = raw.StartsWith(EncryptedHeader, StringComparison.Ordinal)
                    ? DecryptPayload(raw)
                    : raw;

                GameSaveData loaded = JsonUtility.FromJson<GameSaveData>(json);
                if (loaded == null)
                {
                    isCorrupted = true;
                    return null;
                }

                return loaded;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SaveManager] Failed to read/decrypt save file '{filePath}': {e.Message}");
                isCorrupted = true;
                return null;
            }
        }

        private static string EncryptPayload(string plainJson)
        {
            byte[] dataBytes = Encoding.UTF8.GetBytes(plainJson);
            byte[] keyBytes = Encoding.UTF8.GetBytes(ObfuscationKey);
            for (int i = 0; i < dataBytes.Length; i++)
            {
                dataBytes[i] = (byte)(dataBytes[i] ^ keyBytes[i % keyBytes.Length]);
            }
            return EncryptedHeader + Convert.ToBase64String(dataBytes);
        }

        private static string DecryptPayload(string encoded)
        {
            string base64 = encoded.Substring(EncryptedHeader.Length);
            byte[] dataBytes = Convert.FromBase64String(base64);
            byte[] keyBytes = Encoding.UTF8.GetBytes(ObfuscationKey);
            for (int i = 0; i < dataBytes.Length; i++)
            {
                dataBytes[i] = (byte)(dataBytes[i] ^ keyBytes[i % keyBytes.Length]);
            }
            return Encoding.UTF8.GetString(dataBytes);
        }

        // ==================== QUICK CONTEXT MENU TESTS (PHASE 2 QA) ====================

        [ContextMenu("Debug: Print All 3 Save Slots Summary")]
        private void DebugPrintAllSlots()
        {
            for (int i = 1; i <= 3; i++)
            {
                SaveSlotSummary s = GetSlotSummary(i);
                if (!s.exists)
                {
                    Debug.Log($"[SaveManager] Slot {i}: [EMPTY] ({GetSlotFilePath(i)})");
                }
                else if (s.isCorrupted)
                {
                    Debug.LogWarning($"[SaveManager] Slot {i}: [CORRUPTED FILE] ({GetSlotFilePath(i)})");
                }
                else
                {
                    Debug.Log($"[SaveManager] Slot {i}: Mode={s.gameMode} | Scene={s.currentSceneName} | LS={s.lightShards} | Purified={s.purifiedAreasCount} | NPCs={s.rescuedNPCsCount} | Time={s.lastWriteLocal:HH:mm:ss}");
                }
            }
            Debug.Log($"[SaveManager] MostRecentValidSlot = {GetMostRecentValidSlot()}");
        }

        [ContextMenu("Debug: Test Save & Reload Slot 2 (Encrypted)")]
        private void DebugTestSlot2RoundTrip()
        {
            CreateNewSave(2, "Campaign", "LVL03_EyeOfTheTempest");
            currentData.lightShardsCount = 77;
            worldState.RegisterCannonUnlocked("CANNON_LVL03_BossPrep");
            SaveGame(2);

            GameSaveData reloaded = LoadGame(2);
            bool ok = reloaded != null && reloaded.lightShardsCount == 77 && worldState.IsCannonUnlocked("CANNON_LVL03_BossPrep");
            Debug.Log($"[SaveManager] Test Slot 2 RoundTrip: {(ok ? "PASS" : "FAIL")} | Path: {GetSlotFilePath(2)}");
        }

        [ContextMenu("Debug: Delete All 3 Save Slots")]
        private void DebugDeleteAllSlots()
        {
            for (int i = 1; i <= 3; i++) DeleteSlot(i);
        }
    }
}
