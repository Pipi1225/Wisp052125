using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Serialization;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Environment.Interfaces;
using CradleOfLight.UI;

namespace CradleOfLight.Environment.Interactables
{
    /// <summary>
    /// Checkpoint Altar (GDD 4.7 & 5.6): passing through restores 100% HP/Mana + Autosave.
    /// When stuck > 90s, switches to golden crystal allowing [F] to read a hint.
    /// Supports standard Unity Animator (Int "AltarState": 0=Inactive, 1=ActiveBlue, 2=HintGold)
    /// for both the surrounding stone (stoneAnimator) and the center spinning crystal (crystalAnimator).
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class CheckpointAltar : MonoBehaviour, IInteractable
    {
        private static readonly int AltarStateHash = Animator.StringToHash("AltarState");

        [Header("Checkpoint Identity")]
        [SerializeField] private string checkpointID = "CP_LVL01_Room1";
        [SerializeField] private Transform respawnPoint;

        [Header("Hint Tier 3 (>90s)")]
        [SerializeField] private bool isHintActive = false;
        [TextArea(2, 4)]
        [SerializeField] private string hintText = "Light changes direction when it strikes an ancient crystal face...";

        [Header("Animation (Standard Unity Animator - Int 'AltarState': 0/1/2)")]
        [SerializeField] private Animator stoneAnimator;
        [SerializeField] private Animator crystalAnimator;

        [Header("Visuals & Lighting")]
        [FormerlySerializedAs("flameRenderer")]
        [SerializeField] private SpriteRenderer crystalRenderer;
        [SerializeField] private Light2D altarLight;
        [SerializeField] private Color inactiveColor = new Color(0.3f, 0.35f, 0.45f);
        [SerializeField] private Color activeBlueColor = new Color(0.25f, 0.9f, 1.0f);
        [SerializeField] private Color hintGoldColor = new Color(1.0f, 0.85f, 0.25f);
        [SerializeField] private GameObject promptIndicator;

        private bool isActivated = false;
        private float lastSaveTimestamp = -10f;

        /// <summary>PlayerStats subscribes to this event to invoke RestoreFullStats().</summary>
        public static event Action<GameObject, Vector3> OnCheckpointReached;

        public string InteractionPrompt => isHintActive ? "Read Hint" : string.Empty;
        public float HoldDuration => 0f;
        public bool IsHintActive => isHintActive;
        public Vector3 RespawnPosition => respawnPoint != null ? respawnPoint.position : transform.position;

        private void Awake()
        {
            GetComponent<Collider2D>().isTrigger = true;
            if (respawnPoint == null) respawnPoint = transform;
            if (promptIndicator != null) promptIndicator.SetActive(false);

            if (crystalAnimator == null && crystalRenderer != null)
            {
                crystalAnimator = crystalRenderer.GetComponent<Animator>();
            }

            UpdateVisuals();
        }

        private void Update()
        {
            if (isHintActive && altarLight != null)
            {
                altarLight.intensity = 1.2f + Mathf.Sin(Time.unscaledTime * 5f) * 0.4f;
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!other.CompareTag("Player")) return;

            isActivated = true;
            UpdateVisuals();

            OnCheckpointReached?.Invoke(other.gameObject, RespawnPosition);

            // Prevent Autosave spam if the player passes back and forth within 2 seconds
            if (Time.unscaledTime - lastSaveTimestamp >= 2.0f)
            {
                lastSaveTimestamp = Time.unscaledTime;
                if (SaveManager.Instance != null)
                {
                    SaveManager.Instance.CurrentData.lastCheckpointPosition = RespawnPosition;
                    SaveManager.Instance.CurrentData.currentHealth = 3;
                    SaveManager.Instance.TriggerAutosave();
                }
            }

            Debug.Log($"[CheckpointAltar] Activated Checkpoint: {checkpointID} at {RespawnPosition}");
        }

        [ContextMenu("Test: Activate Hint Mode (Stuck > 90s)")]
        public void ActivateHintMode()
        {
            isHintActive = true;
            UpdateVisuals();
            Debug.Log($"[CheckpointAltar] {checkpointID} activated Tier 3 golden hint flame!");
        }

        public void ClearHintMode()
        {
            isHintActive = false;
            Highlight(false);
            UpdateVisuals();
        }

        [ContextMenu("Test: Interact [F] (Read Hint)")]
        public void Interact()
        {
            if (!isHintActive) return;

            if (DialogueUI.Instance != null)
            {
                DialogueUI.Instance.ShowDialogue("Altar Inscription", hintText);
            }
            else
            {
                Debug.Log($"[Checkpoint Hint] {hintText}");
            }
        }

        public void Highlight(bool state)
        {
            bool show = state && isHintActive;
            if (promptIndicator != null) promptIndicator.SetActive(show);
        }

        private void UpdateVisuals()
        {
            int stateIndex = isHintActive ? 2 : (isActivated ? 1 : 0);

            if (stoneAnimator != null)
            {
                stoneAnimator.SetInteger(AltarStateHash, stateIndex);
            }

            if (crystalAnimator != null)
            {
                crystalAnimator.SetInteger(AltarStateHash, stateIndex);
                if (crystalRenderer != null) crystalRenderer.color = Color.white;
            }
            else if (crystalRenderer != null)
            {
                Color fallbackColor = isHintActive ? hintGoldColor : (isActivated ? activeBlueColor : inactiveColor);
                crystalRenderer.color = fallbackColor;
            }

            Color lightColor = isHintActive ? hintGoldColor : (isActivated ? activeBlueColor : inactiveColor);
            if (altarLight != null)
            {
                altarLight.color = lightColor;
                altarLight.intensity = isHintActive ? 1.4f : (isActivated ? 1.0f : 0.25f);
            }
        }
    }
}
