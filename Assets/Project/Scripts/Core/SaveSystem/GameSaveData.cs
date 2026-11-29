using System;
using System.Collections.Generic;
using UnityEngine;

namespace CradleOfLight.Core.SaveSystem
{
    /// <summary>
    /// DTO tuần tự hóa JSON (chỉ dùng List và kiểu nguyên thủy để tương thích 100% UnityEngine.JsonUtility).
    /// </summary>
    [Serializable]
    public class GameSaveData
    {
        public int saveSlotIndex = 1;
        public string gameMode = "Campaign"; // "Campaign" hoặc "Survival"
        public bool usedAssistMode = false;
        public string currentSceneName = "LVL01_AwakeningHollow";
        public Vector3 lastCheckpointPosition = Vector3.zero;

        // Player Stats & Progression
        public int currentHealth = 3;
        public float currentMaxMana = 100f;
        public int lightShardsCount = 0;
        public List<string> purchasedUpgradeIDs = new List<string>();
        public List<string> unlockedAbilityIDs = new List<string>();

        // World Persistence (Mở rộng vô hạn theo ID)
        public List<string> openedGateIDs = new List<string>();
        public List<string> unlockedCannonIDs = new List<string>();
        public List<string> purifiedAreaIDs = new List<string>();
        public List<string> exploredRoomIDs = new List<string>();
        public List<string> rescuedNPCIDs = new List<string>();
        public List<string> missedNPCIDs = new List<string>();
        public List<int> collectedMemoryFragmentIDs = new List<int>();
    }
}