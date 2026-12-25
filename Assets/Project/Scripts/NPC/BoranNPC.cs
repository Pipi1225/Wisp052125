using UnityEngine;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.UI;
using CradleOfLight.Upgrades;

namespace CradleOfLight.NPC
{
    /// <summary>
    /// Lightsmith NPC Boran (Core Functional NPC - never marked as Missed).
    /// Boran Animator (Int "AnimState"):
    ///   0 = Trapped (Huddled), 1 = Rescued (Cheering), 2 = Idle (Shop open facing screen), 3 = Hammering.
    /// Standalone Furnace Animator (Bool "IsLit"):
    ///   false = Anim_Furnace_Off (Cold furnace), true = Anim_Furnace_Lit (Lit furnace).
    /// </summary>
    public class BoranNPC : NPCBase
    {
        private static readonly int AnimStateHash = Animator.StringToHash("AnimState");
        private static readonly int IsLitHash = Animator.StringToHash("IsLit");

        [Header("Boran Forge Configuration")]
        [Tooltip("True if placed at the Main Base Forge (AREA-03); False if this is Boran imprisoned inside a ShadowCage in LVL-02.")]
        [SerializeField] private bool isForgeStation = true;

        [Tooltip("Temporarily enable True for demo builds to unlock the Forge with all 8 upgrades. Set back to False for production!")]
        [SerializeField] private bool demoUnlockForge = false;

        [SerializeField] private Transform forgeLocation;

        [Header("Linked Forge Station (In Main Base Scene - leave empty in LVL-02)")]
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
                    return IsBoranRescued ? "Open Boran's Forge" : "Inspect Forge";
                }
                return base.InteractionPrompt;
            }
        }

        private void Reset()
        {
            npcID = "NPC_Boran";
            npcDisplayName = "Boran - Lightsmith";
            isCoreFunctionalNPC = true;
            state = NPCState.Trapped;
            rescuedLine = "Thank you, Light Wisp! I will return to Windward Rest right away and relight the Forge of Light for you!";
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

            // If this is the caged instance in LVL-02 and Boran was already rescued previously -> hide from the cage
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

        /// <summary>Opens Boran's Forge UI (shows all 8 upgrades if rescued/demoUnlock, or locked tooltip otherwise).</summary>
        public void OpenForgeMenu()
        {
            if (ForgeShopUI.Instance == null)
            {
                Debug.LogWarning("[BoranNPC] ForgeShopUI not found in Scene! Please place the ForgeShopCanvas Prefab into the Scene.", this);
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
                targetState = shopOpen ? 2 : 3; // 2 = Idle facing screen while shop is open, 3 = Hammering
            }
            else
            {
                targetState = (state == NPCState.Rescued) ? 1 : 0; // 0 = Trapped, 1 = Rescued cheering
            }

            if (force || targetState != lastAppliedAnimState)
            {
                lastAppliedAnimState = targetState;
                boranAnimator.SetInteger(AnimStateHash, targetState);
            }
        }
    }
}