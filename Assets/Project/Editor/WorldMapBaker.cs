#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using CradleOfLight.Enemies.Base;
using CradleOfLight.Environment.Hazards;
using CradleOfLight.Environment.Interactables;
using CradleOfLight.NPC;
using CradleOfLight.UI.WorldMap;
using CradleOfLight.Upgrades;

namespace CradleOfLight.EditorTools
{
    /// <summary>
    /// Ori-inspired organic World Map Baker &amp; Fullscreen Prefab Builder:
    /// 1) Bake World Map: reads real Tilemap geometry, portal connections (X + elevation Y),
    ///    and landmarks across all configured scenes, rendering painted multi-biome Ori-style
    ///    organic cave maps where solid walls melt into deep void black and traps/one-ways stay hidden in shadow.
    /// 2) Build WorldMapCanvas: builds the frameless fullscreen Ori-style UI with floating top title,
    ///    bottom keycap hints ([WASD/DRAG] Navigate, [SCROLL] Zoom, [F] Focus Wisp, [L] Legend, [ESC] Back),
    ///    and [L]-toggleable Legend panel, then attaches to GameManager.prefab.
    /// </summary>
    public static class WorldMapBaker
    {
        private const string ConfigAssetPath = "Assets/Project/ScriptableObjects/UI/WorldMapConfig.asset";
        private const string MapArtDir = "Assets/Project/Art/UI/WorldMap";
        private const string DarkTerrainPath = "Assets/Project/Art/UI/WorldMap/WorldMap_Terrain_Dark.png";
        private const string LitTerrainPath = "Assets/Project/Art/UI/WorldMap/WorldMap_Terrain_Lit.png";
        private const string MapIconsDir = "Assets/Project/Art/UI/MapIcons";
        private const string WorldMapPrefabPath = "Assets/Project/Prefabs/UI/WorldMapCanvas.prefab";
        private const string GameManagerPrefabPath = "Assets/Project/Prefabs/Core/GameManager.prefab";
        private const string VcrFontGuid = "2d4c1c486ddcd624ab6de9867f976044";

        private enum TileKind : byte
        {
            Empty = 0,
            CavernAir = 1,
            Solid = 2,
            Platform = 3,
            Hazard = 4
        }

        private struct BiomePalette
        {
            public Color airDeep;
            public Color airGlow;
            public Color wallInner;
            public Color wallRimFloor;
            public Color wallRimSide;
            public Color platformCol;
            public Color hazardCol;
        }

        private class PortalRecord
        {
            public Vector2 position;
            public string targetScene;
            public Vector2 targetSpawn;
        }

        private class ScannedRegion
        {
            public MapRegionData config;
            public int regionIndex;
            public Dictionary<Vector2Int, TileKind> tiles = new Dictionary<Vector2Int, TileKind>();
            public List<PortalRecord> portals = new List<PortalRecord>();
            public List<MapMarkerData> markers = new List<MapMarkerData>();
            public int minX = int.MaxValue, maxX = int.MinValue;
            public int minY = int.MaxValue, maxY = int.MinValue;
        }

        [MenuItem("Tools/Cradle of Light/1. Bake World Map (Terrain + Landmarks)")]
        public static void BakeWorldMap()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            string previousScenePath = SceneManager.GetActiveScene().path;

            try
            {
                WorldMapConfigSO config = LoadOrCreateConfig();
                if (config.pixelsPerTile < 3) config.pixelsPerTile = 3; // Smooth organic Ori-style cave edges
                EnsureMapIconImportSettings();

                List<ScannedRegion> scanned = new List<ScannedRegion>();
                for (int i = 0; i < config.regions.Count; i++)
                {
                    MapRegionData reg = config.regions[i];
                    if (reg == null || string.IsNullOrEmpty(reg.sceneAssetPath)) continue;
                    if (!File.Exists(reg.sceneAssetPath))
                    {
                        Debug.LogWarning($"[WorldMapBaker] Scene file not found: {reg.sceneAssetPath}");
                        continue;
                    }

                    EditorUtility.DisplayProgressBar(
                        "Baking Ori-Style World Map",
                        $"Scanning {reg.displayName} ({reg.sceneName})...",
                        (float)i / Mathf.Max(1, config.regions.Count)
                    );

                    ScannedRegion sr = ScanScene(reg);
                    sr.regionIndex = i;
                    scanned.Add(sr);
                }

                if (scanned.Count == 0)
                {
                    Debug.LogError("[WorldMapBaker] No valid scenes found to bake!");
                    return;
                }

                ComputeSeamlessRegionOffsets(scanned);

                int globalMinX = int.MaxValue, globalMaxX = int.MinValue;
                int globalMinY = int.MaxValue, globalMaxY = int.MinValue;

                config.markers.Clear();
                for (int i = 0; i < scanned.Count; i++)
                {
                    ScannedRegion sr = scanned[i];
                    int ox = Mathf.RoundToInt(sr.config.bakedWorldOffset.x);
                    int oy = Mathf.RoundToInt(sr.config.bakedWorldOffset.y);

                    if (sr.minX <= sr.maxX)
                    {
                        globalMinX = Mathf.Min(globalMinX, sr.minX + ox);
                        globalMaxX = Mathf.Max(globalMaxX, sr.maxX + ox);
                        globalMinY = Mathf.Min(globalMinY, sr.minY + oy);
                        globalMaxY = Mathf.Max(globalMaxY, sr.maxY + oy);
                    }

                    for (int m = 0; m < sr.markers.Count; m++)
                    {
                        config.markers.Add(sr.markers[m]);
                    }
                }

                int pad = Mathf.Max(6, config.worldPadding);
                globalMinX -= pad;
                globalMaxX += pad;
                globalMinY -= pad;
                globalMaxY += pad;

                config.worldMin = new Vector2(globalMinX, globalMinY);
                config.worldMax = new Vector2(globalMaxX + 1, globalMaxY + 1);

                EditorUtility.DisplayProgressBar("Baking Ori-Style World Map", "Painting organic biome terrain textures...", 0.82f);
                RenderAndSaveOriTerrainTextures(config, scanned, globalMinX, globalMinY, globalMaxX, globalMaxY);

                EditorUtility.SetDirty(config);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Debug.Log(
                    $"[WorldMapBaker] Ori-style Bake complete! Regions: {scanned.Count}, Markers: {config.markers.Count}, " +
                    $"Playable Fog Cells: {config.totalPlayableFogCells}, Bounds: X[{globalMinX}..{globalMaxX}] Y[{globalMinY}..{globalMaxY}]."
                );
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                if (!string.IsNullOrEmpty(previousScenePath) && File.Exists(previousScenePath))
                {
                    EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
                }
            }
        }

