using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CradleOfLight.Core;
using CradleOfLight.Core.Audio;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Environment.Interactables;
using CradleOfLight.Player;
using CradleOfLight.Upgrades;

namespace CradleOfLight.UI.WorldMap
{
    public enum WorldMapMode
    {
        Explore = 0,
        CannonTravel = 1
    }

    /// <summary>
    /// Fullscreen Ori-inspired seamless Metroidvania World Map + Travel Cannon Selector:
    /// - Press [Tab] or [M] to open fullscreen map over deep night backdrop (no sci-fi boxes).
    /// - Press [L] to toggle the Legend panel on/off (hidden by default).
    /// - Navigate with Mouse Drag or WASD / Arrow Keys, Zoom with Scroll Wheel, press [F] to Focus Wisp, [Esc] to close.
    /// - Organic wispy Fog-of-War (Method A) hides hazards & one-way platforms until explored.
    /// - Only the LVL-03 Wind Core Boss displays a [Done] checkmark badge when defeated.
    /// - In CannonTravel mode ([F] at Travel Cannon), click any unlocked cannon on the map and press LAUNCH or [Space]/[Enter].
    /// </summary>
    public class WorldMapUI : MonoBehaviour
    {
        public static WorldMapUI Instance { get; private set; }

        [Header("Data")]
        [SerializeField] private WorldMapConfigSO mapConfig;

        [Header("Fullscreen Root & Floating Ori Header")]
        [SerializeField] private GameObject mapRootPanel;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI progressText;
        [SerializeField] private TextMeshProUGUI subtitleText;

        [Header("Map Viewport (Fullscreen Pan & Zoom)")]
        [SerializeField] private RectTransform viewportRect;
        [SerializeField] private RectTransform mapContentRect;
        [SerializeField] private RawImage darkTerrainImage;
        [SerializeField] private RawImage litTerrainImage;
        [SerializeField] private RectTransform markersContainer;
        [SerializeField] private RectTransform regionLabelsContainer;
        [SerializeField] private RectTransform playerMarkerRect;
        [SerializeField] private Image playerMarkerImage;
        [SerializeField] private RectTransform flightPathLineRect;
        [SerializeField] private Image flightPathLineImage;

        [Header("Toggleable Legend ([L] Key - Hidden by Default)")]
        [SerializeField] private GameObject legendPanel;

        [Header("Bottom Controls Strip & Hover Tooltip")]
        [SerializeField] private GameObject exploreHintsBar;
        [SerializeField] private GameObject tooltipPanel;
        [SerializeField] private TextMeshProUGUI tooltipTitleText;
        [SerializeField] private TextMeshProUGUI tooltipStatusText;

        [Header("Cannon Travel Confirm Bar")]
        [SerializeField] private GameObject cannonConfirmPanel;
        [SerializeField] private TextMeshProUGUI cannonDestinationText;
        [SerializeField] private Button launchButton;
        [SerializeField] private Button cancelCannonButton;

        [Header("Marker Prefab & Icons")]
        [SerializeField] private WorldMapMarkerUI markerPrefab;
        [SerializeField] private Sprite sacredTreeIcon;
        [SerializeField] private Sprite forgeIcon;
        [SerializeField] private Sprite cannonIcon;
        [SerializeField] private Sprite loreIcon;
        [SerializeField] private Sprite npcIcon;
        [SerializeField] private Sprite bossIcon;
        [SerializeField] private Sprite playerIcon;
        [SerializeField] private Sprite checkBadgeIcon;
        [SerializeField] private Sprite highlightRingIcon;
        [SerializeField] private TMP_FontAsset labelFont;

        [Header("Pan & Zoom Settings")]
        [SerializeField] private float minZoom = 0.75f;
        [SerializeField] private float maxZoom = 7.0f;
        [SerializeField] private float defaultExploreZoom = 1.85f;
        [SerializeField] private float defaultCannonZoom = 1.25f;
        [SerializeField] private float zoomFactorPerStep = 1.2f;
        [SerializeField] private float keyboardPanSpeed = 680f;
        [SerializeField] private float mapBasePixelsPerUnit = 2.6f;

        [Header("Fog & Visibility")]
        [Tooltip("Hide non-cannon landmarks inside unexplored clouds (default true).")]
        [SerializeField] private bool hideUnexploredMarkers = true;
        [SerializeField] private Color currentCannonRingColor = new Color(0.55f, 0.94f, 1f, 0.95f);
        [SerializeField] private Color availableCannonRingColor = new Color(1f, 0.86f, 0.36f, 0.95f);
        [SerializeField] private Color selectedCannonRingColor = new Color(0.45f, 1f, 0.72f, 1f);

        private readonly List<WorldMapMarkerUI> spawnedMarkers = new List<WorldMapMarkerUI>();
        private readonly List<GameObject> spawnedRegionLabels = new List<GameObject>();

        private WorldMapMode currentMode = WorldMapMode.Explore;
        private bool isOpen = false;
        private int openedFrame = -1;
        private bool lockedPlayerControl = false;
        private PlayerController cachedPlayer;

        // Cannon travel session state
        private TravelCannon originCannon;
        private List<CannonStationSO> availableDestinations;
        private CannonStationSO selectedDestination;
        private WorldMapMarkerUI selectedDestinationMarker;
        private WorldMapMarkerUI originCannonMarker;

