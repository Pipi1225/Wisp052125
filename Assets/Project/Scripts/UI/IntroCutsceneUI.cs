using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using CradleOfLight.Core;
using CradleOfLight.Core.Audio;

namespace CradleOfLight.UI
{
    /// <summary>
    /// Two-page, 8-panel pixel-art comic intro cutscene played whenever a New Game save slot is created.
    /// Palette: Primary #C08225, Secondary #4A280B (lighter) and #2D1708 (darker).
    /// Controls: Left Click / Space / Enter / F to advance panels; Esc or Skip button to jump straight into LVL-01.
    /// </summary>
    public class IntroCutsceneUI : MonoBehaviour
    {
        [Header("Comic Panel Art (8 Panels, 2 Pages x 4 Panels)")]
        [SerializeField] private Sprite[] panelSprites = new Sprite[8];

        [Header("Typography & Audio")]
        [SerializeField] private TMP_FontAsset vcrFont;
        [SerializeField] private SoundData panelAdvanceSFX;

        [Header("Story Captions (8 Panels, English)")]
        [SerializeField] private string[] panelCaptions = new string[]
        {
            "Beneath the Sacred Tree, the villagers and the little Wisp lived in warm harmony.",
            "One quiet day, a strange black speck appeared high in the golden sky...",
            "Without warning, it tore open into an abyssal rift, flooding the heavens with dark miasma!",
            "From the gaping void, shadow monsters poured down upon the peaceful cradle.",
            "Panic broke out. The Wisp fled as villagers scattered and were sealed in dark cages behind.",
            "Cornered at the jagged rim of a sheer cliff, the shadow beasts closed in...",
            "Its footing gave way on the crumbling rock—",
            "And the little Wisp plunged down into the Awakening Hollow below."
        };

        [Header("Pacing")]
        [SerializeField, Min(0.05f)] private float panelFadeDuration = 0.28f;
        [SerializeField, Min(10f)] private float typewriterCharsPerSec = 52f;
        [SerializeField, Min(0.05f)] private float pageTransitionDuration = 0.35f;

        // Palette constants matching the user's comic theme
        private static readonly Color ColorPrimaryAmber = new Color(0.753f, 0.510f, 0.145f, 1f); // #C08225
        private static readonly Color ColorFrameLight = new Color(0.290f, 0.157f, 0.043f, 1f);   // #4A280B
        private static readonly Color ColorPageDark = new Color(0.176f, 0.090f, 0.031f, 1f);     // #2D1708
        private static readonly Color ColorCreamText = new Color(1.000f, 0.957f, 0.824f, 1f);    // #FFF4D2
        private static readonly Color ColorMutedGold = new Color(0.965f, 0.843f, 0.557f, 1f);    // #F6D78E
        private static readonly Color ColorVoidBg = new Color(0.071f, 0.035f, 0.020f, 1f);       // #120905

        private bool isPlaying = false;
        private bool advanceRequested = false;
        private bool skipRequested = false;
        private Action onCompletedCallback;

        // Runtime generated comic UI hierarchy
        private GameObject cutsceneRoot;
        private CanvasGroup rootCanvasGroup;
        private CanvasGroup pageContainerGroup;
        private RectTransform pageContainerRect;
        private readonly CanvasGroup[] slotGroups = new CanvasGroup[4];
        private readonly RectTransform[] slotRects = new RectTransform[4];
        private readonly Image[] slotArtImages = new Image[4];
        private readonly Image[] slotFrameOutlines = new Image[4];
        private readonly TextMeshProUGUI[] slotNumberBadges = new TextMeshProUGUI[4];
        private TextMeshProUGUI pageHeaderText;
        private TextMeshProUGUI captionText;
        private TextMeshProUGUI promptHintText;
        private Button skipButton;
        private Coroutine playbackRoutine;

        public bool IsPlaying => isPlaying;

        private void Awake()
        {
            if (vcrFont == null)
            {
                vcrFont = TryFindVcrFont();
            }
        }

        private void OnDestroy()
        {
            if (cutsceneRoot != null)
            {
                Destroy(cutsceneRoot);
                cutsceneRoot = null;
            }
        }

        private void Update()
        {
            if (!isPlaying) return;

            if (Keyboard.current != null)
            {
                if (Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    skipRequested = true;
                    return;
                }

                if (Keyboard.current.spaceKey.wasPressedThisFrame ||
                    Keyboard.current.enterKey.wasPressedThisFrame ||
                    Keyboard.current.numpadEnterKey.wasPressedThisFrame ||
                    Keyboard.current.fKey.wasPressedThisFrame ||
                    Keyboard.current.rightArrowKey.wasPressedThisFrame)
                {
                    advanceRequested = true;
                }
            }

            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                // Ignore clicks directly on the Skip button (its onClick handles skipping)
                if (!IsPointerOverSkipButton())
                {
                    advanceRequested = true;
                }
            }
        }

