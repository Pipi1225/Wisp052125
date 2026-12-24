using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using CradleOfLight.Core;
using CradleOfLight.Core.Audio;

namespace CradleOfLight.UI
{
    /// <summary>
    /// Interactive Key Bindings overlay usable from both MainMenu and PauseMenu.
    /// Supports both an artist-editable Prefab (Assets/Project/Prefabs/UI/KeyRebindCanvas.prefab)
    /// and an automatic runtime fallback if the prefab is not assigned.
    /// </summary>
    public class KeyRebindUI : MonoBehaviour
    {
        [Serializable]
        public struct RebindRowRefs
        {
            public Button rebindButton;
            public Image keycapImage;
            public TextMeshProUGUI keyLabel;
        }

        public static KeyRebindUI Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.isOpen;
        public static int LastClosedFrame { get; private set; } = -1;
        public static bool BlocksEscapeThisFrame => IsOpen || Time.frameCount == LastClosedFrame;

        private static readonly Color ColorBackdrop = new Color(0.03f, 0.05f, 0.10f, 0.86f);
        private static readonly Color ColorCardBg = new Color(0.067f, 0.094f, 0.153f, 0.98f);     // #111827
        private static readonly Color ColorRowBg = new Color(0.118f, 0.161f, 0.231f, 0.92f);      // #1E293B
        private static readonly Color ColorGoldAccent = new Color(1.000f, 0.820f, 0.400f, 1f);    // #FFD166
        private static readonly Color ColorCyanAccent = new Color(0.380f, 0.880f, 0.960f, 1f);
        private static readonly Color ColorTextLight = new Color(0.973f, 0.980f, 0.988f, 1f);     // #F8FAFC
        private static readonly Color ColorTextMuted = new Color(0.640f, 0.720f, 0.820f, 1f);
        private static readonly Color ColorBtnTeal = new Color(0.059f, 0.463f, 0.431f, 1f);       // #0F766E
        private static readonly Color ColorBtnDanger = new Color(0.560f, 0.145f, 0.145f, 1f);
        private static readonly Color ColorListening = new Color(0.950f, 0.680f, 0.160f, 1f);

        [Header("Editable Prefab References")]
        [SerializeField] private bool usePrefabUI = false;
        [SerializeField] private GameObject rootPanel;
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private Button resetButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private RebindRowRefs[] rows;

        [Header("Keycap Icon Sizing")]
        [SerializeField] private float iconDisplayHeight = 38f;
        [SerializeField] private float maxIconWidth = 128f;

        private bool isOpen;
        private bool prefabButtonsBound;
        private int listeningSlotIndex = -1;
        private int lastCancelFrame = -1;
        private TMP_FontAsset vcrFont;
        private Action onClosedCallback;

        private GameObject runtimeCanvasObj;
        private Button[] rowButtons;
        private Image[] rowKeycapImages;
        private TextMeshProUGUI[] rowKeyLabels;

        public static KeyRebindUI EnsureInstance()
        {
            if (Instance != null) return Instance;

            // 1. Reuse an instance already placed directly in the active scene if present
            KeyRebindUI existingInScene = FindAnyObjectByType<KeyRebindUI>(FindObjectsInactive.Include);
            if (existingInScene != null)
            {
                Instance = existingInScene;
                return existingInScene;
            }

            // 2. Instantiate the editable KeyRebindCanvas.prefab wired on KeyRebindManager (GameManager)
            if (KeyRebindManager.Instance != null && KeyRebindManager.Instance.KeyRebindUIPrefab != null)
            {
                GameObject spawned = Instantiate(KeyRebindManager.Instance.KeyRebindUIPrefab);
                spawned.name = "KeyRebindCanvas";
                DontDestroyOnLoad(spawned);

                KeyRebindUI ui = spawned.GetComponent<KeyRebindUI>();
                if (ui == null) ui = spawned.AddComponent<KeyRebindUI>();
                return ui;
            }

            // 3. Runtime fallback if no prefab is assigned
            GameObject host = new GameObject("KeyRebindUI_Host");
            return host.AddComponent<KeyRebindUI>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (usePrefabUI)
            {
                BindPrefabUI();
                // Keep panel active in Prefab Mode for easy editing, hide automatically on game launch
                if (rootPanel != null) rootPanel.SetActive(false);
            }
        }

        private void OnEnable()
        {
            KeyRebindManager.OnBindingsChanged += RefreshAllLabels;
        }

