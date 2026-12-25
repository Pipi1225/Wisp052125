using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CradleOfLight.Core;
using CradleOfLight.Core.Audio;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Upgrades;

namespace CradleOfLight.UI
{
    /// <summary>
    /// Main Menu screen for The Cradle of Light (Scene MainMenu.unity):
    /// Continue, New/Load Game (3 Save Slots + Campaign/Survival mode), Settings, Codex, Credits, Quit.
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        [Serializable]
        public class SaveSlotRowUI
        {
            public int slotIndex = 1;
            public TextMeshProUGUI infoText;
            public Button playOrCreateButton;
            public TextMeshProUGUI playButtonLabel;
            public Button deleteButton;
        }

        [Header("Navigation Panels")]
        [SerializeField] private GameObject mainButtonsPanel;
        [SerializeField] private GameObject saveSlotsPanel;
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private GameObject codexPanel;
        [SerializeField] private GameObject creditsPanel;

        [Header("Main Buttons")]
        [SerializeField] private Button continueButton;
        [SerializeField] private TextMeshProUGUI continueSubLabel;

        [Header("Save Slots (3 Slots) & Mode")]
        [SerializeField] private SaveSlotRowUI[] slotRows = new SaveSlotRowUI[3];
        [SerializeField] private TMP_Dropdown gameModeDropdown; // Option 0: Campaign, Option 1: Survival
        [SerializeField] private string firstGameplayScene = "LVL01_AwakeningHollow";

        [Header("Intro Cutscene (Played on New Game)")]
        [SerializeField] private IntroCutsceneUI introCutscene;
        [Tooltip("Drop the Wisp down from the overhead shaft at the start of LVL-01 right after the intro comic ends.")]
        [SerializeField] private bool dropIntoFirstSceneOnNewGame = true;
        [SerializeField] private Vector3 newGameOpeningDropPosition = new Vector3(3.5f, 11.5f, 0f);

        [Header("Settings Controls")]
        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private Slider bgmVolumeSlider;
        [SerializeField] private Slider sfxVolumeSlider;
        [SerializeField] private Toggle muteMasterToggle;
        [SerializeField] private Toggle screenShakeToggle;

        [Header("Codex Panel")]
        [SerializeField] private TextMeshProUGUI codexContentText;

        [Header("Audio")]
        [SerializeField] private SoundData mainMenuBGM;
        [SerializeField] private SoundData buttonClickSFX;

        private string selectedNewGameMode = "Campaign";
        private GameObject activePanel;

        private void Start()
        {
            Time.timeScale = 1f;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            GameManager.Instance?.ChangeState(GameState.MainMenu);

            if (AudioManager.Instance != null)
            {
                SoundData bgmToPlay = mainMenuBGM != null ? mainMenuBGM : AudioManager.Instance.DefaultBGM;
                if (bgmToPlay != null)
                {
                    AudioManager.Instance.PlayBGM(bgmToPlay, 1.5f);
                }
            }

            if (gameModeDropdown != null)
            {
                OnGameModeDropdownChanged(gameModeDropdown.value);
            }

            BindSlotButtons();
            LoadSettingsToUI();
            RefreshContinueButton();
            ShowPanel(mainButtonsPanel);

            if (settingsPanel != null)
            {
                KeyRebindUI.CreateEmbeddedOpenButton(
                    settingsPanel.transform,
                    "Btn_KeyBindings",
                    new Vector2(0f, 126f),
                    new Vector2(280f, 52f),
                    OnKeyBindingsClicked);
            }
        }

        private void Update()
        {
            if (introCutscene != null && introCutscene.IsPlaying) return;
            if (KeyRebindUI.BlocksEscapeThisFrame) return;

            if (Keyboard.current != null &&
                Keyboard.current.escapeKey.wasPressedThisFrame &&
                activePanel != mainButtonsPanel)
            {
                OnBackToMainClicked();
            }
        }