        // Fog-of-War runtime texture cache
        private Texture2D runtimeLitTexture;
        private Color32[] cachedLitSourcePixels;
        private Color32[] runtimeWorkPixels;
        private float[,] fogGrid;
        private float[,] fogBlurScratch;
        private int cachedLitWidth;
        private int cachedLitHeight;

        // Pan / Zoom state
        private float currentZoom = 1.85f;
        private bool isDragging = false;
        private Vector2 lastDragMousePos;

        public bool IsOpen => isOpen;
        public WorldMapMode CurrentMode => currentMode;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (mapRootPanel != null) mapRootPanel.SetActive(false);
            if (legendPanel != null) legendPanel.SetActive(false);
            if (tooltipPanel != null) tooltipPanel.SetActive(false);
            if (cannonConfirmPanel != null) cannonConfirmPanel.SetActive(false);
            if (flightPathLineRect != null) flightPathLineRect.gameObject.SetActive(false);

            if (launchButton != null)
            {
                launchButton.onClick.RemoveAllListeners();
                launchButton.onClick.AddListener(OnConfirmCannonLaunch);
            }

            if (cancelCannonButton != null)
            {
                cancelCannonButton.onClick.RemoveAllListeners();
                cancelCannonButton.onClick.AddListener(CloseMap);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (runtimeLitTexture != null) Destroy(runtimeLitTexture);
        }

        private void Update()
        {
            if (Keyboard.current == null) return;

            if (isOpen)
            {
                if (Time.frameCount == openedFrame) return;

                if (Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    CloseMap();
                    return;
                }

                if (currentMode == WorldMapMode.Explore &&
                    (Keyboard.current.tabKey.wasPressedThisFrame || Keyboard.current.mKey.wasPressedThisFrame))
                {
                    CloseMap();
                    return;
                }

                // [L] Toggle Legend panel (hidden by default per art direction)
                if (Keyboard.current.lKey.wasPressedThisFrame && legendPanel != null)
                {
                    AudioManager.Instance?.PlayUIClick();
                    legendPanel.SetActive(!legendPanel.activeSelf);
                }

                // [F] Focus back onto Wisp (like Ori's Focus Ori key)
                if (Keyboard.current.fKey.wasPressedThisFrame)
                {
                    AudioManager.Instance?.PlayUIClick();
                    FocusOnPlayer();
                }

                // [Space] or [Enter] launches when a Cannon destination is selected
                if (currentMode == WorldMapMode.CannonTravel && selectedDestination != null &&
                    (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame))
                {
                    OnConfirmCannonLaunch();
                    return;
                }

                HandlePanAndZoom();
                AnimatePlayerMarker();
                return;
            }

            bool openPressed = Keyboard.current.tabKey.wasPressedThisFrame || Keyboard.current.mKey.wasPressedThisFrame;
            if (openPressed && CanOpenExploreMap())
            {
                OpenExploreMap();
            }
        }

        public void OpenExploreMap()
        {
            ResolveConfig();
            if (mapConfig == null)
            {
                Debug.LogWarning("[WorldMapUI] WorldMapConfigSO is not assigned! Run Tools > Cradle of Light > 1. Bake World Map first.", this);
                return;
            }

            currentMode = WorldMapMode.Explore;
            originCannon = null;
            availableDestinations = null;
            selectedDestination = null;
            selectedDestinationMarker = null;
            originCannonMarker = null;

            OpenMapInternal();
        }

        public void OpenForCannonTravel(TravelCannon origin, List<CannonStationSO> destinations)
        {
            ResolveConfig();
            if (mapConfig == null || origin == null || destinations == null || destinations.Count == 0)
            {
                Debug.LogWarning("[WorldMapUI] Cannot open Cannon Travel map: missing config or destinations.", this);
                return;
            }

            currentMode = WorldMapMode.CannonTravel;
            originCannon = origin;
            availableDestinations = destinations;
            selectedDestination = null;
            selectedDestinationMarker = null;
            originCannonMarker = null;

            OpenMapInternal();
        }

        public void CloseMap()
        {
            if (!isOpen) return;

            AudioManager.Instance?.PlayUIClick();
            isOpen = false;
            isDragging = false;
            originCannon = null;
            availableDestinations = null;
            selectedDestination = null;
            selectedDestinationMarker = null;
            originCannonMarker = null;

            if (mapRootPanel != null) mapRootPanel.SetActive(false);
            if (legendPanel != null) legendPanel.SetActive(false);
            if (tooltipPanel != null) tooltipPanel.SetActive(false);
            if (cannonConfirmPanel != null) cannonConfirmPanel.SetActive(false);
            if (flightPathLineRect != null) flightPathLineRect.gameObject.SetActive(false);

            LockPlayerControl(false);
        }

        public void ZoomIn() => SetZoom(currentZoom * zoomFactorPerStep);
        public void ZoomOut() => SetZoom(currentZoom / zoomFactorPerStep);

        public void FocusOnPlayer()
        {
            if (mapContentRect == null) return;
            if (playerMarkerRect != null && playerMarkerRect.gameObject.activeSelf)
            {
                mapContentRect.anchoredPosition = -playerMarkerRect.anchoredPosition * currentZoom;
                ClampPanPosition();
            }
            else
            {
                mapContentRect.anchoredPosition = Vector2.zero;
            }
        }

