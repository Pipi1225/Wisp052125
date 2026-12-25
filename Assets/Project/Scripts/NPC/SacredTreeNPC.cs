using UnityEngine;
using UnityEngine.Rendering.Universal;
using CradleOfLight.Core.Audio;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Player;
using CradleOfLight.UI;

namespace CradleOfLight.NPC
{
    /// <summary>
    /// Sacred Tree of Light (World Tree) at the center of the Main Base (AREA-02):
    /// - First conversation: introduces the world and bestows a blessing permanently unlocking Launch (Ability_Launch).
    /// - Standard Unity Animator (Bool "IsRestored"):
    ///     false = Anim_SacredTree_Start (Start - sparse foliage, faint glow)
    ///     true  = Anim_SacredTree_Restored (After Wind Region - lush branches, radiant glow)
    /// </summary>
    public class SacredTreeNPC : NPCBase
    {
        private static readonly int IsRestoredHash = Animator.StringToHash("IsRestored");

        [Header("Sacred Tree Animation & Glow")]
        [SerializeField] private Animator treeAnimator;
        [SerializeField] private Light2D treeLight;
        [SerializeField] private float startLightIntensity = 0.65f;
        [SerializeField] private float startLightRadius = 5.5f;
        [SerializeField] private float restoredLightIntensity = 1.45f;
        [SerializeField] private float restoredLightRadius = 9.5f;

        [Header("Outline Highlight")]
        [SerializeField] private Material defaultMaterial;
        [SerializeField] private Material outlineMaterial;

        [Header("First-Talk Blessing (Unlock Launch)")]
        [SerializeField] private string blessingAbilityID = PlayerAbilities.AbilityLaunch;
        [SerializeField] private string blessingNotification = "Ability Unlocked: LAUNCH (Right-Click)!";
        [SerializeField] private float notificationDuration = 4.0f;
        [SerializeField] private SoundData blessingSFX;
        [SerializeField] private ParticleSystem blessingVFX;

        [Header("Dialogue Lines")]
        [TextArea(2, 4)]
        [SerializeField] private string[] firstTalkBlessingLines = new[]
        {
            "Welcome back, Wisp of Light. This is the Cradle of Light - the sanctuary that once nourished the entire realm.",
            "Deep chasms and fierce gales lie ahead. Take my last remaining embers of radiance as a small gift to aid your journey...",
            "From now on, while standing on solid ground, press RIGHT-CLICK to Launch yourself straight toward your cursor!",
            "Head right to test your strength at Windward Rest and visit Boran's Forge."
        };

        [TextArea(2, 4)]
        [SerializeField] private string[] afterBlessingLines = new[]
        {
            "Remember: stand firmly on solid ground, then press RIGHT-CLICK to Launch across high ledges.",
            "Boran's Forge lies down the corridor to the right - bring Light Shards there to forge upgrades before entering the Wind Region."
        };

        [TextArea(2, 4)]
        [SerializeField] private string[] restoredLines = new[]
        {
            "The pure winds have returned! Thanks to your efforts, the canopy of the Sacred Tree shines brightly once more.",
            "Continue your journey and bring the light back to the remaining lands!"
        };

        [Header("Prosperity Thresholds")]
        [Tooltip("Tutorial boss area ID ignored so beating LVL-01 does not prematurely revive the Sacred Tree.")]
        [SerializeField] private string ignoredTutorialAreaID = "AREA_Tutorial";
        [SerializeField] private int radiantDawnRequiredAreas = 1;
        [SerializeField] private int radiantDawnRequiredNPCs = 2;

        public override string InteractionPrompt => $"Listen ({npcDisplayName})";

        private void Reset()
        {
            npcID = "NPC_SacredTree";
            npcDisplayName = "Sacred Tree of Light";
            isCoreFunctionalNPC = true;
            state = NPCState.Rescued;
        }