        [MenuItem("Tools/Cradle of Light/2. Build WorldMapCanvas & Attach to GameManager")]
        public static void BuildWorldMapCanvasAndAttach()
        {
            WorldMapConfigSO config = AssetDatabase.LoadAssetAtPath<WorldMapConfigSO>(ConfigAssetPath);
            if (config == null || config.darkTerrainTexture == null || config.litTerrainTexture == null)
            {
                bool bakeNow = EditorUtility.DisplayDialog(
                    "World Map Not Baked Yet",
                    "WorldMapConfig.asset or terrain textures were not found yet.\nRun '1. Bake World Map' automatically first?",
                    "Yes, Bake & Build",
                    "Cancel"
                );
                if (!bakeNow) return;
                BakeWorldMap();
                config = AssetDatabase.LoadAssetAtPath<WorldMapConfigSO>(ConfigAssetPath);
            }

            EnsureMapIconImportSettings();
            TMP_FontAsset vcrFont = LoadVcrFont();

            Sprite iconTree = LoadIconSprite("Icon_Map_SacredTree.png");
            Sprite iconForge = LoadIconSprite("Icon_Map_Forge.png");
            Sprite iconCannon = LoadIconSprite("Icon_Map_Cannon.png");
            Sprite iconLore = LoadIconSprite("Icon_Map_Lore.png");
            Sprite iconNpc = LoadIconSprite("Icon_Map_NPC.png");
            Sprite iconBoss = LoadIconSprite("Icon_Map_Boss.png");
            Sprite iconPlayer = LoadIconSprite("Icon_Map_Player.png");
            Sprite iconCheck = LoadIconSprite("Icon_Map_Check.png");
            Sprite iconRing = LoadIconSprite("Icon_Map_Ring.png");

            EnsureDirectory("Assets/Project/Prefabs/UI");

            GameObject canvasObj = new GameObject("WorldMapCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            try
            {
                Canvas canvas = canvasObj.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 35;

                CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;

                WorldMapUI mapUI = canvasObj.AddComponent<WorldMapUI>();

                // Fullscreen Ori-style deep night backdrop (NO sci-fi boxes or borders!)
                GameObject rootPanel = CreateUIObject("MapRootPanel", canvasObj.transform);
                StretchFull(rootPanel.GetComponent<RectTransform>());
                Image rootBg = rootPanel.AddComponent<Image>();
                rootBg.color = new Color(0.016f, 0.022f, 0.035f, 0.97f);

                // Fullscreen Map Viewport (100% of screen)
                GameObject viewport = CreateUIObject("Viewport", rootPanel.transform);
                RectTransform vpRt = viewport.GetComponent<RectTransform>();
                StretchFull(vpRt);
                viewport.AddComponent<RectMask2D>();

                // MapContent (pans & zooms smoothly inside fullscreen viewport)
                GameObject mapContent = CreateUIObject("MapContent", viewport.transform);
                RectTransform contentRt = mapContent.GetComponent<RectTransform>();
                contentRt.anchorMin = new Vector2(0.5f, 0.5f);
                contentRt.anchorMax = new Vector2(0.5f, 0.5f);
                contentRt.sizeDelta = new Vector2(1500f, 320f);

                // Layer 1: Dark shrouded cave silhouette
                GameObject darkObj = CreateUIObject("DarkTerrain", mapContent.transform);
                StretchFull(darkObj.GetComponent<RectTransform>());
                RawImage darkRaw = darkObj.AddComponent<RawImage>();
                darkRaw.raycastTarget = false;

                // Layer 2: Organic Ori-style lit painted terrain (masked by wispy Fog of War)
                GameObject litObj = CreateUIObject("LitTerrain", mapContent.transform);
                StretchFull(litObj.GetComponent<RectTransform>());
                RawImage litRaw = litObj.AddComponent<RawImage>();
                litRaw.raycastTarget = false;

                // Layer 3: Cannon Flight Path Line
                GameObject flightLineObj = CreateUIObject("FlightPathLine", mapContent.transform);
                RectTransform flightRt = flightLineObj.GetComponent<RectTransform>();
                flightRt.anchorMin = new Vector2(0.5f, 0.5f);
                flightRt.anchorMax = new Vector2(0.5f, 0.5f);
                flightRt.sizeDelta = new Vector2(100f, 3f);
                Image flightImg = flightLineObj.AddComponent<Image>();
                flightImg.color = new Color(0.45f, 1f, 0.72f, 0.92f);
                flightImg.raycastTarget = false;
                flightLineObj.SetActive(false);

                // Layer 4: Subtle Region Labels floating above each biome
                GameObject labelsContainer = CreateUIObject("RegionLabels", mapContent.transform);
                StretchFull(labelsContainer.GetComponent<RectTransform>());

                // Layer 5: Interactive Landmarks / Markers
                GameObject markersContainer = CreateUIObject("MarkersContainer", mapContent.transform);
                StretchFull(markersContainer.GetComponent<RectTransform>());

                // Layer 6: Live Glowing Wisp Marker
                GameObject playerObj = CreateUIObject("PlayerMarker", mapContent.transform);
                RectTransform playerRt = playerObj.GetComponent<RectTransform>();
                playerRt.anchorMin = new Vector2(0.5f, 0.5f);
                playerRt.anchorMax = new Vector2(0.5f, 0.5f);
                playerRt.sizeDelta = new Vector2(26f, 26f);
                Image playerImg = playerObj.AddComponent<Image>();
                playerImg.sprite = iconPlayer;
                playerImg.preserveAspect = true;
                playerImg.raycastTarget = false;

                // ===== FLOATING ORI-STYLE TOP HEADER (No box!) =====
                GameObject topHeader = CreateUIObject("TopHeaderFloating", rootPanel.transform);
                RectTransform thRt = topHeader.GetComponent<RectTransform>();
                thRt.anchorMin = new Vector2(0.5f, 1f);
                thRt.anchorMax = new Vector2(0.5f, 1f);
                thRt.pivot = new Vector2(0.5f, 1f);
                thRt.anchoredPosition = new Vector2(0f, -26f);
                thRt.sizeDelta = new Vector2(1100f, 128f);

                TextMeshProUGUI titleTmp = CreateTMP("RegionTitleText", topHeader.transform, "THE CRADLE OF LIGHT", 44f, new Color(0.96f, 0.98f, 1f, 1f), TextAlignmentOptions.Center, vcrFont);
                titleTmp.rectTransform.anchorMin = new Vector2(0.5f, 1f);
                titleTmp.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                titleTmp.rectTransform.pivot = new Vector2(0.5f, 1f);
                titleTmp.rectTransform.anchoredPosition = new Vector2(0f, 0f);
                titleTmp.rectTransform.sizeDelta = new Vector2(1050f, 54f);
                AddSoftShadow(titleTmp.gameObject);

                TextMeshProUGUI progTmp = CreateTMP("ProgressText", topHeader.transform, "0% EXPLORED", 20f, new Color(0.84f, 0.9f, 0.96f, 0.92f), TextAlignmentOptions.Center, vcrFont);
                progTmp.rectTransform.anchorMin = new Vector2(0.5f, 1f);
                progTmp.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                progTmp.rectTransform.pivot = new Vector2(0.5f, 1f);
                progTmp.rectTransform.anchoredPosition = new Vector2(0f, -54f);
                progTmp.rectTransform.sizeDelta = new Vector2(600f, 28f);
                AddSoftShadow(progTmp.gameObject);

                TextMeshProUGUI subTmp = CreateTMP("ObjectiveSubtitleText", topHeader.transform, "The Cradle of Light: Purify the Eye of the Tempest", 18f, new Color(0.95f, 0.78f, 0.34f, 0.95f), TextAlignmentOptions.Center, vcrFont);
                subTmp.rectTransform.anchorMin = new Vector2(0.5f, 1f);
                subTmp.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                subTmp.rectTransform.pivot = new Vector2(0.5f, 1f);
                subTmp.rectTransform.anchoredPosition = new Vector2(0f, -86f);
                subTmp.rectTransform.sizeDelta = new Vector2(1050f, 30f);
                AddSoftShadow(subTmp.gameObject);

                // ===== FLOATING ORI-STYLE BOTTOM CONTROLS STRIP (No box!) =====
                GameObject hintsBar = CreateUIObject("BottomControlsStrip", rootPanel.transform);
                RectTransform hbRt = hintsBar.GetComponent<RectTransform>();
                hbRt.anchorMin = new Vector2(0.5f, 0f);
                hbRt.anchorMax = new Vector2(0.5f, 0f);
                hbRt.pivot = new Vector2(0.5f, 0f);
                hbRt.anchoredPosition = new Vector2(0f, 24f);
                hbRt.sizeDelta = new Vector2(1420f, 44f);
                HorizontalLayoutGroup hbLayout = hintsBar.AddComponent<HorizontalLayoutGroup>();
                hbLayout.spacing = 42f;
                hbLayout.childAlignment = TextAnchor.MiddleCenter;
                hbLayout.childControlWidth = false;
                hbLayout.childControlHeight = false;
                hbLayout.childForceExpandWidth = false;
                hbLayout.childForceExpandHeight = false;

                CreateOriKeyHint(hintsBar.transform, "WASD / DRAG", "Navigate", 250f, vcrFont);
                CreateOriKeyHint(hintsBar.transform, "SCROLL", "Zoom", 165f, vcrFont);
                CreateOriKeyHint(hintsBar.transform, "F", "Focus Wisp", 185f, vcrFont);
                CreateOriKeyHint(hintsBar.transform, "L", "Legend", 150f, vcrFont);
                CreateOriKeyHint(hintsBar.transform, "ESC", "Back", 135f, vcrFont);

                // ===== TOGGLEABLE LEGEND PANEL ([L] Key - Hidden by Default!) =====
                GameObject legendPanel = CreateUIObject("LegendPanel", rootPanel.transform);
                RectTransform legPanelRt = legendPanel.GetComponent<RectTransform>();
                legPanelRt.anchorMin = new Vector2(0f, 0f);
                legPanelRt.anchorMax = new Vector2(0f, 0f);
                legPanelRt.pivot = new Vector2(0f, 0f);
                legPanelRt.anchoredPosition = new Vector2(36f, 88f);
                legPanelRt.sizeDelta = new Vector2(280f, 360f);
                Image legBg = legendPanel.AddComponent<Image>();
                legBg.color = new Color(0.04f, 0.06f, 0.09f, 0.88f);

                TextMeshProUGUI legHeader = CreateTMP("LegendHeader", legendPanel.transform, "LEGEND  [L]", 20f, new Color(0.95f, 0.82f, 0.46f, 1f), TextAlignmentOptions.Left, vcrFont);
                legHeader.rectTransform.anchorMin = new Vector2(0f, 1f);
                legHeader.rectTransform.anchorMax = new Vector2(1f, 1f);
                legHeader.rectTransform.pivot = new Vector2(0.5f, 1f);
                legHeader.rectTransform.anchoredPosition = new Vector2(0f, -12f);
                legHeader.rectTransform.offsetMin = new Vector2(18f, -42f);
                legHeader.rectTransform.offsetMax = new Vector2(-14f, -12f);

                GameObject legList = CreateUIObject("LegendItems", legendPanel.transform);
                RectTransform legListRt = legList.GetComponent<RectTransform>();
                legListRt.anchorMin = Vector2.zero;
                legListRt.anchorMax = Vector2.one;
                legListRt.offsetMin = new Vector2(18f, 14f);
                legListRt.offsetMax = new Vector2(-14f, -48f);
                VerticalLayoutGroup legVLayout = legList.AddComponent<VerticalLayoutGroup>();
                legVLayout.spacing = 8f;
                legVLayout.childAlignment = TextAnchor.UpperLeft;
                legVLayout.childControlWidth = false;
                legVLayout.childControlHeight = false;
                legVLayout.childForceExpandWidth = false;
                legVLayout.childForceExpandHeight = false;

                CreateLegendRow(legList.transform, iconPlayer, "Wisp (You)", vcrFont);
                CreateLegendRow(legList.transform, iconTree, "Sacred Tree", vcrFont);
                CreateLegendRow(legList.transform, iconForge, "Boran's Forge", vcrFont);
                CreateLegendRow(legList.transform, iconCannon, "Travel Cannon", vcrFont);
                CreateLegendRow(legList.transform, iconLore, "Memory Stele", vcrFont);
                CreateLegendRow(legList.transform, iconNpc, "Important NPC", vcrFont);
                CreateLegendRow(legList.transform, iconBoss, "Wind Core Boss", vcrFont);
                CreateLegendRow(legList.transform, iconCheck, "Boss Defeated", vcrFont);
                legendPanel.SetActive(false);

                // ===== HOVER TOOLTIP (Clean dark floating pill, bottom-right) =====
                GameObject tooltip = CreateUIObject("TooltipPanel", rootPanel.transform);
                RectTransform tipRt = tooltip.GetComponent<RectTransform>();
                tipRt.anchorMin = new Vector2(1f, 0f);
                tipRt.anchorMax = new Vector2(1f, 0f);
                tipRt.pivot = new Vector2(1f, 0f);
                tipRt.anchoredPosition = new Vector2(-36f, 88f);
                tipRt.sizeDelta = new Vector2(430f, 76f);
                Image tipBg = tooltip.AddComponent<Image>();
                tipBg.color = new Color(0.04f, 0.06f, 0.09f, 0.9f);
                tipBg.raycastTarget = false;

                TextMeshProUGUI tipTitle = CreateTMP("TooltipTitle", tooltip.transform, "Landmark", 20f, new Color(0.96f, 0.84f, 0.46f, 1f), TextAlignmentOptions.Left, vcrFont);
                tipTitle.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                tipTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
                tipTitle.rectTransform.offsetMin = new Vector2(16f, 0f);
                tipTitle.rectTransform.offsetMax = new Vector2(-16f, -6f);

                TextMeshProUGUI tipStatus = CreateTMP("TooltipStatus", tooltip.transform, "Status", 16f, new Color(0.84f, 0.9f, 0.96f, 1f), TextAlignmentOptions.Left, vcrFont);
                tipStatus.rectTransform.anchorMin = new Vector2(0f, 0f);
                tipStatus.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                tipStatus.rectTransform.offsetMin = new Vector2(16f, 6f);
                tipStatus.rectTransform.offsetMax = new Vector2(-16f, 0f);
                tooltip.SetActive(false);

                // ===== CANNON TRAVEL CONFIRM BAR (Bottom-center floating bar in CannonTravel mode) =====
                GameObject cannonPanel = CreateUIObject("CannonConfirmPanel", rootPanel.transform);
                RectTransform cpRt = cannonPanel.GetComponent<RectTransform>();
                cpRt.anchorMin = new Vector2(0.5f, 0f);
                cpRt.anchorMax = new Vector2(0.5f, 0f);
                cpRt.pivot = new Vector2(0.5f, 0f);
                cpRt.anchoredPosition = new Vector2(0f, 22f);
                cpRt.sizeDelta = new Vector2(880f, 68f);
                Image cpBg = cannonPanel.AddComponent<Image>();
                cpBg.color = new Color(0.04f, 0.08f, 0.12f, 0.9f);

                TextMeshProUGUI destTmp = CreateTMP("DestinationText", cannonPanel.transform, "SELECT DESTINATION CANNON...", 20f, new Color(0.96f, 0.98f, 1f, 1f), TextAlignmentOptions.Left, vcrFont);
                destTmp.rectTransform.anchorMin = new Vector2(0f, 0f);
                destTmp.rectTransform.anchorMax = new Vector2(0f, 1f);
                destTmp.rectTransform.pivot = new Vector2(0f, 0.5f);
                destTmp.rectTransform.anchoredPosition = new Vector2(22f, 0f);
                destTmp.rectTransform.sizeDelta = new Vector2(500f, 0f);
                destTmp.textWrappingMode = TextWrappingModes.Normal;

                Button launchBtn = CreateStyledButton("Btn_Launch", cannonPanel.transform, "LAUNCH", new Vector2(160f, 46f), new Color(0.12f, 0.52f, 0.38f, 1f), vcrFont);
                RectTransform launchRt = launchBtn.GetComponent<RectTransform>();
                launchRt.anchorMin = new Vector2(1f, 0.5f);
                launchRt.anchorMax = new Vector2(1f, 0.5f);
                launchRt.pivot = new Vector2(1f, 0.5f);
                launchRt.anchoredPosition = new Vector2(-176f, 0f);

                Button cancelBtn = CreateStyledButton("Btn_CancelCannon", cannonPanel.transform, "BACK [ESC]", new Vector2(150f, 46f), new Color(0.24f, 0.26f, 0.32f, 0.92f), vcrFont);
                RectTransform cancelRt = cancelBtn.GetComponent<RectTransform>();
                cancelRt.anchorMin = new Vector2(1f, 0.5f);
                cancelRt.anchorMax = new Vector2(1f, 0.5f);
                cancelRt.pivot = new Vector2(1f, 0.5f);
                cancelRt.anchoredPosition = new Vector2(-14f, 0f);
                cannonPanel.SetActive(false);

                // Wire all serialized references on WorldMapUI
                SerializedObject so = new SerializedObject(mapUI);
                so.FindProperty("mapConfig").objectReferenceValue = config;
                so.FindProperty("mapRootPanel").objectReferenceValue = rootPanel;
                so.FindProperty("titleText").objectReferenceValue = titleTmp;
                so.FindProperty("progressText").objectReferenceValue = progTmp;
                so.FindProperty("subtitleText").objectReferenceValue = subTmp;
                so.FindProperty("viewportRect").objectReferenceValue = vpRt;
                so.FindProperty("mapContentRect").objectReferenceValue = contentRt;
                so.FindProperty("darkTerrainImage").objectReferenceValue = darkRaw;
                so.FindProperty("litTerrainImage").objectReferenceValue = litRaw;
                so.FindProperty("markersContainer").objectReferenceValue = markersContainer.GetComponent<RectTransform>();
                so.FindProperty("regionLabelsContainer").objectReferenceValue = labelsContainer.GetComponent<RectTransform>();
                so.FindProperty("playerMarkerRect").objectReferenceValue = playerRt;
                so.FindProperty("playerMarkerImage").objectReferenceValue = playerImg;
                so.FindProperty("flightPathLineRect").objectReferenceValue = flightRt;
                so.FindProperty("flightPathLineImage").objectReferenceValue = flightImg;
                so.FindProperty("legendPanel").objectReferenceValue = legendPanel;
                so.FindProperty("exploreHintsBar").objectReferenceValue = hintsBar;
                so.FindProperty("tooltipPanel").objectReferenceValue = tooltip;
                so.FindProperty("tooltipTitleText").objectReferenceValue = tipTitle;
                so.FindProperty("tooltipStatusText").objectReferenceValue = tipStatus;
                so.FindProperty("cannonConfirmPanel").objectReferenceValue = cannonPanel;
                so.FindProperty("cannonDestinationText").objectReferenceValue = destTmp;
                so.FindProperty("launchButton").objectReferenceValue = launchBtn;
                so.FindProperty("cancelCannonButton").objectReferenceValue = cancelBtn;
                so.FindProperty("sacredTreeIcon").objectReferenceValue = iconTree;
                so.FindProperty("forgeIcon").objectReferenceValue = iconForge;
                so.FindProperty("cannonIcon").objectReferenceValue = iconCannon;
                so.FindProperty("loreIcon").objectReferenceValue = iconLore;
                so.FindProperty("npcIcon").objectReferenceValue = iconNpc;
                so.FindProperty("bossIcon").objectReferenceValue = iconBoss;
                so.FindProperty("playerIcon").objectReferenceValue = iconPlayer;
                so.FindProperty("checkBadgeIcon").objectReferenceValue = iconCheck;
                so.FindProperty("highlightRingIcon").objectReferenceValue = iconRing;
                so.FindProperty("labelFont").objectReferenceValue = vcrFont;
                so.ApplyModifiedPropertiesWithoutUndo();

                rootPanel.SetActive(false);

                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(canvasObj, WorldMapPrefabPath);
                AttachToGameManagerPrefab(savedPrefab, config);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                EditorGUIUtility.PingObject(savedPrefab);

                Debug.Log($"[WorldMapBaker] Built Ori-style fullscreen {WorldMapPrefabPath} and attached to {GameManagerPrefabPath}!");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvasObj);
            }
        }