        public void PlayCutscene(Action onComplete)
        {
            if (isPlaying) return;

            onCompletedCallback = onComplete;
            BuildUIIfNeeded();

            isPlaying = true;
            advanceRequested = false;
            skipRequested = false;

            GameManager.Instance?.ChangeState(GameState.Cutscene);
            cutsceneRoot.SetActive(true);

            if (playbackRoutine != null) StopCoroutine(playbackRoutine);
            playbackRoutine = StartCoroutine(PlayComicRoutine());
        }

        public void SetPanelSprites(Sprite[] sprites)
        {
            panelSprites = sprites;
        }

        private void OnSkipClicked()
        {
            if (!isPlaying) return;
            AudioManager.Instance?.PlayUIClick(panelAdvanceSFX);
            skipRequested = true;
        }

        private IEnumerator PlayComicRoutine()
        {
            rootCanvasGroup.alpha = 0f;
            pageContainerGroup.alpha = 1f;
            captionText.text = string.Empty;

            // Fade overlay in
            yield return FadeCanvasGroup(rootCanvasGroup, 0f, 1f, 0.35f);

            int totalPanels = Mathf.Max(8, panelSprites != null ? panelSprites.Length : 8);
            int totalPages = Mathf.CeilToInt(totalPanels / 4f);

            for (int page = 0; page < totalPages && !skipRequested; page++)
            {
                ConfigurePageLayout(page);
                pageHeaderText.text = page == 0
                    ? "PROLOGUE  I / II  -  THE RIFT IN THE SKY"
                    : "PROLOGUE  II / II  -  THE FALL";

                // Hide all 4 slots before revealing them sequentially
                for (int s = 0; s < 4; s++)
                {
                    int panelIndex = page * 4 + s;
                    bool hasPanel = panelIndex < totalPanels;
                    slotRects[s].gameObject.SetActive(hasPanel);
                    slotGroups[s].alpha = 0f;
                    slotFrameOutlines[s].color = ColorFrameLight;

                    if (hasPanel)
                    {
                        Sprite sp = (panelSprites != null && panelIndex < panelSprites.Length)
                            ? panelSprites[panelIndex]
                            : null;
                        slotArtImages[s].sprite = sp;
                        slotArtImages[s].color = sp != null ? Color.white : ColorPageDark;
                        slotNumberBadges[s].text = $"{panelIndex + 1:00}";
                    }
                }

                if (page > 0)
                {
                    captionText.text = string.Empty;
                    yield return FadeCanvasGroup(pageContainerGroup, 0f, 1f, pageTransitionDuration);
                }

                // Reveal each panel on this page one-by-one
                for (int s = 0; s < 4 && !skipRequested; s++)
                {
                    int panelIndex = page * 4 + s;
                    if (panelIndex >= totalPanels) break;

                    // Dim previous slot's highlight border back to secondary brown
                    for (int prev = 0; prev < s; prev++)
                    {
                        slotFrameOutlines[prev].color = ColorFrameLight;
                    }
                    slotFrameOutlines[s].color = ColorPrimaryAmber;

                    AudioManager.Instance?.PlayUIClick(panelAdvanceSFX);

                    // Dramatic subtle shake on rift tear (panel 3), monster summon (panel 4), and trip (panel 7)
                    bool dramaticShake = (panelIndex == 2 || panelIndex == 3 || panelIndex == 6);
                    yield return RevealSlotRoutine(slotGroups[s], slotRects[s], dramaticShake);

                    if (skipRequested) break;

                    string caption = (panelCaptions != null && panelIndex < panelCaptions.Length)
                        ? panelCaptions[panelIndex]
                        : string.Empty;

                    promptHintText.text = (panelIndex == totalPanels - 1)
                        ? "[CLICK / SPACE] BEGIN JOURNEY"
                        : "[CLICK / SPACE] NEXT PANEL";

                    yield return TypewriterAndWaitRoutine(caption);
                }

                if (!skipRequested && page < totalPages - 1)
                {
                    yield return FadeCanvasGroup(pageContainerGroup, 1f, 0f, pageTransitionDuration);
                }
            }

            // Finish and hand off to New Game scene transition
            yield return FadeCanvasGroup(rootCanvasGroup, rootCanvasGroup.alpha, 0f, 0.25f);

            isPlaying = false;
            playbackRoutine = null;
            cutsceneRoot.SetActive(false);

            Action cb = onCompletedCallback;
            onCompletedCallback = null;
            cb?.Invoke();
        }

