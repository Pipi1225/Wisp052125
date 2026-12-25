using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CradleOfLight.Core
{
    /// <summary>
    /// Centralized runtime Key Rebinding manager built on Unity's New Input System:
    /// - Persists custom key overrides in PlayerPrefs as JSON (SaveBindingOverridesAsJson).
    /// - Automatically applies saved overrides to the active PlayerInput component on every scene load
    ///   without requiring any changes inside Scripts/Player/.
    /// - Detects duplicate keyboard bindings and swaps keys cleanly to prevent lockouts.
    /// - Maps bound keys directly to the project's existing pixel-art PNG sprite pack
    ///   (Assets/Project/Art/Keyboard/Keyboard/) with a matching-palette blank fallback for unmapped keys.
    /// </summary>
    public class KeyRebindManager : MonoBehaviour
    {
        public static KeyRebindManager Instance { get; private set; }

        public const string RebindsPrefsKey = "CradleOfLight_InputRebinds_v1";

        [Serializable]
        public struct RebindSlotDef
        {
            public string displayName;
            public string actionName;
            public int bindingIndex;
            public string defaultControlName;
            public string defaultShortLabel;
        }

        [Serializable]
        public struct KeySpriteEntry
        {
            public string controlName;
            public Sprite sprite;
        }

        /// <summary>The 7 core keyboard gameplay controls exposed for interactive rebinding.</summary>
        public static readonly RebindSlotDef[] RebindSlots = new RebindSlotDef[]
        {
            new RebindSlotDef { displayName = "MOVE LEFT",  actionName = "Movement",  bindingIndex = 1, defaultControlName = "a",        defaultShortLabel = "A" },
            new RebindSlotDef { displayName = "MOVE RIGHT", actionName = "Movement",  bindingIndex = 2, defaultControlName = "d",        defaultShortLabel = "D" },
            new RebindSlotDef { displayName = "DROP DOWN",  actionName = "Movement",  bindingIndex = 3, defaultControlName = "s",        defaultShortLabel = "S" },
            new RebindSlotDef { displayName = "JUMP",       actionName = "Jump",      bindingIndex = 0, defaultControlName = "space",    defaultShortLabel = "SPACE" },
            new RebindSlotDef { displayName = "DASH",       actionName = "Dash",      bindingIndex = 0, defaultControlName = "leftctrl", defaultShortLabel = "L-CTRL" },
            new RebindSlotDef { displayName = "INTERACT",   actionName = "Interact",  bindingIndex = 0, defaultControlName = "f",        defaultShortLabel = "F" },
            new RebindSlotDef { displayName = "CANCEL AIM", actionName = "CancelAim", bindingIndex = 0, defaultControlName = "x",        defaultShortLabel = "X" }
        };

        [Header("Input Action Asset")]
        [SerializeField] private InputActionAsset inputActions;

        [Header("Keyboard Keycap Sprite Library (Art/Keyboard/Keyboard)")]
        [SerializeField] private List<KeySpriteEntry> keySpriteEntries = new List<KeySpriteEntry>();

        [Header("Editable KeyRebindUI Prefab (Optional)")]
        [SerializeField] private GameObject keyRebindUIPrefab;

        private InputActionRebindingExtensions.RebindingOperation activeRebindOp;
        private bool isRebinding;
        private Dictionary<string, Sprite> spriteLookup;
        private static Sprite cachedFallbackBlankKeycap;

        public bool IsRebinding => isRebinding;
        public InputActionAsset InputActions => inputActions;
        public GameObject KeyRebindUIPrefab => keyRebindUIPrefab;

        /// <summary>Fired whenever any binding is rebound or reset so HUD / Dialogue keycap icons update immediately.</summary>
        public static event Action OnBindingsChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            RebuildSpriteLookup();
            LoadSavedBindingsToAsset();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            CancelActiveRebind();
        }

        private void Start()
        {
            ApplyOverridesToActiveScenePlayer();
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ApplyOverridesToActiveScenePlayer();
        }

        private void RebuildSpriteLookup()
        {
            if (spriteLookup == null)
            {
                spriteLookup = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
            }
            else
            {
                spriteLookup.Clear();
            }

            if (keySpriteEntries == null) return;
            for (int i = 0; i < keySpriteEntries.Count; i++)
            {
                var entry = keySpriteEntries[i];
                if (!string.IsNullOrEmpty(entry.controlName) && entry.sprite != null)
                {
                    spriteLookup[entry.controlName.Trim().ToLowerInvariant()] = entry.sprite;
                }
            }
        }

        /// <summary>
        /// Returns the real pixel-art PNG Sprite from Assets/Project/Art/Keyboard/Keyboard/
        /// matching the currently bound key for the given action, or null if the bound key
        /// has no pre-drawn PNG (e.g., letter V or punctuation like comma/semicolon).
        /// </summary>
        public Sprite GetKeySprite(string actionName, int bindingIndex = 0)
        {
            string controlName = GetBoundControlName(actionName, bindingIndex);
            return GetKeySpriteByControlName(controlName);
        }

        public Sprite GetKeySpriteByControlName(string controlName)
        {
            if (string.IsNullOrEmpty(controlName)) return null;
            if (spriteLookup == null || spriteLookup.Count == 0)
            {
                RebuildSpriteLookup();
            }

            string normalized = ExtractControlName(controlName);
            if (spriteLookup != null && spriteLookup.TryGetValue(normalized, out Sprite sprite))
            {
                return sprite;
            }

            return null;
        }

        public static Sprite GetKeySpriteStatic(string actionName, int bindingIndex = 0)
        {
            return Instance != null ? Instance.GetKeySprite(actionName, bindingIndex) : null;
        }

        /// <summary>
        /// Fallback 9-sliced blank keycap matching the exact purple-slate palette (#24142C / #392946 / #5B537D)
        /// of Assets/Project/Art/Keyboard/Keyboard/, used only for keys missing a pre-drawn PNG (e.g. V) or listening state.
        /// </summary>
        public static Sprite GetFallbackBlankKeycapSpriteStatic()
        {
            if (cachedFallbackBlankKeycap == null)
            {
                cachedFallbackBlankKeycap = BuildMatchingBlankKeycapSprite();
            }
            return cachedFallbackBlankKeycap;
        }

        /// <summary>
        /// Computes crisp proportional UI width for a keyboard PNG sprite at the requested height
        /// (e.g., 16x16 -> 1:1, 32x16 Shift/Tab -> 2:1, 48x16 Space -> 3:1).
        /// </summary>
        public static float ComputeProportionalWidth(Sprite sprite, float targetHeight, float minWidth = 28f, float maxWidth = 132f)
        {
            if (sprite == null || sprite.rect.height <= 0.01f)
            {
                return Mathf.Clamp(targetHeight, minWidth, maxWidth);
            }

            float aspect = sprite.rect.width / sprite.rect.height;
            return Mathf.Clamp(Mathf.Round(targetHeight * aspect), minWidth, maxWidth);
        }

        /// <summary>
        /// Applies saved JSON binding overrides to the active scene's PlayerInput instance (and shared asset).
        /// </summary>
        public void ApplyOverridesToActiveScenePlayer()
        {
            string savedJson = PlayerPrefs.GetString(RebindsPrefsKey, string.Empty);

            if (inputActions != null)
            {
                if (string.IsNullOrEmpty(savedJson))
                {
                    inputActions.RemoveAllBindingOverrides();
                }
                else
                {
                    inputActions.LoadBindingOverridesFromJson(savedJson);
                }
            }

            PlayerInput activePlayerInput = FindAnyObjectByType<PlayerInput>();
            if (activePlayerInput != null && activePlayerInput.actions != null)
            {
                if (inputActions == null)
                {
                    inputActions = activePlayerInput.actions;
                }

                if (string.IsNullOrEmpty(savedJson))
                {
                    activePlayerInput.actions.RemoveAllBindingOverrides();
                }
                else
                {
                    activePlayerInput.actions.LoadBindingOverridesFromJson(savedJson);
                }
            }

            OnBindingsChanged?.Invoke();
        }

        /// <summary>
        /// Starts listening for the next keyboard key press to rebind the specified action and binding index.
        /// Pressing Escape cancels cleanly without modifying bindings.
        /// </summary>
        public void StartInteractiveRebind(
            string actionName,
            int bindingIndex,
            Action<string> onCompleted = null,
            Action onCanceled = null)
        {
            CancelActiveRebind();

            InputActionAsset targetAsset = ResolveEditableAsset();
            if (targetAsset == null)
            {
                Debug.LogWarning("[KeyRebindManager] InputActionAsset is not assigned!");
                onCanceled?.Invoke();
                return;
            }

            InputAction action = targetAsset.FindAction(actionName, throwIfNotFound: false);
            if (action == null || bindingIndex < 0 || bindingIndex >= action.bindings.Count)
            {
                Debug.LogWarning($"[KeyRebindManager] Invalid action/binding: {actionName}[{bindingIndex}]");
                onCanceled?.Invoke();
                return;
            }

            string previousPath = action.bindings[bindingIndex].effectivePath;
            bool wasEnabled = action.enabled;
            if (wasEnabled) action.Disable();

            isRebinding = true;

            activeRebindOp = action.PerformInteractiveRebinding(bindingIndex)
                .WithControlsExcluding("<Mouse>")
                .WithControlsExcluding("<Pointer>")
                .WithControlsExcluding("<Keyboard>/printScreen")
                .WithControlsExcluding("<Keyboard>/pause")
                .WithCancelingThrough("<Keyboard>/escape")
                .OnMatchWaitForAnother(0.05f)
                .OnComplete(op =>
                {
                    string newPath = action.bindings[bindingIndex].effectivePath;
                    op.Dispose();
                    activeRebindOp = null;
                    isRebinding = false;

                    ResolveDuplicateBindingSwap(targetAsset, actionName, bindingIndex, previousPath, newPath);

                    if (wasEnabled) action.Enable();
                    SaveOverridesFromAsset(targetAsset);
                    ApplyOverridesToActiveScenePlayer();

                    onCompleted?.Invoke(GetShortKeyLabel(actionName, bindingIndex));
                })
                .OnCancel(op =>
                {
                    op.Dispose();
                    activeRebindOp = null;
                    isRebinding = false;

                    if (wasEnabled) action.Enable();
                    onCanceled?.Invoke();
                });

            activeRebindOp.Start();
        }

        public void CancelActiveRebind()
        {
            if (activeRebindOp != null)
            {
                activeRebindOp.Cancel();
                activeRebindOp?.Dispose();
                activeRebindOp = null;
            }
            isRebinding = false;
        }

        public void ResetAllBindings()
        {
            CancelActiveRebind();
            PlayerPrefs.DeleteKey(RebindsPrefsKey);
            PlayerPrefs.Save();

            if (inputActions != null)
            {
                inputActions.RemoveAllBindingOverrides();
            }

            PlayerInput activePlayerInput = FindAnyObjectByType<PlayerInput>();
            if (activePlayerInput != null && activePlayerInput.actions != null)
            {
                activePlayerInput.actions.RemoveAllBindingOverrides();
            }

            OnBindingsChanged?.Invoke();
        }

        public string GetBoundControlName(string actionName, int bindingIndex = 0)
        {
            InputActionAsset asset = ResolveEditableAsset();
            if (asset != null)
            {
                InputAction action = asset.FindAction(actionName, throwIfNotFound: false);
                if (action != null && bindingIndex >= 0 && bindingIndex < action.bindings.Count)
                {
                    string effPath = action.bindings[bindingIndex].effectivePath;
                    if (!string.IsNullOrEmpty(effPath))
                    {
                        return ExtractControlName(effPath);
                    }
                }
            }

            for (int i = 0; i < RebindSlots.Length; i++)
            {
                if (RebindSlots[i].actionName == actionName && RebindSlots[i].bindingIndex == bindingIndex)
                {
                    return RebindSlots[i].defaultControlName;
                }
            }

            return actionName == "Interact" ? "f" : (actionName == "Jump" ? "space" : string.Empty);
        }

        /// <summary>
        /// Returns a crisp, compact uppercase label for status text or unmapped keycap fallback (e.g. "F", "SPACE", "L-CTRL").
        /// </summary>
        public string GetShortKeyLabel(string actionName, int bindingIndex = 0)
        {
            string controlName = GetBoundControlName(actionName, bindingIndex);
            if (!string.IsNullOrEmpty(controlName))
            {
                return FormatBindingPathShort(controlName);
            }

            for (int i = 0; i < RebindSlots.Length; i++)
            {
                if (RebindSlots[i].actionName == actionName && RebindSlots[i].bindingIndex == bindingIndex)
                {
                    return RebindSlots[i].defaultShortLabel;
                }
            }

            return actionName == "Interact" ? "F" : (actionName == "Jump" ? "SPACE" : "?");
        }

        /// <summary>
        /// Checks whether the player's currently bound keyboard key for the given action was pressed this frame.
        /// Used by DialogueUI so dialogue advancement respects custom Interact / Jump rebinds.
        /// </summary>
        public bool WasActionPressedThisFrame(string actionName, int bindingIndex = 0)
        {
            if (Keyboard.current == null) return false;

            InputActionAsset asset = ResolveEditableAsset();
            if (asset == null) return false;

            InputAction action = asset.FindAction(actionName, throwIfNotFound: false);
            if (action == null || bindingIndex < 0 || bindingIndex >= action.bindings.Count) return false;

            string path = action.bindings[bindingIndex].effectivePath;
            if (string.IsNullOrEmpty(path)) return false;

            InputControl control = InputSystem.FindControl(path);
            if (control is UnityEngine.InputSystem.Controls.ButtonControl btn)
            {
                return btn.wasPressedThisFrame;
            }

            return false;
        }

        public static string GetShortKeyLabelStatic(string actionName, int bindingIndex = 0)
        {
            if (Instance != null)
            {
                return Instance.GetShortKeyLabel(actionName, bindingIndex);
            }

            for (int i = 0; i < RebindSlots.Length; i++)
            {
                if (RebindSlots[i].actionName == actionName && RebindSlots[i].bindingIndex == bindingIndex)
                {
                    return RebindSlots[i].defaultShortLabel;
                }
            }
            return actionName == "Interact" ? "F" : (actionName == "Jump" ? "SPACE" : "?");
        }

        private void ResolveDuplicateBindingSwap(
            InputActionAsset asset,
            string changedActionName,
            int changedBindingIndex,
            string previousPath,
            string newPath)
        {
            if (string.IsNullOrEmpty(newPath)) return;

            for (int i = 0; i < RebindSlots.Length; i++)
            {
                RebindSlotDef slot = RebindSlots[i];
                if (slot.actionName == changedActionName && slot.bindingIndex == changedBindingIndex) continue;

                InputAction otherAction = asset.FindAction(slot.actionName, throwIfNotFound: false);
                if (otherAction == null || slot.bindingIndex >= otherAction.bindings.Count) continue;

                string otherPath = otherAction.bindings[slot.bindingIndex].effectivePath;
                if (string.Equals(otherPath, newPath, StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrEmpty(previousPath))
                    {
                        otherAction.ApplyBindingOverride(slot.bindingIndex, previousPath);
                    }
                    break;
                }
            }
        }

        private void LoadSavedBindingsToAsset()
        {
            if (inputActions == null) return;
            string savedJson = PlayerPrefs.GetString(RebindsPrefsKey, string.Empty);
            if (!string.IsNullOrEmpty(savedJson))
            {
                inputActions.LoadBindingOverridesFromJson(savedJson);
            }
        }

        private void SaveOverridesFromAsset(InputActionAsset asset)
        {
            if (asset == null) return;
            string json = asset.SaveBindingOverridesAsJson();
            PlayerPrefs.SetString(RebindsPrefsKey, json);
            PlayerPrefs.Save();
        }

        private InputActionAsset ResolveEditableAsset()
        {
            if (inputActions != null) return inputActions;

            PlayerInput pi = FindAnyObjectByType<PlayerInput>();
            if (pi != null && pi.actions != null)
            {
                inputActions = pi.actions;
                LoadSavedBindingsToAsset();
                return inputActions;
            }

            return null;
        }

        public static string ExtractControlName(string path)
        {
            if (string.IsNullOrEmpty(path)) return string.Empty;

            string keyPart = path.Trim();
            int slash = keyPart.LastIndexOf('/');
            if (slash >= 0 && slash < keyPart.Length - 1)
            {
                keyPart = keyPart.Substring(slash + 1);
            }
            return keyPart.ToLowerInvariant();
        }

        public static string FormatBindingPathShort(string path)
        {
            string keyPart = ExtractControlName(path);
            if (string.IsNullOrEmpty(keyPart)) return "?";

            switch (keyPart)
            {
                case "space": return "SPACE";
                case "leftctrl": return "L-CTRL";
                case "rightctrl": return "R-CTRL";
                case "leftshift": return "L-SHIFT";
                case "rightshift": return "R-SHIFT";
                case "leftalt": return "L-ALT";
                case "rightalt": return "R-ALT";
                case "tab": return "TAB";
                case "enter":
                case "numpadenter": return "ENTER";
                case "backspace": return "BKSP";
                case "capslock": return "CAPS";
                case "leftarrow": return "LEFT";
                case "rightarrow": return "RIGHT";
                case "uparrow": return "UP";
                case "downarrow": return "DOWN";
                case "leftbutton": return "LMB";
                case "rightbutton": return "RMB";
                case "middlebutton": return "MMB";
                case "comma": return ",";
                case "period": return ".";
                case "slash": return "/";
                case "semicolon": return ";";
                case "quote": return "'";
                case "leftbracket": return "[";
                case "rightbracket": return "]";
                case "minus": return "-";
                case "equals": return "=";
                default:
                    return keyPart.ToUpperInvariant();
            }
        }

        /// <summary>
        /// Builds a 16x16 9-sliced blank keycap matching the exact palette of Assets/Project/Art/Keyboard/Keyboard/
        /// (#24142C outline, #392946 bevel, #5B537D face) for rare keys that have no pre-drawn PNG (e.g., V).
        /// </summary>
        private static Sprite BuildMatchingBlankKeycapSprite()
        {
            const int size = 16;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color cOutline = new Color32(36, 20, 44, 255);    // #24142C
            Color cBevel = new Color32(57, 41, 70, 255);      // #392946
            Color cFace = new Color32(91, 83, 125, 255);      // #5B537D
            Color cFaceHi = new Color32(114, 106, 152, 255);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    if (x == 0 || x == size - 1 || y == 0 || y == size - 1)
                    {
                        tex.SetPixel(x, y, cOutline);
                        continue;
                    }
                    // Unity Texture2D y=0 is bottom
                    if (y <= 3)
                    {
                        tex.SetPixel(x, y, cBevel);
                        continue;
                    }
                    if (y == 4)
                    {
                        tex.SetPixel(x, y, cFaceHi);
                        continue;
                    }
                    tex.SetPixel(x, y, cFace);
                }
            }

            tex.Apply();
            return Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                16f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(3, 5, 3, 3));
        }
    }
}
