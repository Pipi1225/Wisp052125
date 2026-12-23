using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using CradleOfLight.Core;
using CradleOfLight.Core.Audio;
using CradleOfLight.Player;
using CradleOfLight.UI.WorldMap;

namespace CradleOfLight.UI
{
    /// <summary>
    /// Pause Menu (Esc key): freezes time, ducks BGM by 50%,
    /// locks player input, and manages Resume, Controls &amp; Hints, Settings, and Return to Title.
    /// </summary>
    public class PauseMenuUI : MonoBehaviour
    {
        [Header("Panels")]
        [SerializeField] private GameObject pauseRootPanel;
        [SerializeField] private GameObject mainButtonsPanel;
        [SerializeField] private GameObject controlsHintsPanel;
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private GameObject confirmReturnDialog;

        [Header("Settings Controls")]
        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private Slider bgmVolumeSlider;
        [SerializeField] private Slider sfxVolumeSlider;
        [SerializeField] private Toggle muteMasterToggle;
        [SerializeField] private Toggle screenShakeToggle;

        [Header("Scene Navigation")]
        [SerializeField] private string mainMenuSceneName = "MainMenu";

        private bool isPaused = false;
        private bool lockedPlayerControl = false;
        private GameObject currentSubPanel;
        private PlayerController cachedPlayer;

        /// <summary>CameraFollow2D subscribes to this event to toggle screen shake.</summary>
        public static event Action<bool> OnScreenShakeSettingChanged;

        private void Start()
        {
            if (pauseRootPanel != null) pauseRootPanel.SetActive(false);
            LoadSettingsToUI();
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (DialogueUI.Instance != null && DialogueUI.Instance.IsShowingDialogue) return;
                if (ForgeShopUI.Instance != null && ForgeShopUI.Instance.IsOpen) return;
                if (CannonSelectUI.Instance != null && CannonSelectUI.Instance.IsOpen) return;
                if (WorldMapUI.Instance != null && WorldMapUI.Instance.IsOpen) return;

                if (isPaused && currentSubPanel != mainButtonsPanel)
                {
                    AudioManager.Instance?.PlayUIClick();
                    ShowSubPanel(mainButtonsPanel);
                    return;
                }

                TogglePause();
            }
        }

        [ContextMenu("Test: Toggle Pause")]
        public void TogglePause()
        {
            if (GameManager.Instance != null)
            {
                var st = GameManager.Instance.CurrentState;
                if (st == GameState.MainMenu || st == GameState.Cutscene || st == GameState.GameOver || st == GameState.Victory)
                {
                    return;
                }
            }

            isPaused = !isPaused;
            AudioManager.Instance?.PlayUIClick();
            if (pauseRootPanel != null) pauseRootPanel.SetActive(isPaused);

            if (isPaused)
            {
                LockPlayerControl(true);
                ShowSubPanel(mainButtonsPanel);
                GameManager.Instance?.ChangeState(GameState.Paused);
            }
            else
            {
                LockPlayerControl(false);
                GameManager.Instance?.ResumeFromPause();
            }
        }

        public void OnResumeClicked()
        {
            if (isPaused) TogglePause();
        }

        public void OnControlsHintsClicked()
        {
            AudioManager.Instance?.PlayUIClick();
            ShowSubPanel(controlsHintsPanel);
        }

        public void OnSettingsClicked()
        {
            AudioManager.Instance?.PlayUIClick();
            ShowSubPanel(settingsPanel);
        }

        public void OnBackToPauseMainClicked()
        {
            AudioManager.Instance?.PlayUIClick();
            ShowSubPanel(mainButtonsPanel);
        }

        public void OnReturnToTitleClicked()
        {
            AudioManager.Instance?.PlayUIClick();
            ShowSubPanel(confirmReturnDialog);
        }

        public void OnConfirmReturnToTitle()
        {
            AudioManager.Instance?.PlayUIClick();
            if (!Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
            {
                Debug.LogWarning($"[PauseMenuUI] Scene '{mainMenuSceneName}' is not in Build Settings.");
                ShowSubPanel(mainButtonsPanel);
                DialogueUI.Instance?.ShowNotification("Main Menu scene is not available in this build!", 2f);
                return;
            }

            isPaused = false;
            LockPlayerControl(false);
            if (pauseRootPanel != null) pauseRootPanel.SetActive(false);

            if (GameManager.Instance != null)
            {
                GameManager.Instance.ChangeState(GameState.MainMenu);
                GameManager.Instance.LoadScene(mainMenuSceneName);
            }
        }

        public void OnMasterVolumeChanged(float value) => AudioManager.Instance?.SetMasterVolume(value);
        public void OnBGMVolumeChanged(float value) => AudioManager.Instance?.SetBGMVolume(value);
        public void OnSFXVolumeChanged(float value) => AudioManager.Instance?.SetSFXVolume(value);
        public void OnMuteMasterChanged(bool muted) => AudioManager.Instance?.SetMuted(muted);

        public void OnScreenShakeChanged(bool enabled)
        {
            PlayerPrefs.SetInt("Setting_ScreenShake", enabled ? 1 : 0);
            PlayerPrefs.Save();
            OnScreenShakeSettingChanged?.Invoke(enabled);
        }

        private void ShowSubPanel(GameObject activePanel)
        {
            currentSubPanel = activePanel;
            if (mainButtonsPanel != null) mainButtonsPanel.SetActive(activePanel == mainButtonsPanel);
            if (controlsHintsPanel != null) controlsHintsPanel.SetActive(activePanel == controlsHintsPanel);
            if (settingsPanel != null) settingsPanel.SetActive(activePanel == settingsPanel);
            if (confirmReturnDialog != null) confirmReturnDialog.SetActive(activePanel == confirmReturnDialog);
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

        private void LoadSettingsToUI()
        {
            if (masterVolumeSlider != null) masterVolumeSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat("Audio_Master", 1f));
            if (bgmVolumeSlider != null) bgmVolumeSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat("Audio_BGM", 0.8f));
            if (sfxVolumeSlider != null) sfxVolumeSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat("Audio_SFX", 1f));
            if (muteMasterToggle != null) muteMasterToggle.SetIsOnWithoutNotify(PlayerPrefs.GetInt("Audio_Muted", 0) == 1);
            if (screenShakeToggle != null) screenShakeToggle.SetIsOnWithoutNotify(PlayerPrefs.GetInt("Setting_ScreenShake", 1) == 1);
        }
    }
}