        private void OpenMapInternal()
        {
            WorldMapTracker.Instance?.TryRevealAtCurrentPlayer();

            isOpen = true;
            openedFrame = Time.frameCount;
            isDragging = false;

            AudioManager.Instance?.PlayUIClick();
            LockPlayerControl(true);

            if (mapRootPanel != null) mapRootPanel.SetActive(true);
            if (legendPanel != null) legendPanel.SetActive(false); // Always hidden until player presses [L]
            if (tooltipPanel != null) tooltipPanel.SetActive(false);
            if (flightPathLineRect != null) flightPathLineRect.gameObject.SetActive(false);

            SetupTerrainSizeAndTextures();
            RebuildFogOfWarTexture();
            UpdateHeaderAndModePanels();
            RebuildRegionLabels();
            RebuildMarkers();
            UpdatePlayerMarkerPosition();

            float startZoom = (currentMode == WorldMapMode.CannonTravel) ? defaultCannonZoom : defaultExploreZoom;
            SetZoom(startZoom);
            CenterOnInitialFocus();

            // Pre-select the only unlocked destination in CannonTravel mode for smooth 1-click / Spacebar launch
            if (currentMode == WorldMapMode.CannonTravel && availableDestinations != null && availableDestinations.Count == 1)
            {
                for (int i = 0; i < spawnedMarkers.Count; i++)
                {
                    if (spawnedMarkers[i].CannonStation != null &&
                        spawnedMarkers[i].CannonStation.cannonID == availableDestinations[0].cannonID)
                    {
                        SelectCannonDestination(spawnedMarkers[i]);
                        break;
                    }
                }
            }
        }

        private void UpdateHeaderAndModePanels()
        {
            string activeScene = SceneManager.GetActiveScene().name;
            string currentRegionTitle = "THE CRADLE OF LIGHT";
            if (mapConfig != null && mapConfig.TryGetRegion(activeScene, out MapRegionData reg) && !string.IsNullOrEmpty(reg.displayName))
            {
                currentRegionTitle = reg.displayName.ToUpperInvariant();
            }

            int exploredPct = ComputeExploredPercentage();

            if (currentMode == WorldMapMode.CannonTravel)
            {
                if (titleText != null) titleText.text = "TRAVEL CANNON";
                if (progressText != null) progressText.text = $"{exploredPct}% EXPLORED";
                if (subtitleText != null)
                {
                    subtitleText.text = "Click a glowing Travel Cannon on the map, then press LAUNCH or [SPACE]";
                    subtitleText.gameObject.SetActive(true);
                }
                if (exploreHintsBar != null) exploreHintsBar.SetActive(false);
                if (cannonConfirmPanel != null) cannonConfirmPanel.SetActive(true);
                if (cannonDestinationText != null) cannonDestinationText.text = "SELECT DESTINATION CANNON...";
                if (launchButton != null) launchButton.interactable = false;
            }
            else
            {
                if (titleText != null) titleText.text = currentRegionTitle;
                if (progressText != null) progressText.text = $"{exploredPct}% EXPLORED";
                if (subtitleText != null)
                {
                    bool windPurified = SaveManager.Instance != null &&
                                        SaveManager.Instance.WorldState != null &&
                                        SaveManager.Instance.WorldState.IsAreaPurified("AREA_Wind");
                    subtitleText.text = windPurified
                        ? "The Wind Region Has Been Purified"
                        : "The Cradle of Light: Purify the Eye of the Tempest";
                    subtitleText.gameObject.SetActive(true);
                }
                if (exploreHintsBar != null) exploreHintsBar.SetActive(true);
                if (cannonConfirmPanel != null) cannonConfirmPanel.SetActive(false);
            }
        }

        private int ComputeExploredPercentage()
        {
            if (mapConfig == null || SaveManager.Instance == null || SaveManager.Instance.WorldState == null) return 0;
            int total = Mathf.Max(1, mapConfig.totalPlayableFogCells);
            int revealed = SaveManager.Instance.WorldState.ExploredMapCells.Count;
            return Mathf.Clamp(Mathf.RoundToInt((revealed * 100f) / total), 0, 100);
        }

        private void SetupTerrainSizeAndTextures()
        {
            if (mapConfig == null || mapContentRect == null) return;

            Vector2 worldSize = mapConfig.WorldSize;
            float contentW = Mathf.Max(400f, worldSize.x * mapBasePixelsPerUnit);
            float contentH = Mathf.Max(160f, worldSize.y * mapBasePixelsPerUnit);
            mapContentRect.sizeDelta = new Vector2(contentW, contentH);

            if (darkTerrainImage != null && mapConfig.darkTerrainTexture != null)
            {
                darkTerrainImage.texture = mapConfig.darkTerrainTexture;
                darkTerrainImage.color = Color.white;
            }

            if (litTerrainImage != null && mapConfig.litTerrainTexture != null)
            {
                EnsureRuntimeLitTexture(mapConfig.litTerrainTexture);
                litTerrainImage.texture = runtimeLitTexture;
                litTerrainImage.color = Color.white;
            }
        }

        private void EnsureRuntimeLitTexture(Texture2D sourceLit)
        {
            if (sourceLit == null) return;

            if (runtimeLitTexture == null ||
                cachedLitWidth != sourceLit.width ||
                cachedLitHeight != sourceLit.height)
            {
                if (runtimeLitTexture != null) Destroy(runtimeLitTexture);

                cachedLitWidth = sourceLit.width;
                cachedLitHeight = sourceLit.height;
                cachedLitSourcePixels = sourceLit.GetPixels32();
                runtimeWorkPixels = new Color32[cachedLitSourcePixels.Length];

                runtimeLitTexture = new Texture2D(cachedLitWidth, cachedLitHeight, TextureFormat.RGBA32, false);
                // Bilinear keeps organic Ori-style soft cavern edges & wispy clouds smooth when zooming
                runtimeLitTexture.filterMode = FilterMode.Bilinear;
                runtimeLitTexture.wrapMode = TextureWrapMode.Clamp;
            }
        }

