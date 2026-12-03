using UnityEngine;
using CradleOfLight.Core.SaveSystem;

namespace CradleOfLight.NPC
{
    /// <summary>
    /// NPC Sự kiện (VD: NPC_Tut_Room4 ở Phòng 4 LVL-01).
    /// Nếu người chơi rời phòng mà chưa giải cứu -> RoomController gọi MarkAsMissed().
    /// </summary>
    public class EventNPC : NPCBase
    {
        private void Reset()
        {
            npcID = "NPC_Tut_Room4";
            npcDisplayName = "Lữ Khách Lạc Lối";
            isCoreFunctionalNPC = false;
        }

        [ContextMenu("Test: Mark As Missed (Rời phòng chưa cứu)")]
        public void MarkAsMissed()
        {
            if (isCoreFunctionalNPC || state != NPCState.Trapped) return;

            state = NPCState.Missed;

            if (SaveManager.Instance != null)
            {
                var data = SaveManager.Instance.CurrentData;
                if (!data.missedNPCIDs.Contains(npcID))
                {
                    data.missedNPCIDs.Add(npcID);
                }
            }

            Debug.Log($"[EventNPC] Đã bỏ lỡ NPC sự kiện: {npcID} -> Missed!");
            gameObject.SetActive(false);
        }
    }
}
