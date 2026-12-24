using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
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

        // Runtime inline pixel-art keycap bar replacing plain text "[F] / Space"
        private GameObject continueKeycapRow;
        private CanvasGroup continueKeycapGroup;
        private Image interactBadgeBg;
        private TextMeshProUGUI interactBadgeText;
        private Image jumpBadgeBg;
        private TextMeshProUGUI jumpBadgeText;
        private TextMeshProUGUI continueSuffixText;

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

        private void OnEnable()
        {
            KeyRebindManager.OnBindingsChanged += RefreshContinueKeycapBadges;
        }

        private void OnDisable()
        {
            KeyRebindManager.OnBindingsChanged -= RefreshContinueKeycapBadges;
        }

        private void Update()
        {
            if (!isShowingDialogue) return;

            // Ignore advance input while paused, rebinding, or on the exact frame the dialogue opened
            if (Time.frameCount == openedFrame) return;
            if (KeyRebindUI.IsOpen) return;
            if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.Paused) return;

            float pulseAlpha = 0.45f + 0.55f * ((Mathf.Sin(Time.unscaledTime * 5f) + 1f) * 0.5f);
            if (continueKeycapGroup != null && continueKeycapRow != null && continueKeycapRow.activeSelf)
            {
                continueKeycapGroup.alpha = pulseAlpha;
            }
            else if (continueHintText != null && continueHintText.gameObject.activeSelf)
            {
                Color c = continueHintText.color;
                c.a = pulseAlpha;
                continueHintText.color = c;
            }

            bool reboundAdvance =
                KeyRebindManager.Instance != null &&
                (KeyRebindManager.Instance.WasActionPressedThisFrame("Interact", 0) ||
                 KeyRebindManager.Instance.WasActionPressedThisFrame("Jump", 0));

            bool defaultAdvance =
                (Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame)) ||
                (KeyRebindManager.Instance == null && Keyboard.current != null && (Keyboard.current.fKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame)) ||
                (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);

            if (reboundAdvance || defaultAdvance)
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

            EnsureContinueKeycapRow();

            if (continueKeycapRow != null)
            {
                continueHintText.gameObject.SetActive(false);
                continueKeycapRow.SetActive(visible);
                if (visible)
                {
                    RefreshContinueKeycapBadges();
                    bool isLastLine = currentLines != null && currentLineIndex >= currentLines.Length - 1;
                    if (continueSuffixText != null)
                    {
                        continueSuffixText.text = isLastLine ? "to close" : "to continue v";
                    }
                }
                return;
            }

            continueHintText.gameObject.SetActive(visible);
            if (visible)
            {
                string interactKey = KeyRebindManager.GetShortKeyLabelStatic("Interact", 0);
                string jumpKey = KeyRebindManager.GetShortKeyLabelStatic("Jump", 0);
                bool isLastLine = currentLines != null && currentLineIndex >= currentLines.Length - 1;
                continueHintText.text = isLastLine
                    ? $"Press [{interactKey}] / [{jumpKey}] to close"
                    : $"Press [{interactKey}] / [{jumpKey}] to continue v";
            }
        }

        private void EnsureContinueKeycapRow()
        {
            if (continueKeycapRow != null || continueHintText == null) return;

            Transform parent = continueHintText.transform.parent;
            if (parent == null) return;

            TMP_FontAsset font = continueHintText.font;
            Color textColor = new Color(continueHintText.color.r, continueHintText.color.g, continueHintText.color.b, 1f);
            float fontSize = Mathf.Clamp(continueHintText.fontSize, 14f, 22f);

            continueKeycapRow = new GameObject("ContinueKeycapRow", typeof(RectTransform), typeof(CanvasGroup), typeof(HorizontalLayoutGroup));
            continueKeycapRow.transform.SetParent(parent, false);

            // Mirror continueHintText's exact anchor/position inside the DialogueBox
            RectTransform srcRt = continueHintText.rectTransform;
            RectTransform dstRt = continueKeycapRow.GetComponent<RectTransform>();
            dstRt.anchorMin = srcRt.anchorMin;
            dstRt.anchorMax = srcRt.anchorMax;
            dstRt.pivot = srcRt.pivot;
            dstRt.anchoredPosition = srcRt.anchoredPosition;
            dstRt.sizeDelta = new Vector2(Mathf.Max(srcRt.sizeDelta.x, 450f), Mathf.Max(srcRt.sizeDelta.y, 34f));

            continueKeycapGroup = continueKeycapRow.GetComponent<CanvasGroup>();

            HorizontalLayoutGroup hlg = continueKeycapRow.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 7f;
            hlg.childAlignment = TextAnchor.MiddleRight;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            CreateInlineHintText("PrefixText", continueKeycapRow.transform, "Press", font, fontSize, textColor, 62f);
            CreateInlineKeycap("InteractKeycap", continueKeycapRow.transform, font, out interactBadgeBg, out interactBadgeText);
            CreateInlineHintText("SlashText", continueKeycapRow.transform, "/", font, fontSize, textColor, 14f);
            CreateInlineKeycap("JumpKeycap", continueKeycapRow.transform, font, out jumpBadgeBg, out jumpBadgeText);
            continueSuffixText = CreateInlineHintText("SuffixText", continueKeycapRow.transform, "to continue v", font, fontSize, textColor, 150f);
            continueSuffixText.alignment = TextAlignmentOptions.MidlineLeft;

            RefreshContinueKeycapBadges();
            continueKeycapRow.SetActive(false);
        }

        private void RefreshContinueKeycapBadges()
        {
            if (continueKeycapRow == null) return;

            ApplyBadgeVisual(interactBadgeBg, interactBadgeText, "Interact", 0);
            ApplyBadgeVisual(jumpBadgeBg, jumpBadgeText, "Jump", 0);
        }

        private static void ApplyBadgeVisual(Image bg, TextMeshProUGUI lbl, string actionName, int bindingIndex)
        {
            if (bg == null || lbl == null) return;

            const float badgeHeight = 28f;
            Sprite realKeySprite = KeyRebindManager.GetKeySpriteStatic(actionName, bindingIndex);

            if (realKeySprite != null)
            {
                bg.sprite = realKeySprite;
                bg.type = Image.Type.Simple;
                bg.preserveAspect = true;
                bg.color = Color.white;
                lbl.gameObject.SetActive(false);

                float width = KeyRebindManager.ComputeProportionalWidth(realKeySprite, badgeHeight, 28f, 96f);
                bg.rectTransform.sizeDelta = new Vector2(width, badgeHeight);
            }
            else
            {
                string keyText = KeyRebindManager.GetShortKeyLabelStatic(actionName, bindingIndex);
                bg.sprite = KeyRebindManager.GetFallbackBlankKeycapSpriteStatic();
                bg.type = Image.Type.Sliced;
                bg.preserveAspect = false;
                bg.color = Color.white;
                lbl.text = keyText;
                lbl.gameObject.SetActive(true);

                float width = keyText.Length <= 1 ? 28f : Mathf.Clamp(18f + keyText.Length * 10f, 28f, 84f);
                bg.rectTransform.sizeDelta = new Vector2(width, badgeHeight);
            }
        }

        private static TextMeshProUGUI CreateInlineHintText(
            string name,
            Transform parent,
            string text,
            TMP_FontAsset font,
            float size,
            Color color,
            float width)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);
            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(width, 28f);

            TextMeshProUGUI tmp = obj.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.MidlineRight;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void CreateInlineKeycap(
            string name,
            Transform parent,
            TMP_FontAsset font,
            out Image bgImg,
            out TextMeshProUGUI keyLbl)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(30f, 28f);

            bgImg = obj.GetComponent<Image>();
            bgImg.raycastTarget = false;

            GameObject lblObj = new GameObject("KeyLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblObj.transform.SetParent(obj.transform, false);
            RectTransform lrt = lblObj.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(3f, 5f);
            lrt.offsetMax = new Vector2(-3f, -1f);

            keyLbl = lblObj.GetComponent<TextMeshProUGUI>();
            if (font != null) keyLbl.font = font;
            keyLbl.fontStyle = FontStyles.Bold;
            keyLbl.color = new Color(1f, 0.96f, 0.84f, 1f);
            keyLbl.alignment = TextAlignmentOptions.Center;
            keyLbl.enableAutoSizing = true;
            keyLbl.fontSizeMin = 10f;
            keyLbl.fontSizeMax = 15f;
            keyLbl.raycastTarget = false;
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