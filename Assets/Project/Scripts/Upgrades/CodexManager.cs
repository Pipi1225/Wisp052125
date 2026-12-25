using System;
using System.Collections.Generic;
using UnityEngine;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.UI;

namespace CradleOfLight.Upgrades
{
    /// <summary>
    /// Manages the Memory Fragment collection (Codex), syncing two-way with SaveManager.CurrentData.collectedMemoryFragmentIDs.
    /// </summary>
    public class CodexManager : MonoBehaviour
    {
        public static CodexManager Instance { get; private set; }

        [Header("All Memory Fragments (Assign Fragment_01, Fragment_02... here)")]
        [SerializeField] private List<MemoryFragmentSO> allFragments = new List<MemoryFragmentSO>();

        private readonly HashSet<int> unlockedIDs = new HashSet<int>();

        public IReadOnlyList<MemoryFragmentSO> AllFragments => allFragments;
        public IReadOnlyCollection<int> UnlockedIDs => unlockedIDs;

        public static event Action<MemoryFragmentSO> OnFragmentUnlocked;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            SyncFromSaveData();
        }

        public void SyncFromSaveData()
        {
            unlockedIDs.Clear();
            if (SaveManager.Instance == null || SaveManager.Instance.CurrentData == null) return;

            var saved = SaveManager.Instance.CurrentData.collectedMemoryFragmentIDs;
            if (saved == null) return;

            for (int i = 0; i < saved.Count; i++)
            {
                unlockedIDs.Add(saved[i]);
            }
        }

        public MemoryFragmentSO FindFragmentByID(int id)
        {
            for (int i = 0; i < allFragments.Count; i++)
            {
                if (allFragments[i] != null && allFragments[i].fragmentID == id)
                {
                    return allFragments[i];
                }
            }
            return null;
        }

        public bool IsUnlocked(int id) => unlockedIDs.Contains(id);

        public void UnlockFragment(int id, bool showNotification = true)
        {
            if (id <= 0) return;

            bool isNew = unlockedIDs.Add(id);
            if (!isNew) return;

            if (SaveManager.Instance != null && SaveManager.Instance.CurrentData != null)
            {
                var list = SaveManager.Instance.CurrentData.collectedMemoryFragmentIDs;
                if (!list.Contains(id))
                {
                    list.Add(id);
                }
                SaveManager.Instance.TriggerAutosave();
            }

            MemoryFragmentSO frag = FindFragmentByID(id);
            OnFragmentUnlocked?.Invoke(frag);

            if (showNotification)
            {
                string label = frag != null ? $"Codex Unlocked: {frag.title}" : $"Memory Fragment #{id:00} Unlocked";
                DialogueUI.Instance?.ShowNotification(label, 3.0f);
            }
        }

        public List<MemoryFragmentSO> GetUnlockedList()
        {
            SyncFromSaveData();
            List<MemoryFragmentSO> result = new List<MemoryFragmentSO>();
            for (int i = 0; i < allFragments.Count; i++)
            {
                if (allFragments[i] != null && unlockedIDs.Contains(allFragments[i].fragmentID))
                {
                    result.Add(allFragments[i]);
                }
            }
            return result;
        }
    }
}