        /// <summary>
        /// Builds an organic wispy Fog-of-War mask from WorldState.ExploredMapCells (Method A).
        /// Combines blurred exploration grid with multi-octave Perlin noise so clouds dissipate
        /// with soft, hand-painted edges just like Ori, hiding traps and one-way platforms in shadow.
        /// </summary>
        private void RebuildFogOfWarTexture()
        {
            if (mapConfig == null || runtimeLitTexture == null || cachedLitSourcePixels == null) return;

            mapConfig.GetFogGridDimensions(out int gridW, out int gridH);
            if (fogGrid == null || fogGrid.GetLength(0) != gridW || fogGrid.GetLength(1) != gridH)
            {
                fogGrid = new float[gridW, gridH];
                fogBlurScratch = new float[gridW, gridH];
            }
            else
            {
                System.Array.Clear(fogGrid, 0, fogGrid.Length);
            }

            WorldState ws = SaveManager.Instance != null ? SaveManager.Instance.WorldState : null;
            if (ws != null)
            {
                foreach (string key in ws.ExploredMapCells)
                {
                    if (TryParseCellKey(key, out int gx, out int gy) &&
                        gx >= 0 && gx < gridW && gy >= 0 && gy < gridH)
                    {
                        fogGrid[gx, gy] = 1f;
                    }
                }
            }

            // Three soft Gaussian-like passes create velvety cloud borders
            BlurFogGrid(gridW, gridH);
            BlurFogGrid(gridW, gridH);
            BlurFogGrid(gridW, gridH);

            int w = cachedLitWidth;
            int h = cachedLitHeight;
            float invW = 1f / Mathf.Max(1, w);
            float invH = 1f / Mathf.Max(1, h);

            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) * invH;
                float fy = v * gridH - 0.5f;
                int y0 = Mathf.Clamp(Mathf.FloorToInt(fy), 0, gridH - 1);
                int y1 = Mathf.Clamp(y0 + 1, 0, gridH - 1);
                float ty = Mathf.Clamp01(fy - y0);

                int rowOffset = y * w;
                float ny1 = y * 0.045f + 7.3f;
                float ny2 = y * 0.11f + 19.1f;

                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) * invW;
                    float fx = u * gridW - 0.5f;
                    int x0 = Mathf.Clamp(Mathf.FloorToInt(fx), 0, gridW - 1);
                    int x1 = Mathf.Clamp(x0 + 1, 0, gridW - 1);
                    float tx = Mathf.Clamp01(fx - x0);

                    float c00 = fogGrid[x0, y0];
                    float c10 = fogGrid[x1, y0];
                    float c01 = fogGrid[x0, y1];
                    float c11 = fogGrid[x1, y1];
                    float fogVal = Mathf.Lerp(Mathf.Lerp(c00, c10, tx), Mathf.Lerp(c01, c11, tx), ty);

                    // Perturb the cloud boundary with 2-octave Perlin noise for organic misty wisps
                    float cloudNoise = Mathf.PerlinNoise(x * 0.045f + 3.1f, ny1) * 0.65f
                                     + Mathf.PerlinNoise(x * 0.11f + 11.7f, ny2) * 0.35f;
                    float wispyFog = fogVal + (cloudNoise - 0.5f) * 0.24f;
                    float alphaFactor = Mathf.Clamp01((wispyFog - 0.14f) / 0.42f);