        private void OnDisable()
        {
            KeyRebindManager.OnBindingsChanged -= RefreshAllLabels;
        }

        private void OnDestroy()
        {
            if (runtimeCanvasObj != null)
            {
                Destroy(runtimeCanvasObj);
                runtimeCanvasObj = null;
            }
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!isOpen) return;

            // Escape cancels active rebind (handled by InputSystem), or closes this overlay when idle
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                bool activelyListening = listeningSlotIndex >= 0 ||
                    Time.frameCount == lastCancelFrame ||
                    (KeyRebindManager.Instance != null && KeyRebindManager.Instance.IsRebinding);
                if (!activelyListening)
                {
                    Close();
                }
            }
        }

        public void Open(Action onClosed = null)
        {
            onClosedCallback = onClosed;

            if (usePrefabUI)
            {
                BindPrefabUI();
                if (rootPanel != null) rootPanel.SetActive(true);
            }
            else
            {
                BuildRuntimeUIIfNeeded();
                if (runtimeCanvasObj != null) runtimeCanvasObj.SetActive(true);
            }

            isOpen = true;
            listeningSlotIndex = -1;
            RefreshAllLabels();
            SetStatus("Click any keycap to rebind. Press ESC while listening to cancel.", ColorTextMuted);
            AudioManager.Instance?.PlayUIClick();
        }

        public void Close()
        {
            if (!isOpen) return;

            KeyRebindManager.Instance?.CancelActiveRebind();
            listeningSlotIndex = -1;
            isOpen = false;
            LastClosedFrame = Time.frameCount;

            if (usePrefabUI)
            {
                if (rootPanel != null) rootPanel.SetActive(false);
            }
            else if (runtimeCanvasObj != null)
            {
                runtimeCanvasObj.SetActive(false);
            }

            AudioManager.Instance?.PlayUIClick();

            Action cb = onClosedCallback;
            onClosedCallback = null;
            cb?.Invoke();
        }

        private void BindPrefabUI()
        {
            if (prefabButtonsBound) return;
            prefabButtonsBound = true;

            int count = rows != null ? rows.Length : 0;
            rowButtons = new Button[count];
            rowKeycapImages = new Image[count];
            rowKeyLabels = new TextMeshProUGUI[count];

            for (int i = 0; i < count; i++)
            {
                int capturedIdx = i;
                rowButtons[i] = rows[i].rebindButton;
                rowKeycapImages[i] = rows[i].keycapImage;
                rowKeyLabels[i] = rows[i].keyLabel;

                if (rowButtons[i] != null)
                {
                    rowButtons[i].onClick.RemoveAllListeners();
                    rowButtons[i].onClick.AddListener(() => OnSlotClicked(capturedIdx));
                }
            }

            if (resetButton != null)
            {
                resetButton.onClick.RemoveAllListeners();
                resetButton.onClick.AddListener(OnResetDefaultsClicked);
            }

            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(Close);
            }
        }

        private void OnSlotClicked(int slotIdx)
        {
            if (listeningSlotIndex >= 0) return;
            if (slotIdx < 0 || slotIdx >= KeyRebindManager.RebindSlots.Length) return;

            KeyRebindManager mgr = EnsureRebindManager();
            if (mgr == null)
            {
                SetStatus("KeyRebindManager not found in scene!", ColorListening);
                return;
            }

            var slot = KeyRebindManager.RebindSlots[slotIdx];
            listeningSlotIndex = slotIdx;
            SetInteractableAll(false);

            if (rowKeycapImages != null && slotIdx < rowKeycapImages.Length && rowKeycapImages[slotIdx] != null)
            {
                rowKeycapImages[slotIdx].sprite = KeyRebindManager.GetFallbackBlankKeycapSpriteStatic();
                rowKeycapImages[slotIdx].type = Image.Type.Sliced;
                rowKeycapImages[slotIdx].preserveAspect = false;
                rowKeycapImages[slotIdx].rectTransform.sizeDelta = new Vector2(Mathf.Min(124f, maxIconWidth), iconDisplayHeight);
                rowKeycapImages[slotIdx].color = ColorListening;
            }

            if (rowKeyLabels != null && slotIdx < rowKeyLabels.Length && rowKeyLabels[slotIdx] != null)
            {
                rowKeyLabels[slotIdx].gameObject.SetActive(true);
                rowKeyLabels[slotIdx].text = "...";
                rowKeyLabels[slotIdx].color = ColorGoldAccent;
            }

            SetStatus($"Listening for [{slot.displayName}] — Press any keyboard key (ESC to cancel)", ColorGoldAccent);
            AudioManager.Instance?.PlayUIClick();

            mgr.StartInteractiveRebind(
                slot.actionName,
                slot.bindingIndex,
                onCompleted: newLabel =>
                {
                    listeningSlotIndex = -1;
                    SetInteractableAll(true);
                    RefreshAllLabels();
                    SetStatus($"Bound [{slot.displayName}] to [{newLabel}] (Saved!)", ColorCyanAccent);
                    AudioManager.Instance?.PlayUIClick();
                },
                onCanceled: () =>
                {
                    listeningSlotIndex = -1;
                    lastCancelFrame = Time.frameCount;
                    SetInteractableAll(true);
                    RefreshAllLabels();
                    SetStatus("Rebind canceled.", ColorTextMuted);
                });
        }

        private void OnResetDefaultsClicked()
        {
            if (listeningSlotIndex >= 0) return;
            EnsureRebindManager()?.ResetAllBindings();
            RefreshAllLabels();
            SetStatus("All key bindings restored to defaults.", ColorCyanAccent);
            AudioManager.Instance?.PlayUIClick();
        }

        private void RefreshAllLabels()
        {
            if (rowKeyLabels == null || rowKeycapImages == null) return;

            float h = Mathf.Max(20f, iconDisplayHeight);
            float maxW = Mathf.Max(h, maxIconWidth);
            var slots = KeyRebindManager.RebindSlots;

            for (int i = 0; i < slots.Length && i < rowKeyLabels.Length && i < rowKeycapImages.Length; i++)
            {
                Image capImg = rowKeycapImages[i];
                TextMeshProUGUI lbl = rowKeyLabels[i];
                if (capImg == null || lbl == null) continue;

                Sprite realSprite = KeyRebindManager.GetKeySpriteStatic(slots[i].actionName, slots[i].bindingIndex);
                if (realSprite != null)
                {
                    capImg.sprite = realSprite;
                    capImg.type = Image.Type.Simple;
                    capImg.preserveAspect = true;
                    capImg.color = Color.white;
                    float w = KeyRebindManager.ComputeProportionalWidth(realSprite, h, h, maxW);
                    capImg.rectTransform.sizeDelta = new Vector2(w, h);
                    lbl.gameObject.SetActive(false);
                }
                else
                {
                    string label = KeyRebindManager.GetShortKeyLabelStatic(slots[i].actionName, slots[i].bindingIndex);
                    capImg.sprite = KeyRebindManager.GetFallbackBlankKeycapSpriteStatic();
                    capImg.type = Image.Type.Sliced;
                    capImg.preserveAspect = false;
                    capImg.color = Color.white;
                    float w = label.Length <= 1 ? h : Mathf.Clamp(24f + label.Length * 13f, h + 6f, maxW);
                    capImg.rectTransform.sizeDelta = new Vector2(w, h);
                    lbl.text = label;
                    lbl.color = ColorTextLight;
                    lbl.gameObject.SetActive(true);
                }
            }
        }

        private void SetInteractableAll(bool interactable)
        {
            if (rowButtons != null)
            {
                for (int i = 0; i < rowButtons.Length; i++)
                {
                    if (rowButtons[i] != null) rowButtons[i].interactable = interactable;
                }
            }
            if (resetButton != null) resetButton.interactable = interactable;
            if (closeButton != null) closeButton.interactable = interactable;
        }

        private void SetStatus(string msg, Color color)
        {
            if (statusText == null) return;
            statusText.text = msg;
            statusText.color = color;
        }

        private KeyRebindManager EnsureRebindManager()
        {
            if (KeyRebindManager.Instance != null) return KeyRebindManager.Instance;
            if (GameManager.Instance != null)
            {
                KeyRebindManager mgr = GameManager.Instance.GetComponent<KeyRebindManager>();
                if (mgr == null) mgr = GameManager.Instance.gameObject.AddComponent<KeyRebindManager>();
                return mgr;
            }
            return FindAnyObjectByType<KeyRebindManager>();
        }

        /// <summary>
        /// Convenience helper used by MainMenuUI and PauseMenuUI to bind or inject a "KEY BINDINGS" button
        /// inside an existing Settings / Controls panel. Respects manually placed Btn_KeyBindings buttons.
        /// </summary>
        public static Button CreateEmbeddedOpenButton(
            Transform parentPanel,
            string buttonName,
            Vector2 anchoredPos,
            Vector2 size,
            Action onClick)
        {
            if (parentPanel == null) return null;

            Transform existing = parentPanel.Find(buttonName);
            if (existing == null)
            {
                foreach (Transform child in parentPanel.GetComponentsInChildren<Transform>(true))
                {
                    if (child.name == buttonName)
                    {
                        existing = child;
                        break;
                    }
                }
            }

            if (existing != null && existing.TryGetComponent<Button>(out var existingBtn))
            {
                bool alreadyWiredInInspector = false;
                int persistentCount = existingBtn.onClick.GetPersistentEventCount();
                for (int i = 0; i < persistentCount; i++)
                {
                    if (existingBtn.onClick.GetPersistentMethodName(i) == "OnKeyBindingsClicked")
                    {
                        alreadyWiredInInspector = true;
                        break;
                    }
                }

                if (!alreadyWiredInInspector)
                {
                    existingBtn.onClick.RemoveAllListeners();
                    existingBtn.onClick.AddListener(() => onClick?.Invoke());
                }
                return existingBtn;
            }

            TMP_FontAsset font = ResolveVcrFont(parentPanel);

            GameObject btnObj = new GameObject(buttonName, typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parentPanel, false);

            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image img = btnObj.GetComponent<Image>();
            img.color = ColorBtnTeal;

            Outline outline = btnObj.AddComponent<Outline>();
            outline.effectColor = ColorGoldAccent;
            outline.effectDistance = new Vector2(2f, -2f);

            Button btn = btnObj.GetComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            btn.colors = cb;
            btn.onClick.AddListener(() => onClick?.Invoke());

            GameObject lblObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblObj.transform.SetParent(btnObj.transform, false);
            RectTransform lrt = lblObj.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = Vector2.zero;
            lrt.offsetMax = Vector2.zero;

            TextMeshProUGUI lbl = lblObj.GetComponent<TextMeshProUGUI>();
            if (font != null) lbl.font = font;
            lbl.text = "KEY BINDINGS";
            lbl.fontSize = 22f;
            lbl.fontStyle = FontStyles.Bold;
            lbl.color = ColorTextLight;
            lbl.alignment = TextAlignmentOptions.Center;

            return btn;
        }

        private void BuildRuntimeUIIfNeeded()
        {
            if (runtimeCanvasObj != null) return;

            vcrFont = ResolveVcrFont(null);
            EnsureRebindManager();

            runtimeCanvasObj = new GameObject("KeyRebindCanvas");

            Canvas canvas = runtimeCanvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 550;

            CanvasScaler scaler = runtimeCanvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            runtimeCanvasObj.AddComponent<GraphicRaycaster>();

            Image backdrop = CreateImage("Backdrop", runtimeCanvasObj.transform, ColorBackdrop);
            StretchFull(backdrop.rectTransform);

            Image card = CreateImage("RebindCard", runtimeCanvasObj.transform, ColorCardBg);
            RectTransform cardRt = card.rectTransform;
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.anchoredPosition = Vector2.zero;
            cardRt.sizeDelta = new Vector2(880f, 760f);

            Outline cardOutline = card.gameObject.AddComponent<Outline>();
            cardOutline.effectColor = ColorGoldAccent;
            cardOutline.effectDistance = new Vector2(3f, -3f);

            TextMeshProUGUI title = CreateTMP("TitleText", card.transform, "KEY BINDINGS", 38f, ColorGoldAccent, TextAlignmentOptions.Center);
            title.fontStyle = FontStyles.Bold;
            SetAnchored(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(780f, 56f));

            statusText = CreateTMP("StatusText", card.transform, string.Empty, 19f, ColorTextMuted, TextAlignmentOptions.Center);
            SetAnchored(statusText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(800f, 36f));

            var slots = KeyRebindManager.RebindSlots;
            rowButtons = new Button[slots.Length];
            rowKeycapImages = new Image[slots.Length];
            rowKeyLabels = new TextMeshProUGUI[slots.Length];

            float startY = -148f;
            float rowStep = 64f;

            for (int i = 0; i < slots.Length; i++)
            {
                int capturedIdx = i;
                Image rowBg = CreateImage($"Row_{slots[i].actionName}_{slots[i].bindingIndex}", card.transform, ColorRowBg);
                SetAnchored(rowBg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, startY - i * rowStep), new Vector2(780f, 54f));

                TextMeshProUGUI actionLabel = CreateTMP("ActionName", rowBg.transform, slots[i].displayName, 23f, ColorTextLight, TextAlignmentOptions.MidlineLeft);
                SetAnchored(actionLabel.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(180f, 0f), new Vector2(320f, 44f));

                GameObject btnObj = new GameObject("Btn_RebindKeycap", typeof(RectTransform), typeof(Image), typeof(Button));
                btnObj.transform.SetParent(rowBg.transform, false);
                RectTransform brt = btnObj.GetComponent<RectTransform>();
                SetAnchored(brt, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-115f, 0f), new Vector2(176f, 46f));

                Image slotBg = btnObj.GetComponent<Image>();
                slotBg.color = new Color(0.08f, 0.11f, 0.18f, 0.78f);

                Button btn = btnObj.GetComponent<Button>();
                ColorBlock cb = btn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1.25f, 1.18f, 1.0f, 1f);
                cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
                btn.colors = cb;
                btn.onClick.AddListener(() => OnSlotClicked(capturedIdx));
                rowButtons[i] = btn;

                GameObject iconObj = new GameObject("KeycapSprite", typeof(RectTransform), typeof(Image));
                iconObj.transform.SetParent(btnObj.transform, false);
                RectTransform irt = iconObj.GetComponent<RectTransform>();
                SetAnchored(irt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(38f, 38f));

                Image capImg = iconObj.GetComponent<Image>();
                capImg.raycastTarget = false;
                capImg.color = Color.white;
                rowKeycapImages[i] = capImg;

                TextMeshProUGUI keyLbl = CreateTMP("KeyLabel", iconObj.transform, slots[i].defaultShortLabel, 20f, ColorTextLight, TextAlignmentOptions.Center);
                keyLbl.fontStyle = FontStyles.Bold;
                RectTransform krt = keyLbl.rectTransform;
                krt.anchorMin = Vector2.zero;
                krt.anchorMax = Vector2.one;
                krt.offsetMin = new Vector2(4f, 6f);
                krt.offsetMax = new Vector2(-4f, -2f);
                rowKeyLabels[i] = keyLbl;
            }

            TextMeshProUGUI fixedNote = CreateTMP(
                "FixedControlsNote",
                card.transform,
                "FIXED:  LMB = Aim / Shoot   |   RMB = Launch   |   TAB / M = World Map   |   ESC = Pause",
                16f,
                ColorTextMuted,
                TextAlignmentOptions.Center);
            SetAnchored(fixedNote.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 114f), new Vector2(820f, 34f));

            resetButton = CreateActionButton("Btn_ResetDefaults", card.transform, "RESET DEFAULTS", ColorBtnDanger, new Vector2(-150f, 52f), new Vector2(260f, 54f), OnResetDefaultsClicked);
            closeButton = CreateActionButton("Btn_CloseRebind", card.transform, "CLOSE [ESC]", ColorBtnTeal, new Vector2(150f, 52f), new Vector2(260f, 54f), Close);

            runtimeCanvasObj.SetActive(false);
        }

        private Button CreateActionButton(string name, Transform parent, string label, Color bgColor, Vector2 pos, Vector2 size, Action onClick)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            obj.transform.SetParent(parent, false);
            SetAnchored(obj.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), pos, size);

            Image img = obj.GetComponent<Image>();
            img.color = bgColor;

            Button btn = obj.GetComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            TextMeshProUGUI txt = CreateTMP("Label", obj.transform, label, 22f, ColorTextLight, TextAlignmentOptions.Center);
            txt.fontStyle = FontStyles.Bold;
            StretchFull(txt.rectTransform);

            return btn;
        }

        private Image CreateImage(string name, Transform parent, Color color)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false);
            Image img = obj.GetComponent<Image>();
            img.color = color;
            return img;
        }

        private TextMeshProUGUI CreateTMP(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions align)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = obj.GetComponent<TextMeshProUGUI>();
            if (vcrFont != null) tmp.font = vcrFont;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static TMP_FontAsset ResolveVcrFont(Transform preferredRoot)
        {
            if (preferredRoot != null)
            {
                TMP_Text local = preferredRoot.GetComponentInChildren<TMP_Text>(true);
                if (local != null && local.font != null) return local.font;
            }

            TMP_Text any = FindAnyObjectByType<TMP_Text>();
            if (any != null && any.font != null) return any.font;

            return TMP_Settings.defaultFontAsset;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetAnchored(RectTransform rt, Vector2 min, Vector2 max, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }
    }
}
