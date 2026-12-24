#if UNITY_EDITOR
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using CradleOfLight.UI;

namespace CradleOfLight.EditorTools
{
    /// <summary>
    /// One-click Editor helper to configure the 8 pixel-art intro comic sprites
    /// and wire IntroCutsceneUI onto MainMenuCanvas inside MainMenu.unity.
    /// </summary>
    public static class IntroCutsceneSetup
    {
        private const string PanelsFolder = "Assets/Project/Art/UI/IntroCutscene";
        private const string MainMenuScenePath = "Assets/Project/Scenes/MainMenu.unity";

        [MenuItem("Tools/Cradle of Light/Setup Intro Cutscene in MainMenu")]
        public static void SetupIntroCutsceneInMainMenu()
        {
            Sprite[] loadedSprites = new Sprite[8];
            int loadedCount = 0;

            for (int i = 0; i < 8; i++)
            {
                string assetPath = $"{PanelsFolder}/Intro_Panel_{i + 1:00}.png";
                if (!File.Exists(assetPath))
                {
                    Debug.LogWarning($"[IntroCutsceneSetup] Missing panel image: {assetPath}");
                    continue;
                }

                TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer != null)
                {
                    bool changed = false;
                    if (importer.textureType != TextureImporterType.Sprite)
                    {
                        importer.textureType = TextureImporterType.Sprite;
                        changed = true;
                    }
                    if (importer.spriteImportMode != SpriteImportMode.Single)
                    {
                        importer.spriteImportMode = SpriteImportMode.Single;
                        changed = true;
                    }
                    if (importer.filterMode != FilterMode.Point)
                    {
                        importer.filterMode = FilterMode.Point;
                        changed = true;
                    }
                    if (importer.mipmapEnabled)
                    {
                        importer.mipmapEnabled = false;
                        changed = true;
                    }
                    if (importer.textureCompression != TextureImporterCompression.Uncompressed)
                    {
                        importer.textureCompression = TextureImporterCompression.Uncompressed;
                        changed = true;
                    }
                    if (importer.maxTextureSize < 2048)
                    {
                        importer.maxTextureSize = 2048;
                        changed = true;
                    }

                    if (changed)
                    {
                        importer.SaveAndReimport();
                    }
                }

                Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                if (sp != null)
                {
                    loadedSprites[i] = sp;
                    loadedCount++;
                }
            }

            // Locate VCR_OSD_MONO TMP font asset
            TMP_FontAsset vcrFont = null;
            string[] fontGuids = AssetDatabase.FindAssets("VCR_OSD_MONO t:TMP_FontAsset");
            if (fontGuids.Length > 0)
            {
                vcrFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(fontGuids[0]));
            }

            if (!File.Exists(MainMenuScenePath))
            {
                Debug.LogError($"[IntroCutsceneSetup] Cannot find {MainMenuScenePath}");
                return;
            }

            var scene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            MainMenuUI mainMenu = Object.FindAnyObjectByType<MainMenuUI>();
            if (mainMenu == null)
            {
                Debug.LogError("[IntroCutsceneSetup] No MainMenuUI found in MainMenu.unity!");
                return;
            }

            IntroCutsceneUI cutscene = mainMenu.GetComponent<IntroCutsceneUI>();
            if (cutscene == null)
            {
                cutscene = Undo.AddComponent<IntroCutsceneUI>(mainMenu.gameObject);
            }

            // Wire panelSprites and vcrFont on IntroCutsceneUI
            SerializedObject cutsceneSO = new SerializedObject(cutscene);
            SerializedProperty spritesProp = cutsceneSO.FindProperty("panelSprites");
            spritesProp.arraySize = 8;
            for (int i = 0; i < 8; i++)
            {
                spritesProp.GetArrayElementAtIndex(i).objectReferenceValue = loadedSprites[i];
            }
            if (vcrFont != null)
            {
                cutsceneSO.FindProperty("vcrFont").objectReferenceValue = vcrFont;
            }
            cutsceneSO.ApplyModifiedPropertiesWithoutUndo();

            // Wire IntroCutsceneUI and opening drop settings on MainMenuUI
            SerializedObject menuSO = new SerializedObject(mainMenu);
            menuSO.FindProperty("introCutscene").objectReferenceValue = cutscene;
            menuSO.FindProperty("dropIntoFirstSceneOnNewGame").boolValue = true;
            menuSO.FindProperty("newGameOpeningDropPosition").vector3Value = new Vector3(3.5f, 11.5f, 0f);
            menuSO.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(cutscene);
            EditorUtility.SetDirty(mainMenu);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log($"[IntroCutsceneSetup] Configured {loadedCount}/8 comic panels and wired IntroCutsceneUI in MainMenu.unity!");
            EditorUtility.DisplayDialog(
                "Intro Cutscene Ready",
                $"Configured {loadedCount}/8 pixel-art comic panels and wired IntroCutsceneUI in MainMenu.unity.\n\nPress Play and create a New Game save slot to preview!",
                "OK");
        }
    }
}
#endif