        private static void AttachToGameManagerPrefab(GameObject worldMapPrefab, WorldMapConfigSO config)
        {
            if (worldMapPrefab == null || !File.Exists(GameManagerPrefabPath))
            {
                Debug.LogWarning($"[WorldMapBaker] Could not locate {GameManagerPrefabPath}.");
                return;
            }

            GameObject gmRoot = PrefabUtility.LoadPrefabContents(GameManagerPrefabPath);
            try
            {
                WorldMapTracker tracker = gmRoot.GetComponent<WorldMapTracker>();
                if (tracker == null) tracker = gmRoot.AddComponent<WorldMapTracker>();
                SerializedObject trackerSO = new SerializedObject(tracker);
                trackerSO.FindProperty("mapConfig").objectReferenceValue = config;
                trackerSO.ApplyModifiedPropertiesWithoutUndo();

                Transform existing = gmRoot.transform.Find("WorldMapCanvas");
                if (existing != null)
                {
                    UnityEngine.Object.DestroyImmediate(existing.gameObject);
                }

                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(worldMapPrefab, gmRoot.transform);
                inst.name = "WorldMapCanvas";

                PrefabUtility.SaveAsPrefabAsset(gmRoot, GameManagerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(gmRoot);
            }
        }

        private static WorldMapConfigSO LoadOrCreateConfig()
        {
            EnsureDirectory("Assets/Project/ScriptableObjects/UI");
            WorldMapConfigSO config = AssetDatabase.LoadAssetAtPath<WorldMapConfigSO>(ConfigAssetPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<WorldMapConfigSO>();
                AssetDatabase.CreateAsset(config, ConfigAssetPath);
            }

            if (config.regions == null || config.regions.Count == 0)
            {
                config.regions = new List<MapRegionData>
                {
                    new MapRegionData
                    {
                        sceneName = "LVL01_AwakeningHollow",
                        sceneAssetPath = "Assets/Project/Scenes/LVL01_AwakeningHollow.unity",
                        displayName = "Awakening Hollow",
                        autoStitchToPrevious = false,
                        manualWorldOffset = Vector2.zero
                    },
                    new MapRegionData
                    {
                        sceneName = "AREA02_TheCradle_Hub",
                        sceneAssetPath = "Assets/Project/Scenes/AREA02_TheCradle_Hub.unity",
                        displayName = "The Cradle (Hub)",
                        autoStitchToPrevious = true,
                        manualWorldOffset = Vector2.zero
                    },
                    new MapRegionData
                    {
                        sceneName = "LVL02_WhisperingCaverns",
                        sceneAssetPath = "Assets/Project/Scenes/LVL02_WhisperingCaverns.unity",
                        displayName = "Whispering Caverns",
                        autoStitchToPrevious = true,
                        manualWorldOffset = Vector2.zero
                    },
                    new MapRegionData
                    {
                        sceneName = "LVL03_EyeOfTheTempest",
                        sceneAssetPath = "Assets/Project/Scenes/LVL03_EyeOfTheTempest.unity",
                        displayName = "Eye of the Tempest",
                        autoStitchToPrevious = true,
                        manualWorldOffset = Vector2.zero
                    }
                };
            }

            return config;
        }

        private static ScannedRegion ScanScene(MapRegionData region)
        {
            EditorSceneManager.OpenScene(region.sceneAssetPath, OpenSceneMode.Single);
            ScannedRegion sr = new ScannedRegion { config = region };

            int groundLayer = LayerMask.NameToLayer("Ground");
            int oneWayLayer = LayerMask.NameToLayer("OneWayPlatform");
            int hazardLayer = LayerMask.NameToLayer("Hazard");

            Tilemap[] tilemaps = UnityEngine.Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (Tilemap tm in tilemaps)
            {
                if (tm == null) continue;
                string n = tm.gameObject.name.ToLowerInvariant();
                if (n.Contains("background") || n.Contains("bg") || n.Contains("decor") || n.Contains("parallax") || n.Contains("wallbg"))
                {
                    continue;
                }

                int layer = tm.gameObject.layer;
                bool hasCollider = tm.GetComponent<TilemapCollider2D>() != null;

                TileKind kind;
                if (layer == oneWayLayer || n.Contains("oneway") || n.Contains("platform"))
                {
                    kind = TileKind.Platform;
                }
                else if (layer == hazardLayer || n.Contains("spike") || n.Contains("hazard") || n.Contains("abyss"))
                {
                    kind = TileKind.Hazard;
                }
                else if (layer == groundLayer || hasCollider || n.Contains("ground") || n.Contains("wall") || n.Contains("terrain"))
                {
                    kind = TileKind.Solid;
                }
                else
                {
                    continue;
                }

                tm.CompressBounds();
                BoundsInt cb = tm.cellBounds;
                for (int y = cb.yMin; y < cb.yMax; y++)
                {
                    for (int x = cb.xMin; x < cb.xMax; x++)
                    {
                        Vector3Int cell = new Vector3Int(x, y, 0);
                        if (!tm.HasTile(cell)) continue;

                        Vector3 worldCenter = tm.GetCellCenterWorld(cell);
                        int wx = Mathf.FloorToInt(worldCenter.x);
                        int wy = Mathf.FloorToInt(worldCenter.y);
                        Vector2Int key = new Vector2Int(wx, wy);

                        if (!sr.tiles.TryGetValue(key, out TileKind existing) || kind == TileKind.Solid || existing == TileKind.Empty)
                        {
                            sr.tiles[key] = kind;
                        }

                        if (wx < sr.minX) sr.minX = wx;
                        if (wx > sr.maxX) sr.maxX = wx;
                        if (wy < sr.minY) sr.minY = wy;
                        if (wy > sr.maxY) sr.maxY = wy;
                    }
                }
            }

            DarkSpikes[] spikes = UnityEngine.Object.FindObjectsByType<DarkSpikes>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var sp in spikes)
            {
                Collider2D col = sp.GetComponent<Collider2D>();
                if (col != null) StampBoundsAsKind(sr, col.bounds, TileKind.Hazard, overwriteSolid: false);
            }

            DarkAbyss[] abysses = UnityEngine.Object.FindObjectsByType<DarkAbyss>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var ab in abysses)
            {
                Collider2D col = ab.GetComponent<Collider2D>();
                if (col != null) StampBoundsAsKind(sr, col.bounds, TileKind.Hazard, overwriteSolid: false);
            }

