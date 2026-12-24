#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using CradleOfLight.Core;
using CradleOfLight.UI;

namespace CradleOfLight.EditorTools
{
    /// <summary>
    /// One-click Editor tools to:
    /// 1) Wire KeyRebindManager on GameManager.prefab with all 89 existing pixel-art keyboard PNG sprites.
    /// 2) Generate an artist-editable KeyRebindCanvas.prefab (with VCR_OSD_MONO + real pixel-art keycaps)
    ///    and link it onto GameManager.prefab so you can freely customize its layout in Unity Editor.
    /// </summary>
    public static class KeyRebindSetup
    {
        private const string KeyboardArtRoot = "Assets/Project/Art/Keyboard/Keyboard";
        private const string InputActionsPath = "Assets/Project/Scripts/Player/PlayerInput.inputactions";
        private const string GameManagerPrefabPath = "Assets/Project/Prefabs/Core/GameManager.prefab";
        private const string KeyRebindPrefabPath = "Assets/Project/Prefabs/UI/KeyRebindCanvas.prefab";
        private const string VcrFontPath = "Assets/TextMesh Pro/Fonts/VCR_OSD_MONO.asset";

        // Exact verified mapping of Assets/Project/Art/Keyboard/Keyboard/ PNGs to Unity Input System control names.
        // Note: Letter V is not present in the source pack (L. Key 21 = U, L. Key 22 = W), so V uses the matching blank fallback.
        private static readonly (string controlName, string relativePath)[] SpriteMappings = new[]
        {
            // Letters (A - U, W - Z)
            ("a", "Letters/L. Key 1.png"),
            ("b", "Letters/L. Key 2.png"),
            ("c", "Letters/L. Key 3.png"),
            ("d", "Letters/L. Key 4.png"),
            ("e", "Letters/L. Key 5.png"),
            ("f", "Letters/L. Key 6.png"),
            ("g", "Letters/L. Key 7.png"),
            ("h", "Letters/L. Key 8.png"),
            ("i", "Letters/L. Key 9.png"),
            ("j", "Letters/L. Key 10.png"),
            ("k", "Letters/L. Key 11.png"),
            ("l", "Letters/L. Key 12.png"),
            ("m", "Letters/L. Key 13.png"),
            ("n", "Letters/L. Key 14.png"),
            ("o", "Letters/L. Key 15.png"),
            ("p", "Letters/L. Key 16.png"),
            ("q", "Letters/L. Key 17.png"),
            ("r", "Letters/L. Key 18.png"),
            ("s", "Letters/L. Key 19.png"),
            ("t", "Letters/L. Key 20.png"),
            ("u", "Letters/L. Key 21.png"),
            ("w", "Letters/L. Key 22.png"),
            ("x", "Letters/L. Key 23.png"),
            ("y", "Letters/L. Key 24.png"),
            ("z", "Letters/L. Key 25.png"),

            // Key Commands
            ("space", "Key Commands/C. Key 1.png"),
            ("enter", "Key Commands/C. Key 2.png"),
            ("numpadenter", "Key Commands/C. Key 2.png"),
            ("backspace", "Key Commands/C. Key 3.png"),
            ("leftshift", "Key Commands/C. Key 4.png"),
            ("rightshift", "Key Commands/C. Key 5.png"),
            ("tab", "Key Commands/C. Key 6.png"),
            ("capslock", "Key Commands/C. Key 7.png"),
            ("escape", "Key Commands/C. Key 9.png"),
            ("alt", "Key Commands/C. Key 11.png"),
            ("leftalt", "Key Commands/C. Key 12.png"),
            ("rightalt", "Key Commands/C. Key 13.png"),
            ("ctrl", "Key Commands/C. Key 14.png"),
            ("leftctrl", "Key Commands/C. Key 15.png"),
            ("rightctrl", "Key Commands/C. Key 16.png"),
            ("rightarrow", "Key Commands/C. Key 17.png"),
            ("uparrow", "Key Commands/C. Key 18.png"),
            ("leftarrow", "Key Commands/C. Key 19.png"),
            ("downarrow", "Key Commands/C. Key 20.png"),

            // Function keys (F1 - F12)
            ("f1", "Number/N. Key 1.png"),
            ("f2", "Number/N. Key 2.png"),
            ("f3", "Number/N. Key 3.png"),
            ("f4", "Number/N. Key 4.png"),
            ("f5", "Number/N. Key 5.png"),
            ("f6", "Number/N. Key 6.png"),
            ("f7", "Number/N. Key 7.png"),
            ("f8", "Number/N. Key 8.png"),
            ("f9", "Number/N. Key 9.png"),
            ("f10", "Number/N. Key 10.png"),
            ("f11", "Number/N. Key 11.png"),
            ("f12", "Number/N. Key 12.png"),

            // Digits (0 - 9 + Numpad aliases)
            ("0", "Number/N. Key 13.png"),
            ("1", "Number/N. Key 14.png"),
            ("2", "Number/N. Key 15.png"),
            ("3", "Number/N. Key 16.png"),
            ("4", "Number/N. Key 17.png"),
            ("5", "Number/N. Key 18.png"),
            ("6", "Number/N. Key 19.png"),
            ("7", "Number/N. Key 20.png"),
            ("8", "Number/N. Key 21.png"),
            ("9", "Number/N. Key 22.png"),
            ("numpad0", "Number/N. Key 13.png"),
            ("numpad1", "Number/N. Key 14.png"),
            ("numpad2", "Number/N. Key 15.png"),
            ("numpad3", "Number/N. Key 16.png"),
            ("numpad4", "Number/N. Key 17.png"),
            ("numpad5", "Number/N. Key 18.png"),
            ("numpad6", "Number/N. Key 19.png"),
            ("numpad7", "Number/N. Key 20.png"),
            ("numpad8", "Number/N. Key 21.png"),
            ("numpad9", "Number/N. Key 22.png"),

            // Signs & Numpad operators
            ("slash", "Sign/S. Key 1.png"),
            ("numpaddivide", "Sign/S. Key 1.png"),
            ("numpadmultiply", "Sign/S. Key 2.png"),
            ("minus", "Sign/S. Key 3.png"),
            ("numpadminus", "Sign/S. Key 3.png"),
            ("numpadplus", "Sign/S. Key 4.png"),
            ("period", "Sign/S. Key 5.png"),
            ("numpadperiod", "Sign/S. Key 5.png"),
            ("equals", "Sign/S. Key 6.png"),
            ("numpadequals", "Sign/S. Key 6.png"),
            ("numlock", "Sign/S. Key 7.png"),

            // Mouse icons
            ("leftbutton", "Mouse/Mouse_LMB.png"),
            ("rightbutton", "Mouse/Mouse_RMB.png")
        };

