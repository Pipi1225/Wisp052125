using System;
using UnityEngine;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Environment.Interfaces;
using CradleOfLight.UI;

namespace CradleOfLight.NPC
{
    /// <summary>
    /// Polymorphic base class for all NPCs (Boran, SacredTree, EventNPC, etc.).
    /// ShadowCage invokes the virtual OnRescued() without needing to know the concrete subclass.
    /// </summary>
    public abstract class NPCBase : MonoBehaviour, IInteractable
    {
        [Header("NPC Identity")]
        [SerializeField] protected string npcID = "NPC_Default";
        [SerializeField] protected string npcDisplayName = "Citizen of Light";
        [SerializeField] protected NPCState state = NPCState.Trapped;
        [SerializeField] protected bool isCoreFunctionalNPC = false;

        [Header("Dialogue")]
        [TextArea(2, 4)]
        [SerializeField] protected string rescuedLine = "Thank you, Light Wisp! See you again soon.";
        [TextArea(2, 4)]
        [SerializeField] protected string[] idleDialogueLines;

        [Header("Visuals")]
        [SerializeField] protected SpriteRenderer npcRenderer;
        [SerializeField] protected GameObject promptIndicator;
        [SerializeField] protected ParticleSystem rescueVFX;

        public string NpcID => npcID;
        public NPCState State => state;
        public bool IsCoreFunctionalNPC => isCoreFunctionalNPC;

        public virtual string InteractionPrompt => state == NPCState.Rescued ? $"Talk ({npcDisplayName})" : string.Empty;
        public virtual float HoldDuration => 0f;

        public event Action<NPCBase> OnNPCRescued;

        protected virtual void Start()
        {
            if (promptIndicator != null) promptIndicator.SetActive(false);
            SyncStateFromSave();
        }

        protected virtual void SyncStateFromSave()
        {
            if (SaveManager.Instance == null) return;
            var data = SaveManager.Instance.CurrentData;

            if (data.rescuedNPCIDs.Contains(npcID))
            {
                state = NPCState.Rescued;
            }
            else if (!isCoreFunctionalNPC && data.missedNPCIDs.Contains(npcID))
            {
                state = NPCState.Missed;
                gameObject.SetActive(false);
            }
        }

        public virtual void OnRescued()
        {
            if (state == NPCState.Rescued) return;

            state = NPCState.Rescued;

            if (SaveManager.Instance != null)
            {
                var data = SaveManager.Instance.CurrentData;
                if (!data.rescuedNPCIDs.Contains(npcID)) data.rescuedNPCIDs.Add(npcID);
                data.missedNPCIDs.Remove(npcID);
                SaveManager.Instance.TriggerAutosave();
            }

            if (rescueVFX != null) rescueVFX.Play();

            if (DialogueUI.Instance != null && !string.IsNullOrEmpty(rescuedLine))
            {
                DialogueUI.Instance.ShowDialogue(npcDisplayName, rescuedLine);
            }

            OnNPCRescued?.Invoke(this);
            Debug.Log($"[NPCBase] Rescued NPC: {npcID} ({npcDisplayName})");
        }

        public virtual void Interact()
        {
            if (state != NPCState.Rescued) return;

            if (DialogueUI.Instance != null && idleDialogueLines != null && idleDialogueLines.Length > 0)
            {
                DialogueUI.Instance.ShowDialogueSequence(npcDisplayName, idleDialogueLines);
            }
        }

        public virtual void Highlight(bool highlightState)
        {
            bool show = highlightState && state == NPCState.Rescued;
            if (promptIndicator != null) promptIndicator.SetActive(show);
            if (npcRenderer != null)
            {
                npcRenderer.color = show ? new Color(1f, 1f, 0.85f) : Color.white;
            }
        }
    }
}