                    Color32 src = cachedLitSourcePixels[rowOffset + x];
                    src.a = (byte)Mathf.RoundToInt(src.a * alphaFactor);
                    runtimeWorkPixels[rowOffset + x] = src;
                }
            }

            runtimeLitTexture.SetPixels32(runtimeWorkPixels);
            runtimeLitTexture.Apply(false, false);
        }

        private void BlurFogGrid(int gridW, int gridH)
        {
            for (int y = 0; y < gridH; y++)
            {
                for (int x = 0; x < gridW; x++)
                {
                    float sum = 0f;
                    float weightSum = 0f;
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        int ny = y + dy;
                        if (ny < 0 || ny >= gridH) continue;
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx;
                            if (nx < 0 || nx >= gridW) continue;
                            float w = (dx == 0 && dy == 0) ? 4f : ((dx == 0 || dy == 0) ? 2f : 1f);
                            sum += fogGrid[nx, ny] * w;
                            weightSum += w;
                        }
                    }
                    fogBlurScratch[x, y] = sum / weightSum;
                }
            }

            System.Array.Copy(fogBlurScratch, fogGrid, gridW * gridH);
        }

        private float SampleFogAtGlobalPos(Vector2 globalPos)
        {
            if (fogGrid == null || mapConfig == null) return 1f;

            Vector2 uv = mapConfig.GlobalWorldToUV(globalPos);
            int gridW = fogGrid.GetLength(0);
            int gridH = fogGrid.GetLength(1);
            int gx = Mathf.Clamp(Mathf.FloorToInt(uv.x * gridW), 0, gridW - 1);
            int gy = Mathf.Clamp(Mathf.FloorToInt(uv.y * gridH), 0, gridH - 1);
            return fogGrid[gx, gy];
        }

        private void RebuildRegionLabels()
        {
            for (int i = 0; i < spawnedRegionLabels.Count; i++)
            {
                if (spawnedRegionLabels[i] != null) Destroy(spawnedRegionLabels[i]);
            }
            spawnedRegionLabels.Clear();

            if (regionLabelsContainer == null || mapConfig == null || mapConfig.regions == null) return;

            for (int i = 0; i < mapConfig.regions.Count; i++)
            {
                MapRegionData reg = mapConfig.regions[i];
                if (reg == null) continue;

                GameObject go = new GameObject($"RegionLabel_{reg.sceneName}", typeof(RectTransform), typeof(TextMeshProUGUI));
                go.transform.SetParent(regionLabelsContainer, false);

                RectTransform rt = go.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(300f, 28f);

                Vector2 topCenterGlobal = new Vector2(
                    reg.bakedWorldOffset.x + reg.bakedSceneBounds.x + reg.bakedSceneBounds.width * 0.5f,
                    reg.bakedWorldOffset.y + reg.bakedSceneBounds.yMax + 4.5f
                );
                rt.anchoredPosition = GlobalWorldToMapLocalPos(topCenterGlobal);

                TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
                tmp.text = reg.displayName.ToUpperInvariant();
                tmp.fontSize = 13f;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = new Color(0.82f, 0.88f, 0.94f, 0.68f);
                tmp.raycastTarget = false;
                if (labelFont != null) tmp.font = labelFont;

                spawnedRegionLabels.Add(go);
            }
        }

        private void RebuildMarkers()
        {
            for (int i = 0; i < spawnedMarkers.Count; i++)
            {
                if (spawnedMarkers[i] != null) Destroy(spawnedMarkers[i].gameObject);
            }
            spawnedMarkers.Clear();

            if (markersContainer == null || mapConfig == null || mapConfig.markers == null) return;

            WorldState ws = SaveManager.Instance != null ? SaveManager.Instance.WorldState : null;
            GameSaveData saveData = SaveManager.Instance != null ? SaveManager.Instance.CurrentData : null;

            for (int i = 0; i < mapConfig.markers.Count; i++)
            {
                MapMarkerData data = mapConfig.markers[i];
                if (data == null) continue;

                // Never display the LVL-01 tutorial dark core as a Boss marker
                if (data.markerType == MapMarkerType.Boss &&
                    string.Equals(data.markerID, "AREA_Tutorial", System.StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                Vector2 globalPos = mapConfig.SceneToGlobalWorld(data.sceneName, data.scenePosition);
                bool isExplored = SampleFogAtGlobalPos(globalPos) >= 0.16f;

                EvaluateMarkerVisualState(
                    data,
                    ws,
                    saveData,
                    out Sprite icon,
                    out bool showCheck,
                    out Color tint,
                    out string statusText,
                    out bool isCannonOrigin,
                    out bool isAvailableDestination,
                    out CannonStationSO matchedStation
                );

                // In CannonTravel mode, always show origin & all unlocked destinations clearly
                bool forceVisible = isCannonOrigin || isAvailableDestination || showCheck;
                if (hideUnexploredMarkers && !isExplored && !forceVisible)
                {
                    continue;
                }

                WorldMapMarkerUI marker = CreateMarkerInstance();
                if (marker == null) continue;

                marker.RectTransform.anchoredPosition = GlobalWorldToMapLocalPos(globalPos);

                bool clickable = (currentMode == WorldMapMode.CannonTravel && isAvailableDestination);
                bool pulse = (currentMode == WorldMapMode.CannonTravel && (isCannonOrigin || isAvailableDestination));
                Color ringColor = isCannonOrigin ? currentCannonRingColor : availableCannonRingColor;

                marker.Setup(
                    data,
                    icon,
                    checkBadgeIcon,
                    showCheck,
                    tint,
                    data.displayName,
                    statusText,
                    clickable,
                    pulse,
                    ringColor,
                    matchedStation,
                    HandleMarkerClicked,
                    HandleMarkerHoverEnter,
                    HandleMarkerHoverExit
                );

                if (isCannonOrigin) originCannonMarker = marker;
                spawnedMarkers.Add(marker);
            }
        }

        private void EvaluateMarkerVisualState(
            MapMarkerData data,
            WorldState ws,
            GameSaveData saveData,
            out Sprite icon,
            out bool showCheck,
            out Color tint,
            out string statusText,
            out bool isCannonOrigin,
            out bool isAvailableDestination,
            out CannonStationSO matchedStation)
        {
            icon = null;
            showCheck = false; // Per team art direction: ONLY LVL-03 Wind Core Boss gets the [Done] checkmark badge
            tint = Color.white;
            statusText = string.Empty;
            isCannonOrigin = false;
            isAvailableDestination = false;
            matchedStation = data.cannonStation;

            switch (data.markerType)
            {
                case MapMarkerType.SacredTree:
                    icon = sacredTreeIcon;
                    statusText = "Sanctuary Landmark";
                    break;

                case MapMarkerType.Forge:
                    icon = forgeIcon;
                    bool boranRescuedForForge = saveData != null && saveData.rescuedNPCIDs != null && saveData.rescuedNPCIDs.Contains("NPC_Boran");
                    tint = boranRescuedForForge ? Color.white : new Color(0.62f, 0.64f, 0.7f, 0.88f);
                    statusText = boranRescuedForForge ? "Forge Lit - Upgrades Available" : "Forge Cold - Rescue Boran in LVL-02";
                    break;

                case MapMarkerType.TravelCannon:
                    icon = cannonIcon;
                    bool unlocked = ws != null && ws.IsCannonUnlocked(data.markerID);
                    tint = unlocked ? Color.white : new Color(0.55f, 0.58f, 0.64f, 0.82f);
                    statusText = unlocked ? "Fast-Travel Unlocked" : "Locked";

                    if (currentMode == WorldMapMode.CannonTravel)
                    {
                        if (originCannon != null && originCannon.StationID == data.markerID)
                        {
                            isCannonOrigin = true;
                            statusText = "Current Station (You Are Here)";
                            tint = Color.white;
                        }
                        else if (availableDestinations != null)
                        {
                            for (int d = 0; d < availableDestinations.Count; d++)
                            {
                                if (availableDestinations[d] != null && availableDestinations[d].cannonID == data.markerID)
                                {
                                    isAvailableDestination = true;
                                    matchedStation = availableDestinations[d];
                                    statusText = "Click to Select Destination";
                                    tint = Color.white;
                                    break;
                                }
                            }
                        }
                    }
                    break;

                case MapMarkerType.LoreStele:
                    icon = loreIcon;
                    bool collected = false;
                    if (int.TryParse(data.markerID, out int fragID))
                    {
                        collected = (CodexManager.Instance != null && CodexManager.Instance.IsUnlocked(fragID)) ||
                                    (saveData != null && saveData.collectedMemoryFragmentIDs != null && saveData.collectedMemoryFragmentIDs.Contains(fragID));
                    }
                    tint = collected ? new Color(0.65f, 0.72f, 0.8f, 0.75f) : Color.white;
                    statusText = collected ? "Memory Recorded in Codex" : "Unread Memory Stele";
                    break;

                case MapMarkerType.ImportantNPC:
                    icon = npcIcon;
                    bool rescued = saveData != null && saveData.rescuedNPCIDs != null && saveData.rescuedNPCIDs.Contains(data.markerID);
                    bool missed = saveData != null && saveData.missedNPCIDs != null && saveData.missedNPCIDs.Contains(data.markerID);
                    if (rescued)
                    {
                        statusText = "Rescued - Returned to The Cradle";
                        tint = new Color(0.68f, 0.82f, 0.74f, 0.75f);
                    }
                    else if (missed)
                    {
                        statusText = "Missed";
                        tint = new Color(0.5f, 0.5f, 0.56f, 0.7f);
                    }
                    else
                    {
                        statusText = "Trapped - Needs Rescue";
                    }
                    break;

                case MapMarkerType.Boss:
                    icon = bossIcon;
                    bool isWindBoss = string.Equals(data.markerID, "AREA_Wind", System.StringComparison.OrdinalIgnoreCase);
                    bool defeated = ws != null && ws.IsAreaPurified(data.markerID);
                    showCheck = isWindBoss && defeated; // ONLY LVL-03 Wind Core Boss displays [Done] badge
                    tint = defeated ? new Color(0.72f, 0.82f, 0.78f, 0.92f) : Color.white;
                    statusText = defeated ? "Defeated & Purified [Done]" : "Boss: Eye of the Tempest";
                    break;
            }
        }

        private WorldMapMarkerUI CreateMarkerInstance()
        {
            if (markerPrefab != null)
            {
                return Instantiate(markerPrefab, markersContainer);
            }

            GameObject root = new GameObject("MapMarker", typeof(RectTransform), typeof(Button));
            root.transform.SetParent(markersContainer, false);
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(26f, 26f);

            GameObject ringObj = new GameObject("Ring", typeof(RectTransform), typeof(Image));
            ringObj.transform.SetParent(root.transform, false);
            RectTransform ringRt = ringObj.GetComponent<RectTransform>();
            ringRt.anchorMin = new Vector2(0.5f, 0.5f);
            ringRt.anchorMax = new Vector2(0.5f, 0.5f);
            ringRt.sizeDelta = new Vector2(38f, 38f);
            Image ringImg = ringObj.GetComponent<Image>();
            ringImg.sprite = highlightRingIcon;
            ringImg.preserveAspect = true;
            ringImg.raycastTarget = false;

            GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(root.transform, false);
            RectTransform iconRt = iconObj.GetComponent<RectTransform>();
            iconRt.anchorMin = Vector2.zero;
            iconRt.anchorMax = Vector2.one;
            iconRt.offsetMin = Vector2.zero;
            iconRt.offsetMax = Vector2.zero;
            Image iconImg = iconObj.GetComponent<Image>();

            GameObject chkObj = new GameObject("CheckBadge", typeof(RectTransform), typeof(Image));
            chkObj.transform.SetParent(root.transform, false);
            RectTransform chkRt = chkObj.GetComponent<RectTransform>();
            chkRt.anchorMin = new Vector2(1f, 1f);
            chkRt.anchorMax = new Vector2(1f, 1f);
            chkRt.anchoredPosition = new Vector2(3f, 3f);
            chkRt.sizeDelta = new Vector2(15f, 15f);
            Image chkImg = chkObj.GetComponent<Image>();
            chkImg.raycastTarget = false;

            Button btn = root.GetComponent<Button>();
            btn.targetGraphic = iconImg;

            WorldMapMarkerUI ui = root.AddComponent<WorldMapMarkerUI>();
            ui.InitializeRefs(iconImg, chkImg, ringImg, btn);
            return ui;
        }

        private void HandleMarkerClicked(WorldMapMarkerUI clicked)
        {
            if (currentMode != WorldMapMode.CannonTravel || clicked == null || clicked.CannonStation == null) return;
            AudioManager.Instance?.PlayUIClick();
            SelectCannonDestination(clicked);
        }

        private void SelectCannonDestination(WorldMapMarkerUI targetMarker)
        {
            if (selectedDestinationMarker != null)
            {
                selectedDestinationMarker.SetSelected(false, selectedCannonRingColor);
            }

            selectedDestinationMarker = targetMarker;
            selectedDestination = targetMarker != null ? targetMarker.CannonStation : null;

            if (selectedDestinationMarker != null)
            {
                selectedDestinationMarker.SetSelected(true, selectedCannonRingColor);
            }

            if (cannonDestinationText != null)
            {
                cannonDestinationText.text = selectedDestination != null
                    ? $"DESTINATION: {selectedDestination.displayName.ToUpperInvariant()}"
                    : "SELECT DESTINATION CANNON...";
            }

            if (launchButton != null)
            {
                launchButton.interactable = selectedDestination != null;
            }

            UpdateFlightPathLine();
        }

        private void UpdateFlightPathLine()
        {
            if (flightPathLineRect == null) return;

            if (originCannonMarker == null || selectedDestinationMarker == null)
            {
                flightPathLineRect.gameObject.SetActive(false);
                return;
            }

            Vector2 startPos = originCannonMarker.RectTransform.anchoredPosition;
            Vector2 endPos = selectedDestinationMarker.RectTransform.anchoredPosition;
            Vector2 delta = endPos - startPos;
            float dist = delta.magnitude;
            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;

            flightPathLineRect.gameObject.SetActive(true);
            flightPathLineRect.anchoredPosition = (startPos + endPos) * 0.5f;
            flightPathLineRect.sizeDelta = new Vector2(dist, 3f);
            flightPathLineRect.localRotation = Quaternion.Euler(0f, 0f, angle);

            if (flightPathLineImage != null)
            {
                flightPathLineImage.color = selectedCannonRingColor;
            }
        }

        private void OnConfirmCannonLaunch()
        {
            if (currentMode != WorldMapMode.CannonTravel || originCannon == null || selectedDestination == null) return;

            AudioManager.Instance?.PlayUIClick();

            TravelCannon origin = originCannon;
            CannonStationSO dest = selectedDestination;

            isOpen = false;
            isDragging = false;
            originCannon = null;
            availableDestinations = null;
            selectedDestination = null;
            selectedDestinationMarker = null;
            originCannonMarker = null;
            lockedPlayerControl = false;

            if (mapRootPanel != null) mapRootPanel.SetActive(false);
            if (legendPanel != null) legendPanel.SetActive(false);
            if (tooltipPanel != null) tooltipPanel.SetActive(false);
            if (cannonConfirmPanel != null) cannonConfirmPanel.SetActive(false);
            if (flightPathLineRect != null) flightPathLineRect.gameObject.SetActive(false);

            CannonNetworkManager.Instance?.StartCannonTravel(origin, dest);
        }

        private void HandleMarkerHoverEnter(WorldMapMarkerUI marker)
        {
            if (marker == null || tooltipPanel == null) return;
            tooltipPanel.SetActive(true);
            if (tooltipTitleText != null) tooltipTitleText.text = marker.TooltipTitle;
            if (tooltipStatusText != null) tooltipStatusText.text = marker.TooltipStatus;
        }

        private void HandleMarkerHoverExit(WorldMapMarkerUI marker)
        {
            if (tooltipPanel != null) tooltipPanel.SetActive(false);
        }

        private void UpdatePlayerMarkerPosition()
        {
            if (playerMarkerRect == null) return;

            if (playerMarkerImage != null && playerIcon != null)
            {
                playerMarkerImage.sprite = playerIcon;
            }

            if (WorldMapTracker.Instance != null &&
                WorldMapTracker.Instance.TryGetPlayerGlobalPosition(out Vector2 globalPos, out _))
            {
                playerMarkerRect.gameObject.SetActive(true);
                playerMarkerRect.anchoredPosition = GlobalWorldToMapLocalPos(globalPos);
            }
            else
            {
                playerMarkerRect.gameObject.SetActive(false);
            }
        }

        private void AnimatePlayerMarker()
        {
            if (playerMarkerRect == null || !playerMarkerRect.gameObject.activeSelf) return;
            float pulse = 1.0f + 0.14f * Mathf.Sin(Time.unscaledTime * 5f);
            playerMarkerRect.localScale = Vector3.one * pulse;
        }

        private void HandlePanAndZoom()
        {
            if (mapContentRect == null) return;

            // Keyboard WASD / Arrow Key navigation (like Ori's Navigate controls)
            if (Keyboard.current != null)
            {
                Vector2 move = Vector2.zero;
                if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) move.x += 1f;
                if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) move.x -= 1f;
                if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) move.y -= 1f;
                if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) move.y += 1f;

                if (move.sqrMagnitude > 0.01f)
                {
                    mapContentRect.anchoredPosition += move.normalized * (keyboardPanSpeed * Time.unscaledDeltaTime);
                    ClampPanPosition();
                }

                // Keyboard Zoom (+ / - or Q / E)
                if (Keyboard.current.equalsKey.wasPressedThisFrame || Keyboard.current.numpadPlusKey.wasPressedThisFrame) ZoomIn();
                if (Keyboard.current.minusKey.wasPressedThisFrame || Keyboard.current.numpadMinusKey.wasPressedThisFrame) ZoomOut();
            }

            if (Mouse.current == null) return;

            // Mouse Scroll Wheel Zoom (proportional multiplicative step -> smooth up to 7x!)
            float scrollY = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Abs(scrollY) > 0.01f)
            {
                if (scrollY > 0f) ZoomIn();
                else ZoomOut();
            }

            // Mouse Drag Pan
            if (Mouse.current.leftButton.wasPressedThisFrame)
            {
                if (!IsPointerOverSelectableButton())
                {
                    isDragging = true;
                    lastDragMousePos = Mouse.current.position.ReadValue();
                }
            }
            else if (Mouse.current.leftButton.wasReleasedThisFrame)
            {
                isDragging = false;
            }

            if (isDragging && Mouse.current.leftButton.isPressed)
            {
                Vector2 curPos = Mouse.current.position.ReadValue();
                Vector2 delta = curPos - lastDragMousePos;
                lastDragMousePos = curPos;

                Canvas canvas = GetComponentInParent<Canvas>();
                float scaleFactor = (canvas != null && canvas.scaleFactor > 0.01f) ? canvas.scaleFactor : 1f;
                mapContentRect.anchoredPosition += delta / scaleFactor;
                ClampPanPosition();
            }
        }

        private bool IsPointerOverSelectableButton()
        {
            if (EventSystem.current == null || Mouse.current == null) return false;
            PointerEventData ped = new PointerEventData(EventSystem.current)
            {
                position = Mouse.current.position.ReadValue()
            };
            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(ped, results);
            for (int i = 0; i < results.Count; i++)
            {
                Button btn = results[i].gameObject.GetComponentInParent<Button>();
                if (btn != null && btn.interactable) return true;
            }
            return false;
        }

        private void SetZoom(float targetZoom)
        {
            currentZoom = Mathf.Clamp(targetZoom, minZoom, maxZoom);
            if (mapContentRect != null)
            {
                mapContentRect.localScale = Vector3.one * currentZoom;
                ClampPanPosition();
            }
        }

        private void CenterOnInitialFocus()
        {
            if (mapContentRect == null) return;

            if (currentMode == WorldMapMode.CannonTravel)
            {
                mapContentRect.anchoredPosition = Vector2.zero;
                ClampPanPosition();
                return;
            }

            FocusOnPlayer();
        }

        private void ClampPanPosition()
        {
            if (viewportRect == null || mapContentRect == null) return;

            Vector2 scaledContent = mapContentRect.sizeDelta * currentZoom;
            Vector2 viewSize = viewportRect.rect.size;

            float maxOffsetX = Mathf.Max(200f, (scaledContent.x - viewSize.x) * 0.5f + 220f);
            float maxOffsetY = Mathf.Max(140f, (scaledContent.y - viewSize.y) * 0.5f + 160f);

            Vector2 pos = mapContentRect.anchoredPosition;
            pos.x = Mathf.Clamp(pos.x, -maxOffsetX, maxOffsetX);
            pos.y = Mathf.Clamp(pos.y, -maxOffsetY, maxOffsetY);
            mapContentRect.anchoredPosition = pos;
        }

        private Vector2 GlobalWorldToMapLocalPos(Vector2 globalPos)
        {
            if (mapConfig == null || mapContentRect == null) return Vector2.zero;
            Vector2 uv = mapConfig.GlobalWorldToUV(globalPos);
            Vector2 size = mapContentRect.sizeDelta;
            return new Vector2((uv.x - 0.5f) * size.x, (uv.y - 0.5f) * size.y);
        }

        private void ResolveConfig()
        {
            if (mapConfig == null && WorldMapTracker.Instance != null)
            {
                mapConfig = WorldMapTracker.Instance.MapConfig;
            }
        }

        private bool CanOpenExploreMap()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Gameplay) return false;
            if (DialogueUI.Instance != null && DialogueUI.Instance.IsShowingDialogue) return false;
            if (ForgeShopUI.Instance != null && ForgeShopUI.Instance.IsOpen) return false;
            if (CannonSelectUI.Instance != null && CannonSelectUI.Instance.IsOpen) return false;
            return true;
        }

        private void LockPlayerControl(bool locked)
        {
            if (cachedPlayer == null) cachedPlayer = FindAnyObjectByType<PlayerController>();
            if (cachedPlayer == null) return;

            if (locked && cachedPlayer.IsControlEnabled)
            {
                cachedPlayer.SetControlEnabled(false);
                lockedPlayerControl = true;
            }
            else if (!locked && lockedPlayerControl)
            {
                cachedPlayer.SetControlEnabled(true);
                lockedPlayerControl = false;
            }
        }

        private static bool TryParseCellKey(string key, out int gx, out int gy)
        {
            gx = 0;
            gy = 0;
            if (string.IsNullOrEmpty(key)) return false;
            int comma = key.IndexOf(',');
            if (comma <= 0 || comma >= key.Length - 1) return false;
            return int.TryParse(key.Substring(0, comma), out gx) &&
                   int.TryParse(key.Substring(comma + 1), out gy);
        }
    }
}