        [MenuItem("Tools/Cradle of Light/Setup Key Rebinding & Keycap Icons")]
        public static void SetupKeyRebindingAndKeycaps()
        {
            InputActionAsset inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            if (inputAsset == null)
            {
                Debug.LogError($"[KeyRebindSetup] Could not load InputActionAsset at {InputActionsPath}");
                return;
            }

            List<(string controlName, Sprite sprite)> loadedSprites = LoadKeyboardSprites();
            Dictionary<string, Sprite> spriteDict = new Dictionary<string, Sprite>();
            foreach (var pair in loadedSprites)
            {
                spriteDict[pair.controlName] = pair.sprite;
            }

            // Generate editable KeyRebindCanvas.prefab if it doesn't exist yet (never overwrite existing manual edits!)
            GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(KeyRebindPrefabPath);
            bool createdNewPrefab = false;
            if (prefabAsset == null)
            {
                prefabAsset = CreateEditableKeyRebindPrefab(spriteDict);
                createdNewPrefab = prefabAsset != null;
            }

            WireGameManagerPrefab(inputAsset, loadedSprites, prefabAsset);

            AssetDatabase.SaveAssets();
            if (prefabAsset != null)
            {
                EditorGUIUtility.PingObject(prefabAsset);
            }

            string prefabNote = createdNewPrefab
                ? $"Created editable Prefab:\n{KeyRebindPrefabPath}\n(Double-click it in Project window to customize layout freely!)"
                : $"Kept your existing Prefab:\n{KeyRebindPrefabPath}";

            EditorUtility.DisplayDialog(
                "Key Rebinding & Editable Prefab Ready",
                $"Wired KeyRebindManager onto GameManager.prefab with {loadedSprites.Count} keyboard PNG sprites.\n\n{prefabNote}",
                "OK");
        }

