using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CradleOfLight.UI
{
    /// <summary>
    /// Khung thoại & Thông báo dùng chung toàn game (NPC, Checkpoint Hint, LoreStele, TravelCannon).
    /// </summary>
    public class DialogueUI : MonoBehaviour
    {
        public static DialogueUI Instance { get; private set; }

        [Header("Dialogue Panel")]
        [SerializeField] private GameObject dialogueBox;
        [SerializeField] private TextMeshProUGUI speakerNameText;
        [SerializeField] private TextMeshProUGUI dialogueBodyText;
        [SerializeField] private float charsPerSecond = 45f;

        [Header("Toast / Notification Banner (VD: 'Tạm chưa mở khóa')")]
        [SerializeField] private GameObject notificationPanel;
        [SerializeField] private TextMeshProUGUI notificationText;

        private string[] currentLines;
        private int currentLineIndex = 0;
        private bool isShowingDialogue = false;
        private bool isTyping = false;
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
        }

        private void Update()
        {
            if (!isShowingDialogue) return;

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

            if (dialogueBox != null) dialogueBox.SetActive(true);
            if (speakerNameText != null) speakerNameText.text = speakerName;

            StartTypingLine(currentLines[0]);
        }

        public void AdvanceDialogue()
        {
            if (!isShowingDialogue) return;

            if (isTyping)
            {
                if (typeRoutine != null) StopCoroutine(typeRoutine);
                if (dialogueBodyText != null) dialogueBodyText.text = currentLines[currentLineIndex];
                isTyping = false;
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
        }

        private IEnumerator NotificationRoutine(string message, float duration)
        {
            notificationText.text = message;
            notificationPanel.SetActive(true);
            yield return new WaitForSecondsRealtime(duration);
            notificationPanel.SetActive(false);
        }

        [ContextMenu("Test: Show Sample Dialogue")]
        private void TestSampleDialogue() => ShowDialogue("Boran", "Chào Tinh linh nhỏ! Hãy thử ngắm bắn vào gương để mở cửa.");

        [ContextMenu("Test: Show Locked Cannon Notification")]
        private void TestLockedNotification() => ShowNotification("Tạm chưa mở khóa");
    }
}
