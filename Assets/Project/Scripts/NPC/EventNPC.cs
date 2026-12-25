using UnityEngine;
using CradleOfLight.Core.SaveSystem;

namespace CradleOfLight.NPC
{
    /// <summary>
    /// Event NPC (e.g. NPC_Tut_Room4 in Room 4 of LVL-01).
    /// Animator Parameter: Int "AnimState" (0 = Trapped, 1 = Happy Bounce, 2 = Base Idle).
    /// </summary>
    public class EventNPC : NPCBase
    {
        private static readonly int AnimStateHash = Animator.StringToHash("AnimState");

        [Header("Animation & Mode")]
        [SerializeField] private Animator npcAnimator;
        [Tooltip("False: placed inside a ShadowCage in LVL-01 (Trapped -> Happy). True: placed in Main Base (visible only if rescued, plays Idle).")]
        [SerializeField] private bool isBaseResident = false;

        [Header("Outline Highlight")]
        [SerializeField] private Material defaultMaterial;
        [SerializeField] private Material outlineMaterial;

        private void Reset()
        {
            npcID = "NPC_Tut_Room4";
            npcDisplayName = "Lost Traveler";
            isCoreFunctionalNPC = false;
        }

        protected override void Start()
        {
            if (npcAnimator == null) npcAnimator = GetComponentInChildren<Animator>();
            if (defaultMaterial == null && npcRenderer != null) defaultMaterial = npcRenderer.sharedMaterial;

            base.Start();

            if (isBaseResident)
            {
                // In Main Base: appear only if the player has already rescued this NPC
                bool rescued = state == NPCState.Rescued;
                gameObject.SetActive(rescued);
                if (rescued) SetAnimState(2); // Base Idle
                return;
            }

            // In level (LVL-01): Trapped -> 0, already rescued -> 1 (Happy)
            SetAnimState(state == NPCState.Rescued ? 1 : 0);
        }

        public override void OnRescued()
        {
            base.OnRescued();
            SetAnimState(1); // Switch immediately to happy bounce animation!
        }

        public override void Highlight(bool highlightState)
        {
            bool show = highlightState && state == NPCState.Rescued;
            if (promptIndicator != null) promptIndicator.SetActive(show);

            if (npcRenderer != null)
            {
                if (outlineMaterial != null && defaultMaterial != null)
                {
                    npcRenderer.sharedMaterial = show ? outlineMaterial : defaultMaterial;
                }
                else
                {
                    npcRenderer.color = show ? new Color(1f, 1f, 0.85f) : Color.white;
                }
            }
        }

        [ContextMenu("Test: Mark As Missed (Left Room Without Rescuing)")]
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

            Debug.Log($"[EventNPC] Missed event NPC: {npcID} -> Missed!");
            gameObject.SetActive(false);
        }

        private void SetAnimState(int animState)
        {
            if (npcAnimator != null && npcAnimator.isActiveAndEnabled)
            {
                npcAnimator.SetInteger(AnimStateHash, animState);
            }
        }
    }
}