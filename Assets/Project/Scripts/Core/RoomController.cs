using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Environment.Interactables;
using CradleOfLight.Environment.Interfaces;
using CradleOfLight.Environment.Puzzles;
using CradleOfLight.NPC;

namespace CradleOfLight.Core
{
    /// <summary>
    /// Quản lý từng phòng: Fog of War (exploredRoomIDs), Gợi ý 3 cấp (30s / 60s-3 trượt / 90s),
    /// xử lý EventNPC thành Missed khi rời phòng và thưởng 5 LS khi thanh tẩy phòng.
    /// Implement IActivatable để kéo thẳng vào targetBehaviours của LightPressurePad / EnergyPylon.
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

        private bool isPlayerInside = false;
        private float stuckTimer = 0f;
        private int missedShotCount = 0;
        private int currentHintTier = 0;

        public string RoomID => roomID;
        public bool IsCleared => isCleared;
        public int CurrentHintTier => currentHintTier;

        /// <summary>PlayerCombat đăng ký để đổi màu tia laser sang xanh ngọc ở Gợi ý Cấp 2.</summary>
        public static event Action<RoomController, bool> OnHintTier2Changed;

        /// <summary>PlayerStats đăng ký để cộng 5 Light Shards khi hoàn thành phòng.</summary>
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

            Debug.Log($"[RoomController] Vào phòng: {roomID}");
        }

        public void OnPlayerExitRoom()
        {
            isPlayerInside = false;

            if (currentHintTier >= 2)
            {
                OnHintTier2Changed?.Invoke(this, false);
            }

            // Luật EventNPC (GDD 3.1 / QA-QST-01): rời phòng chưa cứu -> Missed
            foreach (var npc in roomEventNPCs)
            {
                if (npc != null && npc.State == NPCState.Trapped)
                {
                    npc.MarkAsMissed();
                }
            }

            Debug.Log($"[RoomController] Rời phòng: {roomID}");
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

            // Cấp 1 (30s): Nhấp nháy EnergyPylon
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
                Debug.Log($"[RoomController] {roomID} -> Gợi ý Cấp 1 (30s): Nhấp nháy Pylon.");
            }

            // Cấp 2 (60s hoặc trượt 3 lần): Bật tia laser xanh ngọc
            if (currentHintTier < 2 && (stuckTimer >= tier2HintTime || missedShotCount >= tier2MissedShotsThreshold))
            {
                currentHintTier = 2;
                OnHintTier2Changed?.Invoke(this, true);
                Debug.Log($"[RoomController] {roomID} -> Gợi ý Cấp 2 (60s / trượt {missedShotCount} lần): Laser xanh ngọc.");
            }

            // Cấp 3 (90s): Bật lửa vàng gợi ý trên CheckpointAltar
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
                Debug.Log($"[RoomController] {roomID} -> Gợi ý Cấp 3 (90s): Bật lửa vàng Checkpoint.");
            }
        }

        public void Activate()
        {
            ClearRoom();
        }

        public void Deactivate()
        {
            // Phòng đã thanh tẩy không quay lại trạng thái tối
        }

        [ContextMenu("Test: Clear Room (+5 LS & Thanh tẩy)")]
        public void ClearRoom()
        {
            if (isCleared) return;
            isCleared = true;

            // Tắt toàn bộ gợi ý
            if (roomPylons != null)
            {
                foreach (var pylon in roomPylons) pylon?.SetHintHighlight(false);
            }
            if (roomCheckpoints != null)
            {
                foreach (var cp in roomCheckpoints) cp?.ClearHintMode();
            }
            OnHintTier2Changed?.Invoke(this, false);

            // Chuyển hóa ánh sáng & xua sương phòng
            if (roomAmbientLight != null) roomAmbientLight.intensity = clearedLightIntensity;
            if (darkMistOverlay != null) darkMistOverlay.SetActive(false);
            if (purifyRoomVFX != null) purifyRoomVFX.Play();

            // Thưởng 5 Light Shards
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

            Debug.Log($"[RoomController] Thanh tẩy phòng {roomID} thành công! (+{clearRewardShards} LS)");
        }
    }
}
