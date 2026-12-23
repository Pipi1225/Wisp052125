using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using CradleOfLight.Core;
using CradleOfLight.Core.Audio;
using CradleOfLight.Player;

namespace CradleOfLight.UI
{
    /// <summary>
    /// Shared dialogue box and notification banner used across the game (NPCs, Checkpoint Hints, LoreStele, TravelCannon).
    /// Automatically locks player controls while dialogue is open and prevents accidental skip on the opening frame.
    /// </summary>
    public class DialogueUI : MonoBehaviour
    {
        public static DialogueUI Instance { get; private set; }

        [Header("Dialogue Panel")]
        [SerializeField] private GameObject dialogueBox;
        [SerializeField] private TextMeshProUGUI speakerNameText;
        [SerializeField] private TextMeshProUGUI dialogueBodyText;
        [SerializeField] private TextMeshProUGUI continueHintText;
        [SerializeField] private float charsPerSecond = 45f;

        [Header("Toast / Notification Banner (e.g. 'Locked for now')")]
        [SerializeField] private GameObject notificationPanel;
        [SerializeField] private TextMeshProUGUI notificationText;

        private string[] currentLines;
        private int currentLineIndex = 0;
        private bool isShowingDialogue = false;
        private bool isTyping = false;
        private int openedFrame = -1;
        private bool lockedPlayerControl = false;
        private PlayerController cachedPlayer;
        private Action onDialogueClosed;
        private Coroutine typeRoutine;
        private Coroutine notifyRoutine;

        public bool IsShowingDialogue => isShowingDialogue;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (dialogueBox != null) dialogueBox.SetActive(false);
            if (notificationPanel != null) notificationPanel.SetActive(false);
            if (continueHintText != null) continueHintText.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!isShowingDialogue) return;

            // Ignore advance input while paused or on the exact frame the dialogue opened
            if (Time.frameCount == openedFrame) return;
            if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.Paused) return;

            if (continueHintText != null && continueHintText.gameObject.activeSelf)
            {
                float alpha = 0.45f + 0.55f * ((Mathf.Sin(Time.unscaledTime * 5f) + 1f) * 0.5f);
                Color c = continueHintText.color;
                c.a = alpha;
                continueHintText.color = c;
            }

            bool advancePressed =
                (Keyboard.current != null && (Keyboard.current.fKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame)) ||
                (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);

            if (advancePressed)
            {
                AdvanceDialogue();
            }
        }

        public void ShowDialogue(string speakerName, string text, Action onClosed = null)
        {
            ShowDialogueSequence(speakerName, new[] { text }, onClosed);
        }

        public void ShowDialogueSequence(string speakerName, string[] lines, Action onClosed = null)
        {
            if (lines == null || lines.Length == 0) return;

            currentLines = lines;
            currentLineIndex = 0;
            onDialogueClosed = onClosed;
            isShowingDialogue = true;
            openedFrame = Time.frameCount;

            LockPlayerIfNeeded();

            if (dialogueBox != null) dialogueBox.SetActive(true);
            if (speakerNameText != null) speakerNameText.text = speakerName;

            StartTypingLine(currentLines[0]);
        }

        public void AdvanceDialogue()
        {
            if (!isShowingDialogue) return;

            AudioManager.Instance?.PlayUIClick();

            if (isTyping)
            {
                if (typeRoutine != null) StopCoroutine(typeRoutine);
                if (dialogueBodyText != null) dialogueBodyText.text = currentLines[currentLineIndex];
                isTyping = false;
                UpdateContinueHint(true);
                return;
            }

            currentLineIndex++;
            if (currentLineIndex < currentLines.Length)
            {
                StartTypingLine(currentLines[currentLineIndex]);
            }
            else
            {
                CloseDialogue();
            }
        }

        public void CloseDialogue()
        {
            if (typeRoutine != null) StopCoroutine(typeRoutine);
            isTyping = false;
            isShowingDialogue = false;

            if (dialogueBox != null) dialogueBox.SetActive(false);
            UpdateContinueHint(false);

            UnlockPlayerIfLocked();

            var callback = onDialogueClosed;
            onDialogueClosed = null;
            callback?.Invoke();
        }

        public void ShowNotification(string message, float duration = 2.5f)
        {
            if (notificationPanel == null || notificationText == null)
            {
                Debug.Log($"[Notification] {message}");
                return;
            }

            if (notifyRoutine != null) StopCoroutine(notifyRoutine);
            notifyRoutine = StartCoroutine(NotificationRoutine(message, duration));
        }

        private void StartTypingLine(string line)
        {
            if (typeRoutine != null) StopCoroutine(typeRoutine);
            UpdateContinueHint(false);
            typeRoutine = StartCoroutine(TypeLineRoutine(line));
        }

        private IEnumerator TypeLineRoutine(string line)
        {
            isTyping = true;
            if (dialogueBodyText != null) dialogueBodyText.text = string.Empty;

            float charInterval = 1f / Mathf.Max(1f, charsPerSecond);
            for (int i = 0; i < line.Length; i++)
            {
                if (dialogueBodyText != null) dialogueBodyText.text += line[i];
                yield return new WaitForSecondsRealtime(charInterval);
            }

            isTyping = false;
            UpdateContinueHint(true);
        }

        private void UpdateContinueHint(bool visible)
        {
            if (continueHintText == null) return;
            continueHintText.gameObject.SetActive(visible);
            if (visible)
            {
                bool isLastLine = currentLines != null && currentLineIndex >= currentLines.Length - 1;
                continueHintText.text = isLastLine ? "Press [F] / Space to close" : "Press [F] / Space to continue v";
            }
        }

        private void LockPlayerIfNeeded()
        {
            if (cachedPlayer == null) cachedPlayer = FindAnyObjectByType<PlayerController>();
            if (cachedPlayer != null && cachedPlayer.IsControlEnabled)
            {
                cachedPlayer.SetControlEnabled(false);
                lockedPlayerControl = true;
            }
        }

        private void UnlockPlayerIfLocked()
        {
            if (!lockedPlayerControl) return;
            lockedPlayerControl = false;

            if (cachedPlayer == null) cachedPlayer = FindAnyObjectByType<PlayerController>();
            if (cachedPlayer != null)
            {
                cachedPlayer.SetControlEnabled(true);
            }
        }

        private IEnumerator NotificationRoutine(string message, float duration)
        {
            notificationText.text = message;
            notificationPanel.SetActive(true);
            yield return new WaitForSecondsRealtime(duration);
            notificationPanel.SetActive(false);
        }

        [ContextMenu("Test: Show Sample Dialogue")]
        private void TestSampleDialogue() => ShowDialogueSequence("Blacksmith Boran", new[]
        {
            "Hello Little Wisp! It is wonderful to see light returning to these caverns.",
            "Try holding Left Mouse Button to enter Bullet Time and bounce your shot off mirrors!"
        });

        [ContextMenu("Test: Show Locked Cannon Notification")]
        private void TestLockedNotification() => ShowNotification("Not unlocked yet");
    }
}