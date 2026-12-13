using UnityEngine;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.UI;
using CradleOfLight.Upgrades;

namespace CradleOfLight.NPC
{
    /// <summary>
    /// NPC Thợ rèn ánh sáng Boran (NPC Chức năng cốt lõi — không bao giờ bị đánh dấu Missed).
    /// Dùng được cho cả 2 vị trí:
    /// 1) isForgeStation = true (tại Main Base / AREA-03): bấm [F] mở ForgeShopUI.
    /// 2) isForgeStation = false (trong ShadowCage tại LVL-02): giải cứu xong về AREA-03 mở Lò rèn vĩnh viễn.
    /// </summary>
    public class BoranNPC : NPCBase
    {
        [Header("Boran Forge Configuration")]
        [Tooltip("True nếu đặt tại Lò rèn Main Base (AREA-03); False nếu là Boran đang bị giam trong ShadowCage ở LVL-02.")]
        [SerializeField] private bool isForgeStation = true;

        [Tooltip("Bật tạm True cho bản Báo cáo 16/12 để mở sẵn Lò rèn test 8 nâng cấp. Sau 16/12 tắt về False!")]
        [SerializeField] private bool demoUnlockForge = true;

        [SerializeField] private Transform forgeLocation;
        [SerializeField] private GameObject forgeActiveVisuals;
        [SerializeField] private GameObject forgeColdVisuals;

        [Header("Outline Highlight")]
        [SerializeField] private Material defaultMaterial;
        [SerializeField] private Material outlineMaterial;

        public bool IsBoranRescued =>
            demoUnlockForge ||
            state == NPCState.Rescued ||
            (SaveManager.Instance != null &&
             SaveManager.Instance.CurrentData != null &&
             SaveManager.Instance.CurrentData.rescuedNPCIDs.Contains(npcID));

        public override string InteractionPrompt
        {
            get
            {
                if (isForgeStation)
                {
                    return IsBoranRescued ? "Mở Lò Rèn Boran" : "Kiểm tra Lò Rèn";
                }
                return base.InteractionPrompt;
            }
        }

        private void Reset()
        {
            npcID = "NPC_Boran";
            npcDisplayName = "Boran — Thợ Rèn Ánh Sáng";
            isCoreFunctionalNPC = true;
            state = NPCState.Trapped;
            rescuedLine = "Cảm ơn Tinh linh! Ta sẽ về ngay Trạm Nghỉ Đầu Gió thắp lại Lò Rèn Ánh Sáng cho ngươi!";
        }

        protected override void Start()
        {
            isCoreFunctionalNPC = true;
            if (string.IsNullOrEmpty(npcID)) npcID = "NPC_Boran";
            if (defaultMaterial == null && npcRenderer != null) defaultMaterial = npcRenderer.sharedMaterial;

            base.Start();

            if (isForgeStation && demoUnlockForge)
            {
                state = NPCState.Rescued;
            }

            // Nếu đây là bản thể bị nhốt trong lồng ở LVL-02 nhưng đã cứu trước đó -> ẩn khỏi lồng
            if (!isForgeStation && state == NPCState.Rescued)
            {
                gameObject.SetActive(false);
                return;
            }

            UpdateForgeVisuals();
        }

        public override void OnRescued()
        {
            base.OnRescued();
            UpdateForgeVisuals();

            if (!isForgeStation && forgeLocation != null)
            {
                transform.position = forgeLocation.position;
            }
            else if (!isForgeStation)
            {
                // Ẩn bản thể ở LVL-02 sau khi giải cứu; khi về AREA-03 Boran sẽ xuất hiện bên Lò rèn
                gameObject.SetActive(false);
            }
        }

        public override void Interact()
        {
            if (isForgeStation)
            {
                OpenForgeMenu();
                return;
            }

            base.Interact();
        }

        /// <summary>Mở giao diện Lò rèn Boran (hiển thị đủ 8 nâng cấp nếu đã cứu/demoUnlock, hoặc tooltip khóa nếu chưa cứu).</summary>
        public void OpenForgeMenu()
        {
            if (ForgeShopUI.Instance == null)
            {
                Debug.LogWarning("[BoranNPC] Không tìm thấy ForgeShopUI trong Scene! Hãy đặt Prefab ForgeShopCanvas vào Scene.", this);
                return;
            }

            UpgradeManager mgr = UpgradeManager.Instance != null
                ? UpgradeManager.Instance
                : FindAnyObjectByType<UpgradeManager>();

            ForgeShopUI.Instance.OpenShop(mgr, IsBoranRescued);
        }

        public override void Highlight(bool highlightState)
        {
            bool canHighlight = highlightState && (isForgeStation || state == NPCState.Rescued);
            if (promptIndicator != null) promptIndicator.SetActive(canHighlight);

            if (npcRenderer != null)
            {
                if (outlineMaterial != null && defaultMaterial != null)
                {
                    npcRenderer.sharedMaterial = canHighlight ? outlineMaterial : defaultMaterial;
                }
                else
                {
                    npcRenderer.color = canHighlight ? new Color(1f, 1f, 0.85f) : Color.white;
                }
            }
        }

        private void UpdateForgeVisuals()
        {
            if (!isForgeStation) return;

            bool lit = IsBoranRescued;
            if (forgeActiveVisuals != null) forgeActiveVisuals.SetActive(lit);
            if (forgeColdVisuals != null) forgeColdVisuals.SetActive(!lit);
            if (npcRenderer != null) npcRenderer.enabled = lit;
        }
    }
}