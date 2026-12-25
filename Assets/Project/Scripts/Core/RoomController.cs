using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using CradleOfLight.Core.Audio;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Environment.Interactables;
using CradleOfLight.Environment.Interfaces;
using CradleOfLight.Environment.Puzzles;
using CradleOfLight.NPC;

namespace CradleOfLight.Core
{
    /// <summary>
    /// Manages each room: Fog of War (exploredRoomIDs), 3-tier hints (30s / 60s or 3 misses / 90s),
    /// marking EventNPCs as Missed when leaving the room, and awarding 5 LS upon room purification.
    /// Implements IActivatable so it can be linked directly to targetBehaviours of LightPressurePad / EnergyPylon.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class RoomController : MonoBehaviour, IActivatable
    {
        [Header("Room Identity")]
        [SerializeField] private string roomID = "LVL01_Room1";
        [SerializeField] private bool isCleared = false;
        [SerializeField] private int clearRewardShards = 5;

        [Header("Hint Thresholds (GDD 5.6)")]
        [SerializeField] private float tier1HintTime = 30f;
        [SerializeField] private float tier2HintTime = 60f;
        [SerializeField] private int tier2MissedShotsThreshold = 3;
        [SerializeField] private float tier3HintTime = 90f;

        [Header("Linked Room Objects")]
        [SerializeField] private EnergyPylon[] roomPylons;
        [SerializeField] private CheckpointAltar[] roomCheckpoints;
        [SerializeField] private List<EventNPC> roomEventNPCs = new List<EventNPC>();

        [Header("Room Purification Visuals")]
        [SerializeField] private Light2D roomAmbientLight;
        [SerializeField] private float clearedLightIntensity = 0.85f;
        [SerializeField] private GameObject darkMistOverlay;
        [SerializeField] private ParticleSystem purifyRoomVFX;

        [Header("Room BGM Override (Optional - e.g. Boss Arena)")]
        [SerializeField] private SoundData roomBGM;
        [Tooltip("Optional BGM played after this room is cleared or when re-entering after purification.")]
        [SerializeField] private SoundData clearedRoomBGM;
        [Tooltip("Optional purified Area ID (e.g. 'AREA_Wind'). If already purified in Save, plays clearedRoomBGM instead of roomBGM.")]
        [SerializeField] private string purifiedCheckAreaID = "";
        [SerializeField] private float bgmFadeDuration = 1.5f;
        [SerializeField] private bool restoreDefaultBgmOnExit = true;

        private bool isPlayerInside = false;
        private float stuckTimer = 0f;
        private int missedShotCount = 0;
        private int currentHintTier = 0;

        public string RoomID => roomID;
        public bool IsCleared => isCleared;
        public int CurrentHintTier => currentHintTier;

        /// <summary>PlayerCombat subscribes to change the aiming laser to teal at Hint Tier 2.</summary>
        public static event Action<RoomController, bool> OnHintTier2Changed;

        /// <summary>PlayerStats subscribes to award 5 Light Shards when the room is cleared.</summary>
        public static event Action<int> OnRoomClearedShardReward;

        private void Awake()
        {
            GetComponent<BoxCollider2D>().isTrigger = true;
        }

        private void Update()
        {
            if (!isPlayerInside || isCleared) return;

            stuckTimer += Time.deltaTime;
            EvaluateHintTier();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.CompareTag("Player")) OnPlayerEnterRoom();
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (other.CompareTag("Player")) OnPlayerExitRoom();
        }

        public void OnPlayerEnterRoom()
        {
            isPlayerInside = true;

            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.WorldState.RegisterRoomExplored(roomID);
            }

            TriggerRoomEnterBGM();