        [MenuItem("Tools/Cradle of Light/Generate or Reset KeyRebindCanvas Prefab")]
        public static void GenerateOrResetKeyRebindPrefabMenu()
        {
            if (File.Exists(KeyRebindPrefabPath))
            {
                bool overwrite = EditorUtility.DisplayDialog(
                    "Overwrite KeyRebindCanvas.prefab?",
                    $"An editable prefab already exists at:\n{KeyRebindPrefabPath}\n\nReset it back to the default layout?",
                    "Reset Prefab",
                    "Cancel");
                if (!overwrite) return;
            }

            InputActionAsset inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            List<(string controlName, Sprite sprite)> loadedSprites = LoadKeyboardSprites();
            Dictionary<string, Sprite> spriteDict = new Dictionary<string, Sprite>();
            foreach (var pair in loadedSprites)
            {
                spriteDict[pair.controlName] = pair.sprite;
            }

            GameObject prefabAsset = CreateEditableKeyRebindPrefab(spriteDict);
            if (inputAsset != null)
            {
                WireGameManagerPrefab(inputAsset, loadedSprites, prefabAsset);
            }

            AssetDatabase.SaveAssets();
            if (prefabAsset != null)
            {
                Selection.activeObject = prefabAsset;
                EditorGUIUtility.PingObject(prefabAsset);
            }
        }

        private static void WireGameManagerPrefab(
            InputActionAsset inputAsset,
            List<(string controlName, Sprite sprite)> loadedSprites,
            GameObject keyRebindPrefab)
        {
            if (!File.Exists(GameManagerPrefabPath))
            {
                Debug.LogError($"[KeyRebindSetup] GameManager.prefab not found at {GameManagerPrefabPath}");
                return;
            }

            GameObject gmRoot = PrefabUtility.LoadPrefabContents(GameManagerPrefabPath);
            try
            {
                KeyRebindManager mgr = gmRoot.GetComponent<KeyRebindManager>();
                if (mgr == null) mgr = gmRoot.AddComponent<KeyRebindManager>();

                SerializedObject so = new SerializedObject(mgr);
                so.FindProperty("inputActions").objectReferenceValue = inputAsset;
                if (keyRebindPrefab != null)
                {
                    so.FindProperty("keyRebindUIPrefab").objectReferenceValue = keyRebindPrefab;
                }

                SerializedProperty listProp = so.FindProperty("keySpriteEntries");
                listProp.ClearArray();

                for (int i = 0; i < loadedSprites.Count; i++)
                {
                    listProp.InsertArrayElementAtIndex(i);
                    SerializedProperty elem = listProp.GetArrayElementAtIndex(i);
                    elem.FindPropertyRelative("controlName").stringValue = loadedSprites[i].controlName;
                    elem.FindPropertyRelative("sprite").objectReferenceValue = loadedSprites[i].sprite;
                }

                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(gmRoot, GameManagerPrefabPath);
                Debug.Log($"[KeyRebindSetup] Wired KeyRebindManager onto GameManager.prefab ({loadedSprites.Count} sprites + KeyRebindCanvas.prefab).");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(gmRoot);
            }
        }