            ScenePortalTrigger[] portals = UnityEngine.Object.FindObjectsByType<ScenePortalTrigger>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var p in portals)
            {
                SerializedObject pso = new SerializedObject(p);
                string targetScene = pso.FindProperty("targetSceneName")?.stringValue ?? string.Empty;
                Vector3 targetSpawn = pso.FindProperty("targetSpawnPosition")?.vector3Value ?? Vector3.zero;
                sr.portals.Add(new PortalRecord
                {
                    position = p.transform.position,
                    targetScene = targetScene,
                    targetSpawn = new Vector2(targetSpawn.x, targetSpawn.y)
                });
            }

            // Landmarks
            SacredTreeNPC[] trees = UnityEngine.Object.FindObjectsByType<SacredTreeNPC>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var tree in trees)
            {
                sr.markers.Add(new MapMarkerData
                {
                    markerType = MapMarkerType.SacredTree,
                    markerID = "LANDMARK_SacredTree",
                    displayName = "Sacred Tree of Light",
                    sceneName = region.sceneName,
                    scenePosition = tree.transform.position
                });
            }

            BoranNPC[] borans = UnityEngine.Object.FindObjectsByType<BoranNPC>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var boran in borans)
            {
                SerializedObject bso = new SerializedObject(boran);
                bool isForge = bso.FindProperty("isForgeStation")?.boolValue ?? false;
                string npcId = bso.FindProperty("npcID")?.stringValue;
                if (string.IsNullOrEmpty(npcId)) npcId = "NPC_Boran";

                sr.markers.Add(new MapMarkerData
                {
                    markerType = isForge ? MapMarkerType.Forge : MapMarkerType.ImportantNPC,
                    markerID = isForge ? "LANDMARK_Forge" : npcId,
                    displayName = isForge ? "Boran's Forge" : "Blacksmith Boran",
                    sceneName = region.sceneName,
                    scenePosition = boran.transform.position
                });
            }

            TravelCannon[] cannons = UnityEngine.Object.FindObjectsByType<TravelCannon>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var cannon in cannons)
            {
                SerializedObject cso = new SerializedObject(cannon);
                CannonStationSO station = cso.FindProperty("stationData")?.objectReferenceValue as CannonStationSO;
                string cid = station != null ? station.cannonID : cannon.gameObject.name;
                string cname = station != null && !string.IsNullOrEmpty(station.displayName) ? station.displayName : "Travel Cannon";

                sr.markers.Add(new MapMarkerData
                {
                    markerType = MapMarkerType.TravelCannon,
                    markerID = cid,
                    displayName = cname,
                    sceneName = region.sceneName,
                    scenePosition = cannon.transform.position,
                    cannonStation = station
                });
            }

            LoreStele[] steles = UnityEngine.Object.FindObjectsByType<LoreStele>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var stele in steles)
            {
                SerializedObject lso = new SerializedObject(stele);
                int fragId = lso.FindProperty("fragmentID")?.intValue ?? 0;
                MemoryFragmentSO fallback = lso.FindProperty("fallbackFragment")?.objectReferenceValue as MemoryFragmentSO;
                string title = fallback != null && !string.IsNullOrEmpty(fallback.title)
                    ? $"Lore: {fallback.title}"
                    : $"Memory Stele #{fragId:00}";

                sr.markers.Add(new MapMarkerData
                {
                    markerType = MapMarkerType.LoreStele,
                    markerID = fragId.ToString(),
                    displayName = title,
                    sceneName = region.sceneName,
                    scenePosition = stele.transform.position
                });
            }

            // Bosses: EXCLUDE TutorialDarkCore (AREA_Tutorial); only register real Bosses (LVL-03 Wind Core Boss)
            bool foundWindBoss = false;
            BossBase[] bosses = UnityEngine.Object.FindObjectsByType<BossBase>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var boss in bosses)
            {
                SerializedObject bso = new SerializedObject(boss);
                string areaId = bso.FindProperty("areaID")?.stringValue ?? string.Empty;
                if (string.IsNullOrEmpty(areaId)) continue;
                if (string.Equals(areaId, "AREA_Tutorial", StringComparison.OrdinalIgnoreCase)) continue;

                if (string.Equals(areaId, "AREA_Wind", StringComparison.OrdinalIgnoreCase)) foundWindBoss = true;

                sr.markers.Add(new MapMarkerData
                {
                    markerType = MapMarkerType.Boss,
                    markerID = areaId,
                    displayName = areaId == "AREA_Wind" ? "Boss: Wind Core" : $"Boss: {boss.gameObject.name}",
                    sceneName = region.sceneName,
                    scenePosition = boss.transform.position
                });
            }

            if (!foundWindBoss && string.Equals(region.sceneName, "LVL03_EyeOfTheTempest", StringComparison.OrdinalIgnoreCase))
            {
                Transform[] allTransforms = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var tr in allTransforms)
                {
                    if (tr.name.IndexOf("WindCoreBoss", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        sr.markers.Add(new MapMarkerData
                        {
                            markerType = MapMarkerType.Boss,
                            markerID = "AREA_Wind",
                            displayName = "Boss: Wind Core",
                            sceneName = region.sceneName,
                            scenePosition = tr.position
                        });
                        break;
                    }
                }
            }

            if (sr.minX <= sr.maxX)
            {
                sr.config.bakedSceneBounds = new Rect(sr.minX, sr.minY, sr.maxX - sr.minX + 1, sr.maxY - sr.minY + 1);
            }

            return sr;
        }

        private static void StampBoundsAsKind(ScannedRegion sr, Bounds b, TileKind kind, bool overwriteSolid)
        {
            int x0 = Mathf.FloorToInt(b.min.x);
            int x1 = Mathf.FloorToInt(b.max.x);
            int y0 = Mathf.FloorToInt(b.min.y);
            int y1 = Mathf.FloorToInt(b.max.y);

            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    Vector2Int key = new Vector2Int(x, y);
                    if (!overwriteSolid && sr.tiles.TryGetValue(key, out TileKind existing) && existing == TileKind.Solid)
                    {
                        continue;
                    }
                    sr.tiles[key] = kind;
                }
            }
        }

        private static void ComputeSeamlessRegionOffsets(List<ScannedRegion> scanned)
        {
            for (int i = 0; i < scanned.Count; i++)
            {
                ScannedRegion curr = scanned[i];
                if (i == 0 || !curr.config.autoStitchToPrevious)
                {
                    curr.config.bakedWorldOffset = curr.config.manualWorldOffset;
                    continue;
                }

                ScannedRegion prev = scanned[i - 1];
                Vector2 prevOffset = prev.config.bakedWorldOffset;

                PortalRecord forwardPortal = null;
                for (int p = 0; p < prev.portals.Count; p++)
                {
                    if (string.Equals(prev.portals[p].targetScene, curr.config.sceneName, StringComparison.OrdinalIgnoreCase))
                    {
                        forwardPortal = prev.portals[p];
                        break;
                    }
                }

                PortalRecord reversePortal = null;
                if (forwardPortal == null)
                {
                    for (int p = 0; p < curr.portals.Count; p++)
                    {
                        if (string.Equals(curr.portals[p].targetScene, prev.config.sceneName, StringComparison.OrdinalIgnoreCase))
                        {
                            reversePortal = curr.portals[p];
                            break;
                        }
                    }
                }

                float desiredY;
                float prevRightEdgeGlobal = prevOffset.x + prev.maxX;
                float seamGap = 2f;

                if (forwardPortal != null)
                {
                    float prevPortalGlobalY = prevOffset.y + forwardPortal.position.y;
                    desiredY = prevPortalGlobalY - forwardPortal.targetSpawn.y;
                }
                else if (reversePortal != null)
                {
                    float prevSpawnGlobalY = prevOffset.y + reversePortal.targetSpawn.y;
                    desiredY = prevSpawnGlobalY - reversePortal.position.y;
                }
                else
                {
                    desiredY = prevOffset.y;
                }

                float desiredX = prevRightEdgeGlobal + seamGap - curr.minX;
                curr.config.bakedWorldOffset = new Vector2(desiredX, desiredY) + curr.config.manualWorldOffset;
            }
        }

        private static BiomePalette GetBiomePalette(string sceneName, int index)
        {
            if (sceneName.IndexOf("Hub", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                // The Cradle (Hub): Luminous turquoise sanctuary with warm moss/gold tones
                return new BiomePalette
                {
                    airDeep      = new Color(0.11f, 0.24f, 0.29f, 0.96f),
                    airGlow      = new Color(0.22f, 0.45f, 0.48f, 0.98f),
                    wallInner    = new Color(0.06f, 0.12f, 0.15f, 0.94f),
                    wallRimFloor = new Color(0.62f, 0.93f, 0.86f, 1.00f),
                    wallRimSide  = new Color(0.32f, 0.62f, 0.66f, 0.96f),
                    platformCol  = new Color(0.58f, 0.95f, 0.78f, 0.95f),
                    hazardCol    = new Color(0.86f, 0.34f, 0.48f, 0.92f)
                };
            }
            if (sceneName.IndexOf("LVL02", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                // Whispering Caverns: Warm ancient amber/earth tones (like Ori's warm ochre caves!)
                return new BiomePalette
                {
                    airDeep      = new Color(0.22f, 0.16f, 0.12f, 0.96f),
                    airGlow      = new Color(0.40f, 0.30f, 0.21f, 0.98f),
                    wallInner    = new Color(0.12f, 0.08f, 0.06f, 0.94f),
                    wallRimFloor = new Color(0.84f, 0.68f, 0.46f, 1.00f),
                    wallRimSide  = new Color(0.54f, 0.41f, 0.28f, 0.96f),
                    platformCol  = new Color(0.76f, 0.86f, 0.56f, 0.95f),
                    hazardCol    = new Color(0.88f, 0.32f, 0.42f, 0.92f)
                };
            }
            if (sceneName.IndexOf("LVL03", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                // Eye of the Tempest: High stormy indigo-slate cliffs & pale wind highlights
                return new BiomePalette
                {
                    airDeep      = new Color(0.13f, 0.17f, 0.28f, 0.96f),
                    airGlow      = new Color(0.24f, 0.33f, 0.50f, 0.98f),
                    wallInner    = new Color(0.07f, 0.09f, 0.15f, 0.94f),
                    wallRimFloor = new Color(0.68f, 0.80f, 0.96f, 1.00f),
                    wallRimSide  = new Color(0.38f, 0.50f, 0.70f, 0.96f),
                    platformCol  = new Color(0.56f, 0.92f, 0.86f, 0.95f),
                    hazardCol    = new Color(0.90f, 0.34f, 0.54f, 0.92f)
                };
            }

            // Default / LVL01 Awakening Hollow: Ancient mossy teal-forest stone
            return new BiomePalette
            {
                airDeep      = new Color(0.11f, 0.21f, 0.20f, 0.96f),
                airGlow      = new Color(0.21f, 0.38f, 0.34f, 0.98f),
                wallInner    = new Color(0.06f, 0.11f, 0.10f, 0.94f),
                wallRimFloor = new Color(0.54f, 0.82f, 0.70f, 1.00f),
                wallRimSide  = new Color(0.30f, 0.52f, 0.46f, 0.96f),
                platformCol  = new Color(0.54f, 0.90f, 0.74f, 0.95f),
                hazardCol    = new Color(0.86f, 0.34f, 0.48f, 0.92f)
            };
        }

        /// <summary>
        /// Renders Ori-inspired organic painted cave maps:
        /// - Deep exterior rock smoothly fades into void black (no boxy outer rectangles!).
        /// - Playable cave chambers feature warm/cool per-biome painted gradients and subtle landmark glow.
        /// - Dark unexplored texture strictly hides all Hazards and OneWay platforms, showing only faint misty cavern silhouettes.
        /// </summary>
        private static void RenderAndSaveOriTerrainTextures(
            WorldMapConfigSO config,
            List<ScannedRegion> scanned,
            int globalMinX,
            int globalMinY,
            int globalMaxX,
            int globalMaxY)
        {
            int gridW = globalMaxX - globalMinX + 1;
            int gridH = globalMaxY - globalMinY + 1;
            TileKind[,] worldGrid = new TileKind[gridW, gridH];
            int[,] regionMap = new int[gridW, gridH];
            float[,] skyFadeMap = new float[gridW, gridH]; // 1.0 = normal cave air, 0..1 = fading open-sky air (Hub/cliffs)
            for (int y = 0; y < gridH; y++)
                for (int x = 0; x < gridW; x++)
                {
                    regionMap[x, y] = -1;
                    skyFadeMap[x, y] = 1f;
                }

            List<Vector2> warmGlowPoints = new List<Vector2>();

            for (int i = 0; i < scanned.Count; i++)
            {
                ScannedRegion sr = scanned[i];
                int ox = Mathf.RoundToInt(sr.config.bakedWorldOffset.x);
                int oy = Mathf.RoundToInt(sr.config.bakedWorldOffset.y);

                foreach (var kv in sr.tiles)
                {
                    int gx = kv.Key.x + ox - globalMinX;
                    int gy = kv.Key.y + oy - globalMinY;
                    if (gx >= 0 && gx < gridW && gy >= 0 && gy < gridH)
                    {
                        worldGrid[gx, gy] = kv.Value;
                        regionMap[gx, gy] = i;
                    }
                }

                // Collect warm sanctuary glow points (Sacred Tree & Forge) like Ori's glowing Wellspring Glades!
                for (int m = 0; m < sr.markers.Count; m++)
                {
                    if (sr.markers[m].markerType == MapMarkerType.SacredTree || sr.markers[m].markerType == MapMarkerType.Forge)
                    {
                        Vector2 gp = sr.markers[m].scenePosition + sr.config.bakedWorldOffset;
                        warmGlowPoints.Add(new Vector2(gp.x - globalMinX, gp.y - globalMinY));
                    }
                }

                // Carve playable CavernAir between floor & ceiling of each column
                int rMinX = Mathf.Max(0, sr.minX + ox - globalMinX);
                int rMaxX = Mathf.Min(gridW - 1, sr.maxX + ox - globalMinX);
                int rMinY = Mathf.Max(0, sr.minY + oy - globalMinY);
                int rMaxY = Mathf.Min(gridH - 1, sr.maxY + oy - globalMinY);

                for (int x = rMinX; x <= rMaxX; x++)
                {
                    int lowSolid = -1, highSolid = -1;
                    for (int y = rMinY; y <= rMaxY; y++)
                    {
                        if (worldGrid[x, y] == TileKind.Solid || worldGrid[x, y] == TileKind.Platform || worldGrid[x, y] == TileKind.Hazard)
                        {
                            if (lowSolid < 0) lowSolid = y;
                            highSolid = y;
                        }
                    }

                    bool hasIndoorAir = false;
                    if (lowSolid >= 0 && highSolid > lowSolid)
                    {
                        for (int y = lowSolid; y <= highSolid; y++)
                        {
                            if (worldGrid[x, y] == TileKind.Empty)
                            {
                                worldGrid[x, y] = TileKind.CavernAir;
                                regionMap[x, y] = i;
                                skyFadeMap[x, y] = 1f;
                                hasIndoorAir = true;
                            }
                        }
                    }

                    // Open-sky outdoor pass ONLY for columns without a ceiling (e.g. Hub Sacred Tree & Forge glade):
                    // Adds a soft fading open-sky canopy above exposed outdoor ground without adding sky above indoor cave roofs.
                    if (!hasIndoorAir && highSolid >= 0 && highSolid + 1 < gridH && worldGrid[x, highSolid + 1] == TileKind.Empty)
                    {
                        const int openSkyHeight = 8;
                        for (int step = 1; step <= openSkyHeight; step++)
                        {
                            int sy = highSolid + step;
                            if (sy >= gridH || worldGrid[x, sy] != TileKind.Empty) break;
                            worldGrid[x, sy] = TileKind.CavernAir;
                            regionMap[x, sy] = i;
                            float t = 1f - ((float)(step - 1) / openSkyHeight);
                            skyFadeMap[x, sy] = t * t;
                        }
                    }
                }
            }

            // Carve subtle glowing passage tunnels across region portal seams so the continent looks naturally connected
            for (int i = 1; i < scanned.Count; i++)
            {
                ScannedRegion prev = scanned[i - 1];
                ScannedRegion curr = scanned[i];
                PortalRecord fwd = null;
                for (int p = 0; p < prev.portals.Count; p++)
                {
                    if (string.Equals(prev.portals[p].targetScene, curr.config.sceneName, StringComparison.OrdinalIgnoreCase))
                    {
                        fwd = prev.portals[p];
                        break;
                    }
                }
                if (fwd == null) continue;

                Vector2 p0 = prev.config.bakedWorldOffset + fwd.position;
                Vector2 p1 = curr.config.bakedWorldOffset + fwd.targetSpawn;
                int xStart = Mathf.Clamp(Mathf.RoundToInt(Mathf.Min(p0.x, p1.x) - globalMinX), 1, gridW - 2);
                int xEnd   = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(p0.x, p1.x) - globalMinX), 1, gridW - 2);
                int yMid   = Mathf.Clamp(Mathf.RoundToInt((p0.y + p1.y) * 0.5f - globalMinY), 2, gridH - 3);

                for (int x = xStart; x <= xEnd; x++)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        if (worldGrid[x, yMid + dy] == TileKind.Empty)
                        {
                            worldGrid[x, yMid + dy] = TileKind.CavernAir;
                            regionMap[x, yMid + dy] = (x - xStart < (xEnd - xStart) / 2) ? (i - 1) : i;
                        }
                    }
                }
            }

            // Count playable fog cells so exploration % is grounded in actual playable cave area
            int fogCS = Mathf.Max(1, config.fogCellSize);
            HashSet<long> playableFogSet = new HashSet<long>();
            for (int gy = 0; gy < gridH; gy++)
            {
                for (int gx = 0; gx < gridW; gx++)
                {
                    TileKind k = worldGrid[gx, gy];
                    if (k == TileKind.CavernAir || k == TileKind.Platform || k == TileKind.Hazard)
                    {
                        int fx = gx / fogCS;
                        int fy = gy / fogCS;
                        playableFogSet.Add(((long)fx << 20) | (uint)fy);
                    }
                }
            }
            config.totalPlayableFogCells = Mathf.Max(1, playableFogSet.Count);

            // Compute distance from every Solid tile to nearest playable space (max 4 tiles)
            // Deep buried rock (dist > 2.5) fades smoothly into void black -> eliminates sci-fi rectangular boxes!
            float[,] distToPlayable = new float[gridW, gridH];
            for (int gy = 0; gy < gridH; gy++)
            {
                for (int gx = 0; gx < gridW; gx++)
                {
                    TileKind k = worldGrid[gx, gy];
                    if (k == TileKind.CavernAir || k == TileKind.Platform || k == TileKind.Hazard)
                    {
                        distToPlayable[gx, gy] = 0f;
                        continue;
                    }
                    if (k == TileKind.Empty)
                    {
                        distToPlayable[gx, gy] = 99f;
                        continue;
                    }

                    float best = 99f;
                    for (int dy = -3; dy <= 3; dy++)
                    {
                        int ny = gy + dy;
                        if (ny < 0 || ny >= gridH) continue;
                        for (int dx = -3; dx <= 3; dx++)
                        {
                            int nx = gx + dx;
                            if (nx < 0 || nx >= gridW) continue;
                            TileKind nk = worldGrid[nx, ny];
                            if (nk == TileKind.CavernAir || nk == TileKind.Platform || nk == TileKind.Hazard)
                            {
                                float d = Mathf.Sqrt(dx * dx + dy * dy);
                                if (d < best) best = d;
                            }
                        }
                    }
                    distToPlayable[gx, gy] = best;
                }
            }

            // Compute playable interior openness (distance from walls) so large caverns glow warmly in the center like Ori!
            float[,] airOpenness = new float[gridW, gridH];
            for (int gy = 0; gy < gridH; gy++)
            {
                for (int gx = 0; gx < gridW; gx++)
                {
                    TileKind k = worldGrid[gx, gy];
                    if (k != TileKind.CavernAir && k != TileKind.Platform && k != TileKind.Hazard) continue;

                    float bestWall = 6f;
                    for (int dy = -4; dy <= 4; dy++)
                    {
                        int ny = gy + dy;
                        if (ny < 0 || ny >= gridH) continue;
                        for (int dx = -4; dx <= 4; dx++)
                        {
                            int nx = gx + dx;
                            if (nx < 0 || nx >= gridW) continue;
                            if (worldGrid[nx, ny] == TileKind.Solid || worldGrid[nx, ny] == TileKind.Empty)
                            {
                                float d = Mathf.Sqrt(dx * dx + dy * dy);
                                if (d < bestWall) bestWall = d;
                            }
                        }
                    }
                    airOpenness[gx, gy] = Mathf.Clamp01(bestWall / 4.5f);
                }
            }

            BiomePalette[] palettes = new BiomePalette[scanned.Count];
            for (int i = 0; i < scanned.Count; i++)
            {
                palettes[i] = GetBiomePalette(scanned[i].config.sceneName, i);
            }

            int ppu = Mathf.Clamp(config.pixelsPerTile, 2, 4);
            int texW = gridW * ppu;
            int texH = gridH * ppu;

            Color32[] darkPixels = new Color32[texW * texH];
            Color32[] litPixels = new Color32[texW * texH];

            // Dark shrouded silhouette colors (NO hazards, NO platforms - pure mysterious shadow cave outline!)
            Color darkAirBase   = new Color(0.055f, 0.072f, 0.098f, 0.85f);
            Color darkShellEdge = new Color(0.135f, 0.165f, 0.215f, 0.90f);
            Color darkShellBody = new Color(0.035f, 0.045f, 0.065f, 0.80f);
            Color sanctuaryWarm = new Color(0.95f, 0.82f, 0.45f, 1f);

            for (int gy = 0; gy < gridH; gy++)
            {
                for (int gx = 0; gx < gridW; gx++)
                {
                    TileKind k = worldGrid[gx, gy];
                    if (k == TileKind.Empty) continue;

                    float wallDist = distToPlayable[gx, gy];
                    if (k == TileKind.Solid && wallDist > 2.6f)
                    {
                        // Deep buried rock melts seamlessly into fullscreen black backdrop!
                        continue;
                    }

                    int regIdx = regionMap[gx, gy];
                    if (regIdx < 0 || regIdx >= palettes.Length) regIdx = 0;
                    BiomePalette pal = palettes[regIdx];

                    bool playableUp    = gy + 1 < gridH && IsPlayable(worldGrid[gx, gy + 1]);
                    bool playableDown  = gy - 1 >= 0    && IsPlayable(worldGrid[gx, gy - 1]);
                    bool playableLeft  = gx - 1 >= 0    && IsPlayable(worldGrid[gx - 1, gy]);
                    bool playableRight = gx + 1 < gridW && IsPlayable(worldGrid[gx + 1, gy]);

                    // Warm radial sanctuary light around Sacred Tree & Forge (like Ori's bright glades)
                    float warmBoost = 0f;
                    for (int w = 0; w < warmGlowPoints.Count; w++)
                    {
                        float d = Vector2.Distance(new Vector2(gx, gy), warmGlowPoints[w]);
                        if (d < 14f)
                        {
                            float falloff = 1f - (d / 14f);
                            warmBoost = Mathf.Max(warmBoost, falloff * falloff * 0.45f);
                        }
                    }

                    for (int py = 0; py < ppu; py++)
                    {
                        int outY = gy * ppu + py;
                        int row = outY * texW;

                        for (int px = 0; px < ppu; px++)
                        {
                            int outX = gx * ppu + px;

                            // Organic multi-octave painterly noise
                            float n1 = Mathf.PerlinNoise(outX * 0.055f + 1.7f, outY * 0.055f + 4.3f);
                            float n2 = Mathf.PerlinNoise(outX * 0.16f + 9.2f, outY * 0.16f + 2.8f);
                            float organic = n1 * 0.65f + n2 * 0.35f;

                            Color dc = Color.clear;
                            Color lc = Color.clear;

                            if (k == TileKind.CavernAir || k == TileKind.Platform || k == TileKind.Hazard)
                            {
                                float skyAlpha = skyFadeMap[gx, gy];

                                // DARK MAP: ALWAYS hide Platform & Hazard behind misty dark cave shadow!
                                float cloudShade = 0.72f + organic * 0.42f;
                                dc = new Color(
                                    darkAirBase.r * cloudShade,
                                    darkAirBase.g * cloudShade,
                                    darkAirBase.b * cloudShade,
                                    darkAirBase.a * (0.75f + 0.25f * n1) * skyAlpha
                                );

                                // LIT MAP: Painterly Ori-style biome cave interior
                                float open = airOpenness[gx, gy];
                                float glowFactor = Mathf.Clamp01(open * 0.85f + (organic - 0.4f) * 0.55f);
                                lc = Color.Lerp(pal.airDeep, pal.airGlow, glowFactor);
                                if (warmBoost > 0.01f)
                                {
                                    lc = Color.Lerp(lc, sanctuaryWarm, warmBoost * (0.6f + 0.4f * open));
                                }

                                if (k == TileKind.Platform && py == ppu - 1)
                                {
                                    lc = pal.platformCol;
                                }
                                else if (k == TileKind.Hazard)
                                {
                                    lc = Color.Lerp(lc, pal.hazardCol, 0.78f);
                                }

                                lc.a *= skyAlpha;
                            }
                            else if (k == TileKind.Solid)
                            {
                                // Organic outer shell thickness varies slightly with noise so outer rock rim is curvy, not boxy!
                                float shellFade = 1f - Mathf.Clamp01((wallDist - 1.0f + (organic - 0.5f) * 0.45f) / 1.55f);
                                bool isTopRim = playableUp && py == ppu - 1;
                                bool isSideOrCeilRim = (playableDown && py == 0) || (playableLeft && px == 0) || (playableRight && px == ppu - 1);

                                if (isTopRim)
                                {
                                    dc = Color.Lerp(darkShellBody, darkShellEdge, 0.75f + organic * 0.25f);
                                    lc = Color.Lerp(pal.wallRimSide, pal.wallRimFloor, 0.82f + organic * 0.18f);
                                }
                                else if (isSideOrCeilRim)
                                {
                                    dc = Color.Lerp(darkShellBody, darkShellEdge, 0.55f + organic * 0.2f);
                                    lc = Color.Lerp(pal.wallInner, pal.wallRimSide, 0.78f + organic * 0.22f);
                                }
                                else
                                {
                                    dc = new Color(darkShellBody.r, darkShellBody.g, darkShellBody.b, darkShellBody.a * shellFade);
                                    lc = new Color(pal.wallInner.r * (0.85f + organic * 0.3f), pal.wallInner.g * (0.85f + organic * 0.3f), pal.wallInner.b * (0.85f + organic * 0.3f), pal.wallInner.a * shellFade);
                                }
                            }

                            darkPixels[row + outX] = (Color32)dc;
                            litPixels[row + outX] = (Color32)lc;
                        }
                    }
                }
            }

            EnsureDirectory(MapArtDir);
            SavePng(DarkTerrainPath, texW, texH, darkPixels);
            SavePng(LitTerrainPath, texW, texH, litPixels);

            AssetDatabase.ImportAsset(DarkTerrainPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(LitTerrainPath, ImportAssetOptions.ForceUpdate);

            // Use Bilinear filter on the painted cave textures so Ori-style organic edges stay silky smooth when zooming
            ConfigureTerrainTextureImporter(DarkTerrainPath, readable: false);
            ConfigureTerrainTextureImporter(LitTerrainPath, readable: true);

            config.darkTerrainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(DarkTerrainPath);
            config.litTerrainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(LitTerrainPath);
        }

        private static bool IsPlayable(TileKind k)
        {
            return k == TileKind.CavernAir || k == TileKind.Platform || k == TileKind.Hazard;
        }

        private static void SavePng(string assetPath, int w, int h, Color32[] pixels)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static void ConfigureTerrainTextureImporter(string assetPath, bool readable)
        {
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti == null) return;

            ti.textureType = TextureImporterType.Default;
            ti.isReadable = readable;
            ti.filterMode = FilterMode.Bilinear;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.mipmapEnabled = false;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.alphaIsTransparency = true;
            ti.SaveAndReimport();
        }

        private static void EnsureMapIconImportSettings()
        {
            if (!Directory.Exists(MapIconsDir)) return;
            string[] files = Directory.GetFiles(MapIconsDir, "Icon_Map_*.png");
            foreach (string f in files)
            {
                string assetPath = f.Replace('\\', '/');
                TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (ti == null) continue;

                bool changed = false;
                if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; changed = true; }
                if (ti.filterMode != FilterMode.Point) { ti.filterMode = FilterMode.Point; changed = true; }
                if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
                if (ti.mipmapEnabled) { ti.mipmapEnabled = false; changed = true; }
                if (Mathf.Abs(ti.spritePixelsToUnits - 16f) > 0.1f) { ti.spritePixelsToUnits = 16f; changed = true; }
                if (changed) ti.SaveAndReimport();
            }
        }

        private static Sprite LoadIconSprite(string fileName)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>($"{MapIconsDir}/{fileName}");
        }

        private static TMP_FontAsset LoadVcrFont()
        {
            string fontPath = AssetDatabase.GUIDToAssetPath(VcrFontGuid);
            return !string.IsNullOrEmpty(fontPath) ? AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fontPath) : null;
        }

        private static void EnsureDirectory(string dir)
        {
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void AddSoftShadow(GameObject go)
        {
            Shadow sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
            sh.effectDistance = new Vector2(2f, -2f);
        }

        private static TextMeshProUGUI CreateTMP(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions align, TMP_FontAsset font)
        {
            GameObject go = CreateUIObject(name, parent);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            if (font != null) tmp.font = font;
            return tmp;
        }

        private static Button CreateStyledButton(string name, Transform parent, string label, Vector2 size, Color bgColor, TMP_FontAsset font)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;

            Image img = go.AddComponent<Image>();
            img.color = bgColor;

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;

            TextMeshProUGUI tmp = CreateTMP("Label", go.transform, label, 18f, Color.white, TextAlignmentOptions.Center, font);
            StretchFull(tmp.rectTransform);
            return btn;
        }

        private static void CreateOriKeyHint(Transform parent, string keyLabel, string actionLabel, float totalWidth, TMP_FontAsset font)
        {
            GameObject item = CreateUIObject($"Hint_{actionLabel}", parent);
            RectTransform rt = item.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(totalWidth, 34f);

            float badgeW = Mathf.Clamp(keyLabel.Length * 12f + 16f, 34f, 150f);

            GameObject badge = CreateUIObject("KeyCap", item.transform);
            RectTransform brt = badge.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0f, 0.5f);
            brt.anchorMax = new Vector2(0f, 0.5f);
            brt.pivot = new Vector2(0f, 0.5f);
            brt.anchoredPosition = Vector2.zero;
            brt.sizeDelta = new Vector2(badgeW, 28f);
            Image bImg = badge.AddComponent<Image>();
            bImg.color = new Color(0.92f, 0.94f, 0.97f, 0.92f);
            bImg.raycastTarget = false;

            TextMeshProUGUI keyTmp = CreateTMP("KeyText", badge.transform, keyLabel, 15f, new Color(0.05f, 0.07f, 0.1f, 1f), TextAlignmentOptions.Center, font);
            StretchFull(keyTmp.rectTransform);

            TextMeshProUGUI actTmp = CreateTMP("ActionText", item.transform, actionLabel, 18f, new Color(0.88f, 0.92f, 0.96f, 0.95f), TextAlignmentOptions.Left, font);
            actTmp.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            actTmp.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            actTmp.rectTransform.pivot = new Vector2(0f, 0.5f);
            actTmp.rectTransform.offsetMin = new Vector2(badgeW + 10f, -16f);
            actTmp.rectTransform.offsetMax = new Vector2(0f, 16f);
            AddSoftShadow(actTmp.gameObject);
        }

        private static void CreateLegendRow(Transform parent, Sprite icon, string label, TMP_FontAsset font)
        {
            GameObject row = CreateUIObject($"Legend_{label}", parent);
            RectTransform rt = row.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(244f, 30f);

            GameObject imgObj = CreateUIObject("Icon", row.transform);
            RectTransform imgRt = imgObj.GetComponent<RectTransform>();
            imgRt.anchorMin = new Vector2(0f, 0.5f);
            imgRt.anchorMax = new Vector2(0f, 0.5f);
            imgRt.pivot = new Vector2(0f, 0.5f);
            imgRt.anchoredPosition = Vector2.zero;
            imgRt.sizeDelta = new Vector2(24f, 24f);
            Image img = imgObj.AddComponent<Image>();
            img.sprite = icon;
            img.preserveAspect = true;
            img.raycastTarget = false;

            TextMeshProUGUI tmp = CreateTMP("Label", row.transform, label, 16f, new Color(0.88f, 0.92f, 0.96f, 0.95f), TextAlignmentOptions.Left, font);
            tmp.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            tmp.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            tmp.rectTransform.pivot = new Vector2(0f, 0.5f);
            tmp.rectTransform.offsetMin = new Vector2(34f, -14f);
            tmp.rectTransform.offsetMax = new Vector2(0f, 14f);
        }
    }
}
#endif