            Debug.Log($"[RoomController] Entered room: {roomID}");
        }

        public void OnPlayerExitRoom()
        {
            isPlayerInside = false;

            if (currentHintTier >= 2)
            {
                OnHintTier2Changed?.Invoke(this, false);
            }

            if (restoreDefaultBgmOnExit && roomBGM != null && AudioManager.Instance != null && AudioManager.Instance.DefaultBGM != null)
            {
                AudioManager.Instance.PlayBGM(AudioManager.Instance.DefaultBGM, bgmFadeDuration);
            }

            // EventNPC rule (GDD 3.1 / QA-QST-01): leaving room without rescuing -> Missed
            foreach (var npc in roomEventNPCs)
            {
                if (npc != null && npc.State == NPCState.Trapped)
                {
                    npc.MarkAsMissed();
                }
            }

            Debug.Log($"[RoomController] Exited room: {roomID}");
        }

        private void TriggerRoomEnterBGM()
        {
            if (AudioManager.Instance == null) return;

            bool areaAlreadyPurified = !string.IsNullOrEmpty(purifiedCheckAreaID) &&
                                       SaveManager.Instance != null &&
                                       SaveManager.Instance.WorldState != null &&
                                       SaveManager.Instance.WorldState.IsAreaPurified(purifiedCheckAreaID);

            if (isCleared || areaAlreadyPurified)
            {
                if (clearedRoomBGM != null)
                {
                    AudioManager.Instance.PlayBGM(clearedRoomBGM, bgmFadeDuration);
                }
            }
            else if (roomBGM != null)
            {
                AudioManager.Instance.PlayBGM(roomBGM, bgmFadeDuration);
            }
        }

        [ContextMenu("Test: Register Missed Shot (+1)")]
        public void RegisterMissedShot()
        {
            if (isCleared) return;
            missedShotCount++;
            EvaluateHintTier();
        }

        public void EvaluateHintTier()
        {
            if (isCleared) return;

            // Tier 1 (30s): Pulse EnergyPylon highlight
            if (currentHintTier < 1 && stuckTimer >= tier1HintTime)
            {
                currentHintTier = 1;
                if (roomPylons != null)
                {
                    foreach (var pylon in roomPylons)
                    {
                        if (pylon != null) pylon.SetHintHighlight(true);
                    }
                }
                Debug.Log($"[RoomController] {roomID} -> Hint Tier 1 (30s): Pulsing EnergyPylons.");
            }

            // Tier 2 (60s or 3 missed shots): Enable teal aiming laser
            if (currentHintTier < 2 && (stuckTimer >= tier2HintTime || missedShotCount >= tier2MissedShotsThreshold))
            {
                currentHintTier = 2;
                OnHintTier2Changed?.Invoke(this, true);
                Debug.Log($"[RoomController] {roomID} -> Hint Tier 2 (60s / {missedShotCount} missed shots): Teal laser enabled.");
            }

            // Tier 3 (90s): Enable golden hint flame on CheckpointAltar
            if (currentHintTier < 3 && stuckTimer >= tier3HintTime)
            {
                currentHintTier = 3;
                if (roomCheckpoints != null)
                {
                    foreach (var cp in roomCheckpoints)
                    {
                        if (cp != null) cp.ActivateHintMode();
                    }
                }
                Debug.Log($"[RoomController] {roomID} -> Hint Tier 3 (90s): Checkpoint golden hint flame enabled.");
            }
        }

        public void Activate()
        {
            ClearRoom();
        }

        public void Deactivate()
        {
            // Once purified, a room does not revert to darkness
        }

        [ContextMenu("Test: Clear Room (+5 LS & Purify)")]
        public void ClearRoom()
        {
            if (isCleared) return;
            isCleared = true;

            // Clear all active hint indicators
            if (roomPylons != null)
            {
                foreach (var pylon in roomPylons) pylon?.SetHintHighlight(false);
            }
            if (roomCheckpoints != null)
            {
                foreach (var cp in roomCheckpoints) cp?.ClearHintMode();
            }
            OnHintTier2Changed?.Invoke(this, false);

            // Brighten room ambient light and dispel dark mist
            if (roomAmbientLight != null) roomAmbientLight.intensity = clearedLightIntensity;
            if (darkMistOverlay != null) darkMistOverlay.SetActive(false);
            if (purifyRoomVFX != null) purifyRoomVFX.Play();

            if (clearedRoomBGM != null && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayBGM(clearedRoomBGM, 2.0f);
            }

            // Award 5 Light Shards
            if (clearRewardShards > 0)
            {
                if (SaveManager.Instance != null)
                {
                    SaveManager.Instance.CurrentData.lightShardsCount = Mathf.Min(
                        999,
                        SaveManager.Instance.CurrentData.lightShardsCount + clearRewardShards
                    );
                }
                OnRoomClearedShardReward?.Invoke(clearRewardShards);
            }

            Debug.Log($"[RoomController] Purified room {roomID} successfully! (+{clearRewardShards} LS)");
        }
    }
}