        private static GameObject CreateEditableKeyRebindPrefab(Dictionary<string, Sprite> spriteDict)
        {
            TMP_FontAsset vcrFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(VcrFontPath);

            Color cBackdrop = new Color(0.03f, 0.05f, 0.10f, 0.86f);
            Color cCardBg = new Color(0.067f, 0.094f, 0.153f, 0.98f);
            Color cRowBg = new Color(0.118f, 0.161f, 0.231f, 0.92f);
            Color cGold = new Color(1.000f, 0.820f, 0.400f, 1f);
            Color cTextLight = new Color(0.973f, 0.980f, 0.988f, 1f);
            Color cTextMuted = new Color(0.640f, 0.720f, 0.820f, 1f);
            Color cBtnTeal = new Color(0.059f, 0.463f, 0.431f, 1f);
            Color cBtnDanger = new Color(0.560f, 0.145f, 0.145f, 1f);

            GameObject root = new GameObject("KeyRebindCanvas");
            try
            {
                Canvas canvas = root.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.overrideSorting = true;
                canvas.sortingOrder = 550;

                CanvasScaler scaler = root.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;

                root.AddComponent<GraphicRaycaster>();
                KeyRebindUI uiComp = root.AddComponent<KeyRebindUI>();

                // Overlay Root (left Active in Prefab Mode so you see everything while editing; hidden automatically in Awake)
                GameObject overlayRoot = new GameObject("RebindOverlayRoot", typeof(RectTransform), typeof(Image));
                overlayRoot.transform.SetParent(root.transform, false);
                StretchFull(overlayRoot.GetComponent<RectTransform>());
                overlayRoot.GetComponent<Image>().color = cBackdrop;

                // Centered Card
                GameObject cardObj = new GameObject("RebindCard", typeof(RectTransform), typeof(Image), typeof(Outline));
                cardObj.transform.SetParent(overlayRoot.transform, false);
                SetAnchored(cardObj.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(880f, 760f));
                cardObj.GetComponent<Image>().color = cCardBg;
                Outline cardOutline = cardObj.GetComponent<Outline>();
                cardOutline.effectColor = cGold;
                cardOutline.effectDistance = new Vector2(3f, -3f);

                // Title
                TextMeshProUGUI titleTmp = CreateTMP("TitleText", cardObj.transform, vcrFont, "KEY BINDINGS", 38f, cGold, TextAlignmentOptions.Center);
                titleTmp.fontStyle = FontStyles.Bold;
                SetAnchored(titleTmp.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(780f, 56f));

                // Status text
                TextMeshProUGUI statusTmp = CreateTMP("StatusText", cardObj.transform, vcrFont, "Click any keycap to rebind. Press ESC while listening to cancel.", 19f, cTextMuted, TextAlignmentOptions.Center);
                SetAnchored(statusTmp.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(800f, 36f));

                // RowsContainer with VerticalLayoutGroup for easy spacing/reordering in Inspector
                GameObject rowsContainer = new GameObject("RowsContainer", typeof(RectTransform), typeof(VerticalLayoutGroup));
                rowsContainer.transform.SetParent(cardObj.transform, false);
                SetAnchored(rowsContainer.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -346f), new Vector2(780f, 444f));

                VerticalLayoutGroup vlg = rowsContainer.GetComponent<VerticalLayoutGroup>();
                vlg.spacing = 10f;
                vlg.childAlignment = TextAnchor.UpperCenter;
                vlg.childControlWidth = true;
                vlg.childControlHeight = false;
                vlg.childForceExpandWidth = true;
                vlg.childForceExpandHeight = false;

                var slots = KeyRebindManager.RebindSlots;
                var rowRefs = new KeyRebindUI.RebindRowRefs[slots.Length];

                for (int i = 0; i < slots.Length; i++)
                {
                    string safeName = slots[i].displayName.Replace(" ", string.Empty);
                    GameObject rowObj = new GameObject($"Row_{safeName}", typeof(RectTransform), typeof(Image));
                    rowObj.transform.SetParent(rowsContainer.transform, false);
                    rowObj.GetComponent<RectTransform>().sizeDelta = new Vector2(780f, 54f);
                    rowObj.GetComponent<Image>().color = cRowBg;

                    TextMeshProUGUI actionLbl = CreateTMP("ActionName", rowObj.transform, vcrFont, slots[i].displayName, 23f, cTextLight, TextAlignmentOptions.MidlineLeft);
                    SetAnchored(actionLbl.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(184f, 0f), new Vector2(320f, 44f));

                    GameObject btnObj = new GameObject("Btn_RebindKeycap", typeof(RectTransform), typeof(Image), typeof(Button));
                    btnObj.transform.SetParent(rowObj.transform, false);
                    SetAnchored(btnObj.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-115f, 0f), new Vector2(176f, 46f));
                    btnObj.GetComponent<Image>().color = new Color(0.08f, 0.11f, 0.18f, 0.78f);

                    Button btn = btnObj.GetComponent<Button>();
                    ColorBlock cb = btn.colors;
                    cb.normalColor = Color.white;
                    cb.highlightedColor = new Color(1.25f, 1.18f, 1.0f, 1f);
                    cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
                    btn.colors = cb;

                    // Real pixel-art PNG keycap sprite centered inside button
                    GameObject iconObj = new GameObject("KeycapSprite", typeof(RectTransform), typeof(Image));
                    iconObj.transform.SetParent(btnObj.transform, false);
                    RectTransform irt = iconObj.GetComponent<RectTransform>();
                    Image capImg = iconObj.GetComponent<Image>();
                    capImg.raycastTarget = false;
                    capImg.color = Color.white;

                    bool hasDefaultSprite = spriteDict.TryGetValue(slots[i].defaultControlName, out Sprite defSprite) && defSprite != null;
                    if (hasDefaultSprite)
                    {
                        capImg.sprite = defSprite;
                        capImg.type = Image.Type.Simple;
                        capImg.preserveAspect = true;
                        float w = KeyRebindManager.ComputeProportionalWidth(defSprite, 38f, 38f, 128f);
                        SetAnchored(irt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w, 38f));
                    }
                    else
                    {
                        SetAnchored(irt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(38f, 38f));
                    }

