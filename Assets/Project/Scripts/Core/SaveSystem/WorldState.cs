using System.Collections.Generic;

namespace CradleOfLight.Core.SaveSystem
{
    /// <summary>
    /// Manages runtime world state in memory (RAM) using HashSets for O(1) lookups.
    /// </summary>
    public class WorldState
    {
        private readonly HashSet<string> openedGates = new HashSet<string>();
        private readonly HashSet<string> unlockedCannons = new HashSet<string>();
        private readonly HashSet<string> purifiedAreas = new HashSet<string>();
        private readonly HashSet<string> exploredRoomIDs = new HashSet<string>();
        private readonly HashSet<string> defeatedEnemies = new HashSet<string>();
        private readonly HashSet<string> collectedPickups = new HashSet<string>();
        private readonly HashSet<string> exploredMapCells = new HashSet<string>();

        public IReadOnlyCollection<string> OpenedGates => openedGates;
        public IReadOnlyCollection<string> UnlockedCannons => unlockedCannons;
        public IReadOnlyCollection<string> PurifiedAreas => purifiedAreas;
        public IReadOnlyCollection<string> ExploredRoomIDs => exploredRoomIDs;
        public IReadOnlyCollection<string> DefeatedEnemies => defeatedEnemies;
        public IReadOnlyCollection<string> CollectedPickups => collectedPickups;
        public IReadOnlyCollection<string> ExploredMapCells => exploredMapCells;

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

        public void RegisterEnemyDefeated(string enemyID)
        {
            if (!string.IsNullOrEmpty(enemyID)) defeatedEnemies.Add(enemyID);
        }

        public bool IsEnemyDefeated(string enemyID) => !string.IsNullOrEmpty(enemyID) && defeatedEnemies.Contains(enemyID);

        public void RegisterPickupCollected(string pickupID)
        {
            if (!string.IsNullOrEmpty(pickupID)) collectedPickups.Add(pickupID);
        }

        public bool IsPickupCollected(string pickupID) => !string.IsNullOrEmpty(pickupID) && collectedPickups.Contains(pickupID);

        public bool RegisterMapCellExplored(int gx, int gy)
        {
            return exploredMapCells.Add($"{gx},{gy}");
        }

        public bool IsMapCellExplored(int gx, int gy) => exploredMapCells.Contains($"{gx},{gy}");

        public void LoadFromSaveData(GameSaveData data)
        {
            openedGates.Clear();
            unlockedCannons.Clear();
            purifiedAreas.Clear();
            exploredRoomIDs.Clear();
            defeatedEnemies.Clear();
            collectedPickups.Clear();
            exploredMapCells.Clear();

            if (data == null) return;

            if (data.openedGateIDs != null) foreach (var id in data.openedGateIDs) openedGates.Add(id);
            if (data.unlockedCannonIDs != null) foreach (var id in data.unlockedCannonIDs) unlockedCannons.Add(id);
            if (data.purifiedAreaIDs != null) foreach (var id in data.purifiedAreaIDs) purifiedAreas.Add(id);
            if (data.exploredRoomIDs != null) foreach (var id in data.exploredRoomIDs) exploredRoomIDs.Add(id);
            if (data.defeatedEnemyIDs != null) foreach (var id in data.defeatedEnemyIDs) defeatedEnemies.Add(id);
            if (data.collectedPickupIDs != null) foreach (var id in data.collectedPickupIDs) collectedPickups.Add(id);
            if (data.exploredMapCells != null) foreach (var cell in data.exploredMapCells) exploredMapCells.Add(cell);
        }

        public void WriteToSaveData(GameSaveData data)
        {
            if (data == null) return;

            data.openedGateIDs = new List<string>(openedGates);
            data.unlockedCannonIDs = new List<string>(unlockedCannons);
            data.purifiedAreaIDs = new List<string>(purifiedAreas);
            data.exploredRoomIDs = new List<string>(exploredRoomIDs);
            data.defeatedEnemyIDs = new List<string>(defeatedEnemies);
            data.collectedPickupIDs = new List<string>(collectedPickups);
            data.exploredMapCells = new List<string>(exploredMapCells);
        }
    }
}