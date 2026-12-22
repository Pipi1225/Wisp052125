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
    /// Manages the Metroidvania Travel Cannon fast-travel network across the world map.
    /// Attached alongside GameManager.prefab (DontDestroyOnLoad).
    /// </summary>
    public class CannonNetworkManager : MonoBehaviour
    {
        public static CannonNetworkManager Instance { get; private set; }

        [Header("All Cannon Stations (Assign all CannonStationSO assets here)")]
        [SerializeField] private List<CannonStationSO> allStations = new List<CannonStationSO>();

        [Header("Runtime Travel State")]
        [SerializeField] private string pendingArrivalCannonID = "";

        private readonly HashSet<string> fallbackUnlockedIDs = new HashSet<string>();
        private bool isTraveling = false;

        public IReadOnlyList<CannonStationSO> AllStations => allStations;
        public string PendingArrivalCannonID => pendingArrivalCannonID;
        public bool IsTraveling => isTraveling;

        /// <summary>Invoked when a Travel Cannon is unlocked so TravelCannon instances in the scene update their state.</summary>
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
        /// Ensures a Cannon station is registered in allStations (even when GameManager persists from another scene).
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
        /// Unlocks a Travel Cannon by ID.
        /// Base Rule (schema_design 2.1.3): Unlocking any external cannon automatically unlocks the Hub Base cannon (isHubBaseCannon == true).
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
                        Debug.Log($"[CannonNetworkManager] Base Rule -> Auto-unlocked Hub Base cannon: {station.cannonID}");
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
                Debug.Log($"[CannonNetworkManager] Unlocked Travel Cannon station: {cannonID}");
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

        /// <summary>Returns all unlocked stations except the current station (excludeID).</summary>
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

        /// <summary>Orchestrates the full Travel Cannon flight sequence from origin to destination.</summary>
        public void StartCannonTravel(TravelCannon origin, CannonStationSO dest)
        {
            if (isTraveling || origin == null || dest == null) return;
            StartCoroutine(CannonTravelRoutine(origin, dest));
        }

        private IEnumerator CannonTravelRoutine(TravelCannon origin, CannonStationSO dest)
        {
            bool sameScene = string.Equals(dest.sceneName, SceneManager.GetActiveScene().name, StringComparison.OrdinalIgnoreCase);

            // If traveling to another scene that is not in Build Settings -> show a friendly notification instead of crashing
            if (!sameScene && !Application.CanStreamedLevelBeLoaded(dest.sceneName))
            {
                Debug.LogWarning($"[CannonNetworkManager] Scene '{dest.sceneName}' is not registered in Build Settings!");
                DialogueUI.Instance?.ShowNotification($"Area '{dest.displayName}' is not ready yet.");

                PlayerController p = FindAnyObjectByType<PlayerController>();
                if (p != null) p.SetControlEnabled(true);
                yield break;
            }

            isTraveling = true;
            pendingArrivalCannonID = dest.cannonID;

            GameManager.Instance?.ChangeState(GameState.Cutscene);

            // Phase 1: Rotate barrel -> Pull Wisp in -> Charge -> Launch skyward
            yield return origin.PlayLaunchSequence(dest);

            if (sameScene)
            {
                // Fly directly to the target cannon within the same scene (handy for testing in a single scene)
                yield return ExecutePendingLandingInCurrentScene();
            }
            else
            {
                // Save target scene in SaveData then load destination scene (HandleSceneLoaded handles landing)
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
            // Wait 1 frame so all TravelCannons and Player in the newly loaded scene finish Awake()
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
                Debug.LogWarning($"[CannonNetworkManager] Could not find target cannon '{arrivalID}' or Player in the new scene!");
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