                    TextMeshProUGUI keyLbl = CreateTMP("KeyLabel", iconObj.transform, vcrFont, slots[i].defaultShortLabel, 20f, cTextLight, TextAlignmentOptions.Center);
                    keyLbl.fontStyle = FontStyles.Bold;
                    RectTransform krt = keyLbl.rectTransform;
                    krt.anchorMin = Vector2.zero;
                    krt.anchorMax = Vector2.one;
                    krt.offsetMin = new Vector2(4f, 6f);
                    krt.offsetMax = new Vector2(-4f, -2f);
                    if (hasDefaultSprite) keyLbl.gameObject.SetActive(false);

                    rowRefs[i] = new KeyRebindUI.RebindRowRefs
                    {
                        rebindButton = btn,
                        keycapImage = capImg,
                        keyLabel = keyLbl
                    };
                }

                // Fixed controls note
                TextMeshProUGUI fixedNote = CreateTMP(
                    "FixedControlsNote",
                    cardObj.transform,
                    vcrFont,
                    "FIXED:  LMB = Aim / Shoot   |   RMB = Launch   |   TAB / M = World Map   |   ESC = Pause",
                    16f,
                    cTextMuted,
                    TextAlignmentOptions.Center);
                SetAnchored(fixedNote.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 114f), new Vector2(820f, 34f));

                // Bottom Action Buttons
                Button resetBtn = CreateActionButton("Btn_ResetDefaults", cardObj.transform, vcrFont, "RESET DEFAULTS", cBtnDanger, cTextLight, new Vector2(-150f, 52f), new Vector2(260f, 54f));
                Button closeBtn = CreateActionButton("Btn_CloseRebind", cardObj.transform, vcrFont, "CLOSE [ESC]", cBtnTeal, cTextLight, new Vector2(150f, 52f), new Vector2(260f, 54f));

                // Wire all serialized refs onto KeyRebindUI
                SerializedObject uiSo = new SerializedObject(uiComp);
                uiSo.FindProperty("usePrefabUI").boolValue = true;
                uiSo.FindProperty("rootPanel").objectReferenceValue = overlayRoot;
                uiSo.FindProperty("statusText").objectReferenceValue = statusTmp;
                uiSo.FindProperty("resetButton").objectReferenceValue = resetBtn;
                uiSo.FindProperty("closeButton").objectReferenceValue = closeBtn;
                uiSo.FindProperty("iconDisplayHeight").floatValue = 38f;
                uiSo.FindProperty("maxIconWidth").floatValue = 128f;

                SerializedProperty rowsProp = uiSo.FindProperty("rows");
                rowsProp.ClearArray();
                for (int i = 0; i < rowRefs.Length; i++)
                {
                    rowsProp.InsertArrayElementAtIndex(i);
                    SerializedProperty elem = rowsProp.GetArrayElementAtIndex(i);
                    elem.FindPropertyRelative("rebindButton").objectReferenceValue = rowRefs[i].rebindButton;
                    elem.FindPropertyRelative("keycapImage").objectReferenceValue = rowRefs[i].keycapImage;
                    elem.FindPropertyRelative("keyLabel").objectReferenceValue = rowRefs[i].keyLabel;
                }
                uiSo.ApplyModifiedPropertiesWithoutUndo();

                string dir = Path.GetDirectoryName(KeyRebindPrefabPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, KeyRebindPrefabPath);
                Debug.Log($"[KeyRebindSetup] Generated editable prefab at {KeyRebindPrefabPath}");
                return saved;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static Button CreateActionButton(
            string name,
            Transform parent,
            TMP_FontAsset font,
            string label,
            Color bgColor,
            Color textColor,
            Vector2 pos,
            Vector2 size)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            obj.transform.SetParent(parent, false);
            SetAnchored(obj.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), pos, size);
            obj.GetComponent<Image>().color = bgColor;

            TextMeshProUGUI txt = CreateTMP("Label", obj.transform, font, label, 22f, textColor, TextAlignmentOptions.Center);
            txt.fontStyle = FontStyles.Bold;
            StretchFull(txt.rectTransform);
            return obj.GetComponent<Button>();
        }

        private static TextMeshProUGUI CreateTMP(
            string name,
            Transform parent,
            TMP_FontAsset font,
            string text,
            float size,
            Color color,
            TextAlignmentOptions align)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = obj.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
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

        private static List<(string controlName, Sprite sprite)> LoadKeyboardSprites()
        {
            var result = new List<(string, Sprite)>(SpriteMappings.Length);
            int missingCount = 0;

            for (int i = 0; i < SpriteMappings.Length; i++)
            {
                string fullPath = $"{KeyboardArtRoot}/{SpriteMappings[i].relativePath}";
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(fullPath);

                if (sprite == null && File.Exists(fullPath))
                {
                    TextureImporter importer = AssetImporter.GetAtPath(fullPath) as TextureImporter;
                    if (importer != null)
                    {
                        importer.textureType = TextureImporterType.Sprite;
                        importer.spriteImportMode = SpriteImportMode.Single;
                        importer.filterMode = FilterMode.Point;
                        importer.mipmapEnabled = false;
                        importer.SaveAndReimport();
                        sprite = AssetDatabase.LoadAssetAtPath<Sprite>(fullPath);
                    }
                }

                if (sprite != null)
                {
                    result.Add((SpriteMappings[i].controlName, sprite));
                }
                else
                {
                    missingCount++;
                    Debug.LogWarning($"[KeyRebindSetup] Missing keyboard sprite for '{SpriteMappings[i].controlName}' at {fullPath}");
                }
            }

            if (missingCount > 0)
            {
                Debug.LogWarning($"[KeyRebindSetup] {missingCount} keyboard sprites could not be loaded.");
            }

            return result;
        }
    }
}
#endif