        private IEnumerator RevealSlotRoutine(CanvasGroup group, RectTransform rect, bool shake)
        {
            Vector2 targetPos = rect.anchoredPosition;
            Vector2 startPos = targetPos + new Vector2(0f, -18f);
            float elapsed = 0f;

            while (elapsed < panelFadeDuration && !skipRequested)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / panelFadeDuration);
                float ease = 1f - Mathf.Pow(1f - t, 3f);

                group.alpha = ease;
                Vector2 pos = Vector2.Lerp(startPos, targetPos, ease);
                if (shake && t > 0.35f)
                {
                    float mag = (1f - t) * 10f;
                    pos.x += Mathf.Sin(elapsed * 95f) * mag;
                    pos.y += Mathf.Cos(elapsed * 80f) * (mag * 0.6f);
                }
                rect.anchoredPosition = pos;
                yield return null;
            }

            group.alpha = 1f;
            rect.anchoredPosition = targetPos;
        }

        private IEnumerator TypewriterAndWaitRoutine(string fullText)
        {
            advanceRequested = false;

            if (string.IsNullOrEmpty(fullText))
            {
                captionText.text = string.Empty;
            }
            else
            {
                float charFloat = 0f;
                int shown = 0;
                captionText.text = string.Empty;

                while (shown < fullText.Length && !skipRequested)
                {
                    if (advanceRequested)
                    {
                        advanceRequested = false;
                        captionText.text = fullText;
                        break;
                    }

                    charFloat += Time.unscaledDeltaTime * typewriterCharsPerSec;
                    int nextShown = Mathf.Min(fullText.Length, Mathf.FloorToInt(charFloat));
                    if (nextShown != shown)
                    {
                        shown = nextShown;
                        captionText.text = fullText.Substring(0, shown);
                    }
                    yield return null;
                }

                captionText.text = fullText;
            }

            // Wait for player click/key to advance to the next comic panel
            advanceRequested = false;
            while (!advanceRequested && !skipRequested)
            {
                yield return null;
            }
            advanceRequested = false;
        }

        private static IEnumerator FadeCanvasGroup(CanvasGroup group, float from, float to, float duration)
        {
            float elapsed = 0f;
            float safeDur = Mathf.Max(0.01f, duration);
            group.alpha = from;

            while (elapsed < safeDur)
            {
                elapsed += Time.unscaledDeltaTime;
                group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / safeDur));
                yield return null;
            }

            group.alpha = to;
        }

        private void ConfigurePageLayout(int pageIndex)
        {
            // Symmetric 2x2 grid inside the 16:9 ComicPageGrid so every panel slot matches
            // the exact 16:9 (1344x756) artwork ratio with ZERO cropping and ZERO stretching.
            const float gutter = 0.018f;
            float halfLow = 0.5f - gutter * 0.5f;
            float halfHigh = 0.5f + gutter * 0.5f;

            SetRectAnchors(slotRects[0], new Vector2(0f, halfHigh), new Vector2(halfLow, 1f));
            SetRectAnchors(slotRects[1], new Vector2(halfHigh, halfHigh), new Vector2(1f, 1f));
            SetRectAnchors(slotRects[2], new Vector2(0f, 0f), new Vector2(halfLow, halfLow));
            SetRectAnchors(slotRects[3], new Vector2(halfHigh, 0f), new Vector2(1f, halfLow));
        }

        private static void SetRectAnchors(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.anchoredPosition = Vector2.zero;
        }

        private void BuildUIIfNeeded()
        {
            if (cutsceneRoot != null) return;

            if (vcrFont == null) vcrFont = TryFindVcrFont();

            // Dedicated ROOT-level overlay canvas (must NOT be nested under MainMenuCanvas,
            // otherwise Unity ignores CanvasScaler and shrinks it to a 100x100 RectTransform).
            cutsceneRoot = new GameObject("IntroCutsceneCanvas");

            Canvas canvas = cutsceneRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 500;

            CanvasScaler scaler = cutsceneRoot.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            cutsceneRoot.AddComponent<GraphicRaycaster>();
            rootCanvasGroup = cutsceneRoot.AddComponent<CanvasGroup>();

            // Fullscreen dark espresso comic backdrop (#2D1708)
            Image bg = CreateUIImage("Backdrop", cutsceneRoot.transform, ColorPageDark);
            StretchFull(bg.rectTransform);

            // Subtle outer decorative border (#4A280B)
            Image outerBorder = CreateUIImage("ComicPageBorder", cutsceneRoot.transform, ColorFrameLight);
            SetRectAnchors(outerBorder.rectTransform, new Vector2(0.025f, 0.03f), new Vector2(0.975f, 0.97f));

            Image innerPaper = CreateUIImage("ComicPageInner", outerBorder.transform, ColorPageDark);
            StretchWithPadding(innerPaper.rectTransform, 6f, 6f, 6f, 6f);

            // Top bar: Page title + Skip button
            GameObject topBar = new GameObject("TopBar", typeof(RectTransform));
            topBar.transform.SetParent(innerPaper.transform, false);
            SetRectAnchors((RectTransform)topBar.transform, new Vector2(0.02f, 0.93f), new Vector2(0.98f, 0.988f));

            pageHeaderText = CreateTMP("PageHeader", topBar.transform, "PROLOGUE  I / II", 26, ColorPrimaryAmber, TextAlignmentOptions.MidlineLeft);
            SetRectAnchors(pageHeaderText.rectTransform, new Vector2(0f, 0f), new Vector2(0.75f, 1f));

            // Skip button
            Image skipBtnImg = CreateUIImage("Btn_Skip", topBar.transform, ColorFrameLight);
            SetRectAnchors(skipBtnImg.rectTransform, new Vector2(0.84f, 0.08f), new Vector2(1f, 0.92f));
            skipButton = skipBtnImg.gameObject.AddComponent<Button>();
            ColorBlock cb = skipButton.colors;
            cb.normalColor = ColorFrameLight;
            cb.highlightedColor = ColorPrimaryAmber;
            cb.pressedColor = ColorPageDark;
            skipButton.colors = cb;
            skipButton.onClick.AddListener(OnSkipClicked);

            Outline skipOutline = skipBtnImg.gameObject.AddComponent<Outline>();
            skipOutline.effectColor = ColorPrimaryAmber;
            skipOutline.effectDistance = new Vector2(2f, -2f);

            TextMeshProUGUI skipLabel = CreateTMP("SkipLabel", skipBtnImg.transform, "SKIP [ESC]", 22, ColorCreamText, TextAlignmentOptions.Center);
            StretchFull(skipLabel.rectTransform);

            // Outer area available for the comic page
            GameObject pageAreaObj = new GameObject("ComicPageArea", typeof(RectTransform));
            pageAreaObj.transform.SetParent(innerPaper.transform, false);
            SetRectAnchors((RectTransform)pageAreaObj.transform, new Vector2(0.02f, 0.145f), new Vector2(0.98f, 0.922f));

            // Strict 16:9 centered comic grid so every 2x2 panel displays 100% of the 16:9 artwork without cropping
            GameObject pageObj = new GameObject("ComicPageContainer", typeof(RectTransform));
            pageObj.transform.SetParent(pageAreaObj.transform, false);
            pageContainerRect = (RectTransform)pageObj.transform;
            StretchFull(pageContainerRect);
            AspectRatioFitter pageFitter = pageObj.AddComponent<AspectRatioFitter>();
            pageFitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            pageFitter.aspectRatio = 16f / 9f;
            pageContainerGroup = pageObj.AddComponent<CanvasGroup>();

            // Build 4 reusable comic panel slots
            for (int i = 0; i < 4; i++)
            {
                GameObject slotObj = new GameObject($"ComicPanelSlot_{i + 1}", typeof(RectTransform));
                slotObj.transform.SetParent(pageContainerRect, false);
                RectTransform slotRt = (RectTransform)slotObj.transform;
                slotRects[i] = slotRt;
                slotGroups[i] = slotObj.AddComponent<CanvasGroup>();

                // Outer highlight frame (#4A280B inactive -> #C08225 active)
                Image frameImg = slotObj.AddComponent<Image>();
                frameImg.color = ColorFrameLight;
                frameImg.raycastTarget = false;
                slotFrameOutlines[i] = frameImg;

                // Inner dark void gutter
                Image innerGutter = CreateUIImage("InnerGutter", slotObj.transform, ColorVoidBg);
                StretchWithPadding(innerGutter.rectTransform, 5f, 5f, 5f, 5f);
                innerGutter.raycastTarget = false;

                // Masked art viewport showing 100% of the 16:9 panel art without clipping
                GameObject maskObj = new GameObject("ArtViewport", typeof(RectTransform));
                maskObj.transform.SetParent(innerGutter.transform, false);
                RectTransform maskRt = (RectTransform)maskObj.transform;
                StretchWithPadding(maskRt, 2f, 2f, 2f, 2f);
                maskObj.AddComponent<RectMask2D>();

                Image artImg = CreateUIImage("PanelArt", maskObj.transform, Color.white);
                StretchFull(artImg.rectTransform);
                artImg.preserveAspect = true;
                artImg.raycastTarget = false;
                slotArtImages[i] = artImg;

                // Small retro comic panel number badge in top-left corner
                Image badgeBg = CreateUIImage("PanelBadge", innerGutter.transform, new Color(0.176f, 0.090f, 0.031f, 0.88f));
                badgeBg.raycastTarget = false;
                RectTransform badgeRt = badgeBg.rectTransform;
                badgeRt.anchorMin = new Vector2(0f, 1f);
                badgeRt.anchorMax = new Vector2(0f, 1f);
                badgeRt.pivot = new Vector2(0f, 1f);
                badgeRt.anchoredPosition = new Vector2(8f, -8f);
                badgeRt.sizeDelta = new Vector2(46f, 30f);

                Outline badgeOutline = badgeBg.gameObject.AddComponent<Outline>();
                badgeOutline.effectColor = ColorPrimaryAmber;
                badgeOutline.effectDistance = new Vector2(1.5f, -1.5f);

                TextMeshProUGUI badgeNum = CreateTMP("BadgeText", badgeBg.transform, "01", 18, ColorMutedGold, TextAlignmentOptions.Center);
                StretchFull(badgeNum.rectTransform);
                badgeNum.raycastTarget = false;
                slotNumberBadges[i] = badgeNum;
            }

            // Bottom narration caption box
            Image captionBox = CreateUIImage("CaptionBox", innerPaper.transform, ColorFrameLight);
            SetRectAnchors(captionBox.rectTransform, new Vector2(0.02f, 0.018f), new Vector2(0.98f, 0.132f));
            captionBox.raycastTarget = false;

            Outline captionOutline = captionBox.gameObject.AddComponent<Outline>();
            captionOutline.effectColor = ColorPrimaryAmber;
            captionOutline.effectDistance = new Vector2(2f, -2f);

            Image captionInner = CreateUIImage("CaptionInner", captionBox.transform, ColorVoidBg);
            StretchWithPadding(captionInner.rectTransform, 4f, 4f, 4f, 4f);
            captionInner.raycastTarget = false;

            captionText = CreateTMP("CaptionText", captionInner.transform, string.Empty, 28, ColorCreamText, TextAlignmentOptions.MidlineLeft);
            captionText.textWrappingMode = TextWrappingModes.Normal;
            captionText.raycastTarget = false;
            SetRectAnchors(captionText.rectTransform, new Vector2(0.025f, 0.12f), new Vector2(0.76f, 0.88f));

            promptHintText = CreateTMP("PromptHintText", captionInner.transform, "[CLICK / SPACE] NEXT PANEL", 20, ColorPrimaryAmber, TextAlignmentOptions.MidlineRight);
            promptHintText.raycastTarget = false;
            SetRectAnchors(promptHintText.rectTransform, new Vector2(0.77f, 0.12f), new Vector2(0.975f, 0.88f));

            cutsceneRoot.SetActive(false);
        }

        private bool IsPointerOverSkipButton()
        {
            if (skipButton == null || Mouse.current == null) return false;
            RectTransform rt = skipButton.GetComponent<RectTransform>();
            if (rt == null) return false;
            return RectTransformUtility.RectangleContainsScreenPoint(rt, Mouse.current.position.ReadValue(), null);
        }

        private TMP_FontAsset TryFindVcrFont()
        {
            TMP_Text existing = GetComponentInChildren<TMP_Text>(true);
            if (existing != null && existing.font != null) return existing.font;

            TMP_Text anyText = FindAnyObjectByType<TMP_Text>();
            if (anyText != null && anyText.font != null) return anyText.font;

            return TMP_Settings.defaultFontAsset;
        }

        private Image CreateUIImage(string name, Transform parent, Color color)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            Image img = obj.AddComponent<Image>();
            img.color = color;
            return img;
        }

        private TextMeshProUGUI CreateTMP(string name, Transform parent, string text, float fontSize, Color color, TextAlignmentOptions align)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
            if (vcrFont != null) tmp.font = vcrFont;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = align;
            tmp.richText = true;
            return tmp;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void StretchWithPadding(RectTransform rt, float left, float right, float bottom, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }
    }
}