        private void Awake()
        {
            if (treeAnimator == null) treeAnimator = GetComponentInChildren<Animator>();
            if (npcRenderer == null) npcRenderer = GetComponentInChildren<SpriteRenderer>();
            if (treeLight == null) treeLight = GetComponentInChildren<Light2D>();
            if (npcRenderer != null) npcRenderer.color = Color.white;
        }

        protected override void Start()
        {
            isCoreFunctionalNPC = true;
            state = NPCState.Rescued; // Sacred Tree is always ready to interact at the Hub
            if (defaultMaterial == null && npcRenderer != null) defaultMaterial = npcRenderer.sharedMaterial;

            base.Start();
            state = NPCState.Rescued;
            EvaluateProsperity();
        }

        /// <summary>
        /// Evaluates prosperity tier based on purified areas and rescued NPCs:
        /// returns "Desolate", "Restored", or "RadiantDawn".
        /// </summary>
        public string EvaluateProsperity()
        {
            int purifiedMajorAreas = 0;
            int rescuedCount = 0;

            if (SaveManager.Instance != null)
            {
                if (SaveManager.Instance.WorldState != null)
                {
                    foreach (string id in SaveManager.Instance.WorldState.PurifiedAreas)
                    {
                        if (!string.IsNullOrEmpty(id) &&
                            !string.Equals(id, ignoredTutorialAreaID, System.StringComparison.OrdinalIgnoreCase))
                        {
                            purifiedMajorAreas++;
                        }
                    }
                }
                else if (SaveManager.Instance.CurrentData != null && SaveManager.Instance.CurrentData.purifiedAreaIDs != null)
                {
                    foreach (string id in SaveManager.Instance.CurrentData.purifiedAreaIDs)
                    {
                        if (!string.IsNullOrEmpty(id) &&
                            !string.Equals(id, ignoredTutorialAreaID, System.StringComparison.OrdinalIgnoreCase))
                        {
                            purifiedMajorAreas++;
                        }
                    }
                }

                if (SaveManager.Instance.CurrentData != null && SaveManager.Instance.CurrentData.rescuedNPCIDs != null)
                {
                    rescuedCount = SaveManager.Instance.CurrentData.rescuedNPCIDs.Count;
                }
            }

            bool isRestored = purifiedMajorAreas >= 1;
            ApplyTreeStageVisuals(isRestored);

            if (purifiedMajorAreas >= radiantDawnRequiredAreas && rescuedCount >= radiantDawnRequiredNPCs)
            {
                return "RadiantDawn";
            }

            return isRestored ? "Restored" : "Desolate";
        }

        private void ApplyTreeStageVisuals(bool isRestored)
        {
            if (treeAnimator != null)
            {
                treeAnimator.SetBool(IsRestoredHash, isRestored);
            }

            if (treeLight != null)
            {
                treeLight.intensity = isRestored ? restoredLightIntensity : startLightIntensity;
                treeLight.pointLightOuterRadius = isRestored ? restoredLightRadius : startLightRadius;
            }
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

            Debug.Log($"[SacredTreeNPC] Sacred Tree bestowed blessing unlocking ability: {blessingAbilityID}");
        }

        public override void Highlight(bool highlightState)
        {
            if (promptIndicator != null) promptIndicator.SetActive(highlightState);

            if (npcRenderer != null)
            {
                if (outlineMaterial != null && defaultMaterial != null)
                {
                    npcRenderer.sharedMaterial = highlightState ? outlineMaterial : defaultMaterial;
                    npcRenderer.color = Color.white;
                }
                else
                {
                    npcRenderer.color = highlightState ? new Color(1f, 0.96f, 0.8f) : Color.white;
                }
            }
        }

        [ContextMenu("Debug: Preview Start")]
        private void DebugPreviewStart() => ApplyTreeStageVisuals(false);

        [ContextMenu("Debug: Preview Restored (Post Wind Region)")]
        private void DebugPreviewRestored() => ApplyTreeStageVisuals(true);
    }
}