        public void OnContinueClicked()
        {
            PlayClickSFX();
            if (SaveManager.Instance == null) return;

            int recentSlot = SaveManager.Instance.GetMostRecentValidSlot();
            if (recentSlot < 1) return;

            LoadSlotAndStartGame(recentSlot);
        }

        public void OnNewOrLoadGameClicked()
        {
            PlayClickSFX();
            RefreshSaveSlotsUI();
            ShowPanel(saveSlotsPanel);
        }

        public void OnSettingsClicked()
        {
            PlayClickSFX();
            LoadSettingsToUI();
            ShowPanel(settingsPanel);
        }

        public void OnKeyBindingsClicked()
        {
            KeyRebindUI.EnsureInstance().Open();
        }

        public void OnCodexClicked()
        {
            PlayClickSFX();
            RefreshCodexUI();
            ShowPanel(codexPanel);
        }

        public void OnCreditsClicked()
        {
            PlayClickSFX();
            ShowPanel(creditsPanel);
        }

        public void OnBackToMainClicked()
        {
            PlayClickSFX();
            RefreshContinueButton();
            ShowPanel(mainButtonsPanel);
        }

        public void OnQuitClicked()
        {
            PlayClickSFX();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void OnGameModeDropdownChanged(int index)
        {
            selectedNewGameMode = (index == 1) ? "Survival" : "Campaign";
        }

        public void OnNewGameSelected(int slotIndex, string mode)
        {
            if (SaveManager.Instance == null) return;

            SaveManager.Instance.CreateNewSave(slotIndex, mode, firstGameplayScene);
            UpgradeManager.Instance?.SyncFromSaveData();
            CodexManager.Instance?.SyncFromSaveData();

            if (introCutscene == null)
            {
                introCutscene = GetComponent<IntroCutsceneUI>() ?? FindAnyObjectByType<IntroCutsceneUI>();
            }

            if (introCutscene != null)
            {
                introCutscene.PlayCutscene(() =>
                {
                    StartSceneTransition(
                        firstGameplayScene,
                        useSavedCheckpoint: dropIntoFirstSceneOnNewGame,
                        spawnPos: newGameOpeningDropPosition);
                });
                return;
            }

            StartSceneTransition(
                firstGameplayScene,
                useSavedCheckpoint: dropIntoFirstSceneOnNewGame,
                spawnPos: newGameOpeningDropPosition);
        }

        public void OnMasterVolumeChanged(float value) => AudioManager.Instance?.SetMasterVolume(value);
        public void OnBGMVolumeChanged(float value) => AudioManager.Instance?.SetBGMVolume(value);
        public void OnSFXVolumeChanged(float value) => AudioManager.Instance?.SetSFXVolume(value);
        public void OnMuteMasterChanged(bool muted) => AudioManager.Instance?.SetMuted(muted);

        public void OnScreenShakeChanged(bool enabled)
        {
            PlayerPrefs.SetInt("Setting_ScreenShake", enabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        private void BindSlotButtons()
        {
            if (slotRows == null) return;

            for (int i = 0; i < slotRows.Length; i++)
            {
                SaveSlotRowUI row = slotRows[i];
                if (row == null) continue;

                if (row.slotIndex < 1 || row.slotIndex > 3)
                {
                    row.slotIndex = Mathf.Clamp(i + 1, 1, 3);
                }

                int slot = row.slotIndex;

                if (row.playOrCreateButton != null)
                {
                    row.playOrCreateButton.onClick.RemoveAllListeners();
                    row.playOrCreateButton.onClick.AddListener(() => OnSlotPrimaryClicked(slot));
                }

                if (row.deleteButton != null)
                {
                    row.deleteButton.onClick.RemoveAllListeners();
                    row.deleteButton.onClick.AddListener(() => OnSlotDeleteClicked(slot));
                }
            }
        }

        private void OnSlotPrimaryClicked(int slotIndex)
        {
            PlayClickSFX();
            if (SaveManager.Instance == null) return;

            SaveSlotSummary summary = SaveManager.Instance.GetSlotSummary(slotIndex);
            if (summary.exists && !summary.isCorrupted)
            {
                LoadSlotAndStartGame(slotIndex);
            }
            else
            {
                OnNewGameSelected(slotIndex, selectedNewGameMode);
            }
        }

        private void OnSlotDeleteClicked(int slotIndex)
        {
            PlayClickSFX();
            SaveManager.Instance?.DeleteSlot(slotIndex);
            RefreshSaveSlotsUI();
            RefreshContinueButton();
        }

        private void LoadSlotAndStartGame(int slotIndex)
        {
            GameSaveData data = SaveManager.Instance.LoadGame(slotIndex);
            if (data == null) return;

            UpgradeManager.Instance?.SyncFromSaveData();
            CodexManager.Instance?.SyncFromSaveData();

            string targetScene = string.IsNullOrEmpty(data.currentSceneName) ? firstGameplayScene : data.currentSceneName;
            bool hasCheckpointPos = data.lastCheckpointPosition.sqrMagnitude > 0.01f;
            StartSceneTransition(targetScene, hasCheckpointPos, data.lastCheckpointPosition);
        }

        private void StartSceneTransition(string sceneName, bool useSavedCheckpoint, Vector3 spawnPos)
        {
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogError($"[MainMenuUI] Scene '{sceneName}' has not been added to Build Settings!");
                return;
            }

            if (GameManager.Instance != null)
            {
                if (useSavedCheckpoint)
                {
                    // Disable walk-out when loading from a saved checkpoint so the player does not walk off a ledge
                    GameManager.Instance.LoadSceneWithFade(
                        sceneName,
                        spawnPos,
                        facingDirection: 1,
                        fadeDuration: -1f,
                        onBeforeFadeIn: null,
                        walkOutDuration: 0f,
                        walkOutSpeedFactor: 0f);
                }
                else
                {
                    GameManager.Instance.LoadScene(sceneName, () =>
                    {
                        GameManager.Instance?.ChangeState(GameState.Gameplay);
                    });
                }
            }
            else
            {
                SceneManager.LoadScene(sceneName);
            }
        }

        private void RefreshContinueButton()
        {
            int recentSlot = SaveManager.Instance != null ? SaveManager.Instance.GetMostRecentValidSlot() : -1;
            bool canContinue = recentSlot >= 1;

            if (continueButton != null) continueButton.interactable = canContinue;
            if (continueSubLabel != null)
            {
                if (canContinue)
                {
                    SaveSlotSummary s = SaveManager.Instance.GetSlotSummary(recentSlot);
                    continueSubLabel.text = $"Slot {recentSlot} | {s.gameMode} | {FormatSceneLabel(s.currentSceneName)}";
                }
                else
                {
                    continueSubLabel.text = "No save data found";
                }
            }
        }

        private void RefreshSaveSlotsUI()
        {
            if (SaveManager.Instance == null || slotRows == null) return;

            for (int i = 0; i < slotRows.Length; i++)
            {
                SaveSlotRowUI row = slotRows[i];
                if (row == null) continue;

                SaveSlotSummary s = SaveManager.Instance.GetSlotSummary(row.slotIndex);
                if (!s.exists)
                {
                    if (row.infoText != null) row.infoText.text = $"Slot {row.slotIndex} - [Empty]";
                    if (row.playButtonLabel != null) row.playButtonLabel.text = "New Game";
                    if (row.deleteButton != null) row.deleteButton.gameObject.SetActive(false);
                }
                else if (s.isCorrupted)
                {
                    if (row.infoText != null) row.infoText.text = $"Slot {row.slotIndex} - [Corrupted - Click to overwrite]";
                    if (row.playButtonLabel != null) row.playButtonLabel.text = "Overwrite";
                    if (row.deleteButton != null) row.deleteButton.gameObject.SetActive(true);
                }
                else
                {
                    if (row.infoText != null)
                    {
                        row.infoText.text =
                            $"Slot {row.slotIndex} ({s.gameMode}) | {FormatSceneLabel(s.currentSceneName)} | {s.lightShards} LS | Purified: {s.purifiedAreasCount}";
                    }
                    if (row.playButtonLabel != null) row.playButtonLabel.text = "Continue";
                    if (row.deleteButton != null) row.deleteButton.gameObject.SetActive(true);
                }
            }
        }

        private void RefreshCodexUI()
        {
            if (codexContentText == null) return;

            if (CodexManager.Instance == null || CodexManager.Instance.AllFragments.Count == 0)
            {
                codexContentText.text = "No Memory Codex data available.";
                return;
            }

            // Load the most recent save slot to display Codex progress from the Main Menu
            if (SaveManager.Instance != null)
            {
                int recent = SaveManager.Instance.GetMostRecentValidSlot();
                if (recent >= 1)
                {
                    SaveManager.Instance.LoadGame(recent);
                    CodexManager.Instance.SyncFromSaveData();
                }
            }

            IReadOnlyList<MemoryFragmentSO> all = CodexManager.Instance.AllFragments;
            int unlockedCount = 0;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] != null && CodexManager.Instance.IsUnlocked(all[i].fragmentID))
                {
                    unlockedCount++;
                }
            }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"<b>MEMORY FRAGMENT CODEX ({unlockedCount}/{all.Count})</b>");
            sb.AppendLine();

            for (int i = 0; i < all.Count; i++)
            {
                MemoryFragmentSO frag = all[i];
                if (frag == null) continue;

                bool unlocked = CodexManager.Instance.IsUnlocked(frag.fragmentID);
                if (unlocked)
                {
                    sb.AppendLine($"<b>{frag.title}</b> <i>({frag.areaName})</i>");
                    sb.AppendLine(frag.loreContent);
                }
                else
                {
                    sb.AppendLine($"<b>Memory Fragment #{frag.fragmentID:00}</b> - <i>[Undiscovered]</i>");
                }
                sb.AppendLine();
            }

            codexContentText.text = sb.ToString();
        }

        private void ShowPanel(GameObject target)
        {
            activePanel = target;
            if (mainButtonsPanel != null) mainButtonsPanel.SetActive(target == mainButtonsPanel);
            if (saveSlotsPanel != null) saveSlotsPanel.SetActive(target == saveSlotsPanel);
            if (settingsPanel != null) settingsPanel.SetActive(target == settingsPanel);
            if (codexPanel != null) codexPanel.SetActive(target == codexPanel);
            if (creditsPanel != null) creditsPanel.SetActive(target == creditsPanel);
        }

        private void LoadSettingsToUI()
        {
            if (masterVolumeSlider != null) masterVolumeSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat("Audio_Master", 1f));
            if (bgmVolumeSlider != null) bgmVolumeSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat("Audio_BGM", 0.8f));
            if (sfxVolumeSlider != null) sfxVolumeSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat("Audio_SFX", 1f));
            if (muteMasterToggle != null) muteMasterToggle.SetIsOnWithoutNotify(PlayerPrefs.GetInt("Audio_Muted", 0) == 1);
            if (screenShakeToggle != null) screenShakeToggle.SetIsOnWithoutNotify(PlayerPrefs.GetInt("Setting_ScreenShake", 1) == 1);
        }

        private void PlayClickSFX()
        {
            AudioManager.Instance?.PlayUIClick(buttonClickSFX);
        }

        private static string FormatSceneLabel(string sceneName)
        {
            return sceneName switch
            {
                "LVL01_AwakeningHollow" => "Awakening Hollow (LVL-01)",
                "AREA02_TheCradle_Hub" => "The Cradle of Light (Hub)",
                "LVL02_WhisperingCaverns" => "Whispering Caverns (LVL-02)",
                "LVL03_EyeOfTheTempest" => "Eye of the Tempest (LVL-03)",
                _ => sceneName
            };
        }
    }
}
