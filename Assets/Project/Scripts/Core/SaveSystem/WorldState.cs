using System.Collections.Generic;

namespace CradleOfLight.Core.SaveSystem
{
    /// <summary>
    /// Quản lý trạng thái thế giới lúc chạy game (RAM) bằng HashSet để tra cứu O(1).
    /// </summary>
    public class WorldState
    {
        private readonly HashSet<string> openedGates = new HashSet<string>();
        private readonly HashSet<string> unlockedCannons = new HashSet<string>();
        private readonly HashSet<string> purifiedAreas = new HashSet<string>();
        private readonly HashSet<string> exploredRoomIDs = new HashSet<string>();

        public IReadOnlyCollection<string> OpenedGates => openedGates;
        public IReadOnlyCollection<string> UnlockedCannons => unlockedCannons;
        public IReadOnlyCollection<string> PurifiedAreas => purifiedAreas;
        public IReadOnlyCollection<string> ExploredRoomIDs => exploredRoomIDs;

        public void RegisterGateOpened(string gateID)
        {
            if (!string.IsNullOrEmpty(gateID)) openedGates.Add(gateID);
        }

        public bool IsGateOpened(string gateID) => !string.IsNullOrEmpty(gateID) && openedGates.Contains(gateID);

        public void RegisterCannonUnlocked(string cannonID)
        {
            if (!string.IsNullOrEmpty(cannonID)) unlockedCannons.Add(cannonID);
        }

        public bool IsCannonUnlocked(string cannonID) => !string.IsNullOrEmpty(cannonID) && unlockedCannons.Contains(cannonID);

        public void RegisterAreaPurified(string areaID)
        {
            if (!string.IsNullOrEmpty(areaID)) purifiedAreas.Add(areaID);
        }

        public bool IsAreaPurified(string areaID) => !string.IsNullOrEmpty(areaID) && purifiedAreas.Contains(areaID);

        public void RegisterRoomExplored(string roomID)
        {
            if (!string.IsNullOrEmpty(roomID)) exploredRoomIDs.Add(roomID);
        }

        public bool IsRoomExplored(string roomID) => !string.IsNullOrEmpty(roomID) && exploredRoomIDs.Contains(roomID);

        public void LoadFromSaveData(GameSaveData data)
        {
            openedGates.Clear();
            unlockedCannons.Clear();
            purifiedAreas.Clear();
            exploredRoomIDs.Clear();

            if (data == null) return;

            foreach (var id in data.openedGateIDs) openedGates.Add(id);
            foreach (var id in data.unlockedCannonIDs) unlockedCannons.Add(id);
            foreach (var id in data.purifiedAreaIDs) purifiedAreas.Add(id);
            foreach (var id in data.exploredRoomIDs) exploredRoomIDs.Add(id);
        }

        public void WriteToSaveData(GameSaveData data)
        {
            if (data == null) return;

            data.openedGateIDs = new List<string>(openedGates);
            data.unlockedCannonIDs = new List<string>(unlockedCannons);
            data.purifiedAreaIDs = new List<string>(purifiedAreas);
            data.exploredRoomIDs = new List<string>(exploredRoomIDs);
        }
    }
}