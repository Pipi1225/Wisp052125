using UnityEngine;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.UI;
using CradleOfLight.Upgrades;

namespace CradleOfLight.NPC
{
    /// <summary>
    /// NPC Thợ rèn ánh sáng Boran (NPC Chức năng cốt lõi — không bao giờ bị đánh dấu Missed).
    /// Animator Boran (Int "AnimState"):
    ///   0 = Trapped (Ngồi bó gối), 1 = Rescued (Mừng rỡ), 2 = Idle (Mở shop nhìn màn hình), 3 = Hammering (Gõ búa).
    /// Animator Lò Rèn độc lập (Bool "IsLit"):
    ///   false = Anim_Furnace_Off (Lò nguội), true = Anim_Furnace_Lit (Lò cháy).
    /// </summary>
    public class BoranNPC : NPCBase
    {
        private static readonly int AnimStateHash = Animator.StringToHash("AnimState");
        private static readonly int IsLitHash = Animator.StringToHash("IsLit");

        [Header("Boran Forge Configuration")]
        [Tooltip("True nếu đặt tại Lò rèn Main Base (AREA-03); False nếu là Boran đang bị giam trong ShadowCage ở LVL-02.")]
        [SerializeField] private bool isForgeStation = true;

        [Tooltip("Bật tạm True cho bản Báo cáo 16/12 để mở sẵn Lò rèn test 8 nâng cấp. Sau 16/12 tắt về False!")]
        [SerializeField] private bool demoUnlockForge = true;

        [SerializeField] private Transform forgeLocation;

        [Header("Linked Forge Station (Trong Scene Main Base — để trống nếu ở LVL-02)")]
        [SerializeField] private Animator furnaceAnimator;
        [SerializeField] private GameObject forgeLightVisual;

        [Header("Boran Animation & Outline Highlight")]
        [SerializeField] private Animator boranAnimator;
        [SerializeField] private Material defaultMaterial;
        [SerializeField] private Material outlineMaterial;

        private int lastAppliedAnimState = -1;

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

        private void Awake()
        {
            if (boranAnimator == null) boranAnimator = GetComponentInChildren<Animator>();
            if (boranAnimator != null && npcRenderer != null)
            {
                npcRenderer.color = Color.white;
            }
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

            // Nếu đây là bản thể bị nhốt trong lồng ở LVL-02 nhưng đã cứu ở lần chơi trước -> ẩn khỏi lồng
            if (!isForgeStation && state == NPCState.Rescued)
            {
                gameObject.SetActive(false);
                return;
            }

            UpdateForgeVisuals();
            UpdateAnimationState(force: true);
        }

        private void Update()
        {
            if (isForgeStation && IsBoranRescued)
            {
                UpdateAnimationState(force: false);
            }
        }

        public override void OnRescued()
        {
            base.OnRescued();
            UpdateForgeVisuals();
            UpdateAnimationState(force: true);

            if (!isForgeStation && forgeLocation != null)
            {
                transform.position = forgeLocation.position;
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
            UpdateAnimationState(force: true);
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
                    npcRenderer.color = Color.white;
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
            if (furnaceAnimator != null) furnaceAnimator.SetBool(IsLitHash, lit);
            if (forgeLightVisual != null) forgeLightVisual.SetActive(lit);
            if (npcRenderer != null) npcRenderer.enabled = lit;
        }

        private void UpdateAnimationState(bool force)
        {
            if (boranAnimator == null) return;

            int targetState;
            if (isForgeStation)
            {
                bool shopOpen = ForgeShopUI.Instance != null && ForgeShopUI.Instance.IsOpen;
                targetState = shopOpen ? 2 : 3; // 2 = Idle nhìn màn hình khi mở shop, 3 = Hammering gõ búa
            }
            else
            {
                targetState = (state == NPCState.Rescued) ? 1 : 0; // 0 = Trapped, 1 = Rescued mừng rỡ
            }

            if (force || targetState != lastAppliedAnimState)
            {
                lastAppliedAnimState = targetState;
                boranAnimator.SetInteger(AnimStateHash, targetState);
            }
        }
    }
}