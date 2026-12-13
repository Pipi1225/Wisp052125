using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Player;
using CradleOfLight.UI;

namespace CradleOfLight.NPC
{
    /// <summary>
    /// Cổ Thụ Ánh Sáng tại trung tâm Hub (AREA-02):
    /// - Lần đầu trò chuyện: giới thiệu thế giới và ban phúc mở khóa vĩnh viễn kỹ năng Phóng Thân (Ability_Launch).
    /// - Các lần sau: hướng dẫn sang Trạm Nghỉ/Lò rèn Boran và đánh giá Phồn Vinh (Desolate / Restored / RadiantDawn).
    /// </summary>
    public class SacredTreeNPC : NPCBase
    {
        [Header("Sacred Tree Visual States")]
        [SerializeField] private GameObject witheredVisual;
        [SerializeField] private GameObject radiantVisual;
        [SerializeField] private Material defaultMaterial;
        [SerializeField] private Material outlineMaterial;

        [Header("First-Talk Blessing (Mở khóa Launch)")]
        [SerializeField] private string blessingAbilityID = PlayerAbilities.AbilityLaunch;
        [SerializeField] private string blessingNotification = "Đã mở khóa kỹ năng: PHÓNG THÂN (Chuột Phải)!";
        [SerializeField] private float notificationDuration = 4.0f;
        [SerializeField] private SoundData blessingSFX;
        [SerializeField] private ParticleSystem blessingVFX;

        [Header("Dialogue Lines")]
        [TextArea(2, 4)]
        [SerializeField] private string[] firstTalkBlessingLines = new[]
        {
            "Chào mừng ngươi trở về, Tinh Linh Ánh Sáng. Đây là Cội Nguồn Ánh Sáng — nơi từng nuôi dưỡng cả vương quốc.",
            "Con đường phía trước còn nhiều vực sâu và bão gió. Hãy nhận lấy chút tàn quang cuối cùng của ta như một món quà trợ giúp nhỏ...",
            "Từ giờ, khi đứng trên mặt đất, hãy nhấn CHUỘT PHẢI để Phóng Thân (Launch) thẳng về phía con trỏ chuột!",
            "Hãy đi sang bên phải thử sức qua Trạm Nghỉ Đầu Gió và ghé thăm Lò Rèn của Boran."
        };

        [TextArea(2, 4)]
        [SerializeField] private string[] afterBlessingLines = new[]
        {
            "Hãy nhớ: đứng vững trên mặt đất rồi nhấn CHUỘT PHẢI để Phóng Thân vượt qua các bục cao.",
            "Lò Rèn của Boran nằm ở phía bên phải hành lang — hãy mang Mảnh Sáng tới đó rèn thêm sức mạnh trước khi tiến vào Vùng Gió."
        };

        [TextArea(2, 4)]
        [SerializeField] private string[] restoredLines = new[]
        {
            "Ngọn gió tinh khiết đã quay trở lại! Tán lá cổ thụ đang dần bừng sáng nhờ công sức của ngươi.",
            "Hãy tiếp tục hành trình mang ánh sáng đến những vùng đất còn lại!"
        };

        [Header("Prosperity Thresholds")]
        [SerializeField] private int radiantDawnRequiredAreas = 1;
        [SerializeField] private int radiantDawnRequiredNPCs = 2;

        public override string InteractionPrompt => $"Lắng nghe ({npcDisplayName})";

        private void Reset()
        {
            npcID = "NPC_SacredTree";
            npcDisplayName = "Cổ Thụ Ánh Sáng";
            isCoreFunctionalNPC = true;
            state = NPCState.Rescued;
        }

        protected override void Start()
        {
            isCoreFunctionalNPC = true;
            state = NPCState.Rescued; // Cổ Thụ luôn sẵn sàng tương tác tại Hub
            if (defaultMaterial == null && npcRenderer != null) defaultMaterial = npcRenderer.sharedMaterial;

            base.Start();
            state = NPCState.Rescued;
            EvaluateProsperity();
        }

        /// <summary>
        /// Đánh giá mức độ Phồn Vinh dựa trên số vùng đã thanh tẩy và số NPC đã cứu:
        /// trả về "Desolate", "Restored", hoặc "RadiantDawn".
        /// </summary>
        public string EvaluateProsperity()
        {
            int purifiedCount = 0;
            int rescuedCount = 0;

            if (SaveManager.Instance != null && SaveManager.Instance.CurrentData != null)
            {
                purifiedCount = SaveManager.Instance.CurrentData.purifiedAreaIDs.Count;
                rescuedCount = SaveManager.Instance.CurrentData.rescuedNPCIDs.Count;
            }

            bool isRestored = purifiedCount >= 1;
            if (witheredVisual != null) witheredVisual.SetActive(!isRestored);
            if (radiantVisual != null) radiantVisual.SetActive(isRestored);

            if (purifiedCount >= radiantDawnRequiredAreas && rescuedCount >= radiantDawnRequiredNPCs)
            {
                return "RadiantDawn";
            }

            return isRestored ? "Restored" : "Desolate";
        }

        public override void Interact()
        {
            if (DialogueUI.Instance == null) return;

            PlayerAbilities abilities = FindAnyObjectByType<PlayerAbilities>();
            bool needsBlessing = !string.IsNullOrEmpty(blessingAbilityID) &&
                                 abilities != null &&
                                 !abilities.HasAbility(blessingAbilityID);

            if (needsBlessing)
            {
                DialogueUI.Instance.ShowDialogueSequence(npcDisplayName, firstTalkBlessingLines, () =>
                {
                    GrantBlessingAbility(abilities);
                });
                return;
            }

            string tier = EvaluateProsperity();
            string[] lines;
            if (tier != "Desolate" && restoredLines != null && restoredLines.Length > 0)
            {
                lines = restoredLines;
            }
            else if (idleDialogueLines != null && idleDialogueLines.Length > 0)
            {
                lines = idleDialogueLines;
            }
            else
            {
                lines = afterBlessingLines;
            }

            DialogueUI.Instance.ShowDialogueSequence(npcDisplayName, lines);
        }

        private void GrantBlessingAbility(PlayerAbilities abilities)
        {
            if (abilities == null || string.IsNullOrEmpty(blessingAbilityID)) return;
            if (abilities.HasAbility(blessingAbilityID)) return;

            abilities.UnlockAbility(blessingAbilityID);
            SaveManager.Instance?.TriggerAutosave();

            AudioManager.Instance?.PlaySFX(blessingSFX, transform.position);
            if (blessingVFX != null) blessingVFX.Play();

            if (DialogueUI.Instance != null && !string.IsNullOrEmpty(blessingNotification))
            {
                DialogueUI.Instance.ShowNotification(blessingNotification, notificationDuration);
            }

            Debug.Log($"[SacredTreeNPC] Cổ Thụ đã ban phúc mở khóa kỹ năng: {blessingAbilityID}");
        }

        public override void Highlight(bool highlightState)
        {
            if (promptIndicator != null) promptIndicator.SetActive(highlightState);

            if (npcRenderer != null)
            {
                if (outlineMaterial != null && defaultMaterial != null)
                {
                    npcRenderer.sharedMaterial = highlightState ? outlineMaterial : defaultMaterial;
                }
                else
                {
                    npcRenderer.color = highlightState ? new Color(1f, 0.96f, 0.8f) : Color.white;
                }
            }
        }
    }
}