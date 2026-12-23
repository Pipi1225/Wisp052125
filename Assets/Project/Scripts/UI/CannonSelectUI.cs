using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using CradleOfLight.Core;
using CradleOfLight.Core.Audio;
using CradleOfLight.Environment.Interactables;
using CradleOfLight.Player;
using CradleOfLight.UI.WorldMap;

namespace CradleOfLight.UI
{
    /// <summary>
    /// Destination selection panel for the Travel Cannon fast-travel system (schema_design 2.9.1).
    /// Dynamically spawns buttons for unlocked stations plus an Exit button to cancel.
    /// </summary>
    public class CannonSelectUI : MonoBehaviour
    {
        public static CannonSelectUI Instance { get; private set; }

        [Header("UI References")]
        [SerializeField] private GameObject panel;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private Transform optionContainer;
        [SerializeField] private Button destinationButtonPrefab;
        [SerializeField] private Button exitButton;

        private readonly List<GameObject> spawnedButtons = new List<GameObject>();
        private TravelCannon currentOrigin;
        private PlayerController cachedPlayer;
        private bool isOpen = false;
        private int openedFrame = -1;

        public bool IsOpen => isOpen;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (panel != null) panel.SetActive(false);
            if (exitButton != null)
            {
                exitButton.onClick.RemoveAllListeners();
                exitButton.onClick.AddListener(CloseMenu);
            }
        }

        private void Update()
        {
            if (!isOpen) return;
            if (Time.frameCount == openedFrame) return;

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                CloseMenu();
            }
        }

        /// <summary>Opens the destination selector: delegates to the interactive World Map if available, falling back to the classic button list.</summary>
        public void OpenMenu(TravelCannon origin, List<CannonStationSO> destinations)
        {
            if (origin == null || destinations == null || destinations.Count == 0) return;

            if (WorldMapUI.Instance != null)
            {
                WorldMapUI.Instance.OpenForCannonTravel(origin, destinations);
                return;
            }

            currentOrigin = origin;
            isOpen = true;
            openedFrame = Time.frameCount;

            LockPlayerControl(true);

            if (panel != null) panel.SetActive(true);
            if (titleText != null)
            {
                string fromName = origin.StationData != null ? origin.StationData.displayName : "Travel Cannon";
                titleText.text = $"SELECT DESTINATION FROM: {fromName}";
            }

            RebuildDestinationButtons(destinations);
        }

        public void OnSelectDestination(CannonStationSO dest)
        {
            if (!isOpen || dest == null || currentOrigin == null) return;

            AudioManager.Instance?.PlayUIClick();
            TravelCannon origin = currentOrigin;
            currentOrigin = null;
            isOpen = false;

            if (panel != null) panel.SetActive(false);
            ClearButtons();

            // Keep player control locked because CannonNetworkManager immediately takes over the launch cutscene
            CannonNetworkManager.Instance?.StartCannonTravel(origin, dest);
        }

        public void CloseMenu()
        {
            if (!isOpen) return;

            AudioManager.Instance?.PlayUIClick();
            isOpen = false;
            currentOrigin = null;

            if (panel != null) panel.SetActive(false);
            ClearButtons();
            LockPlayerControl(false);
        }

        private void RebuildDestinationButtons(List<CannonStationSO> destinations)
        {
            ClearButtons();
            if (optionContainer == null || destinationButtonPrefab == null) return;

            for (int i = 0; i < destinations.Count; i++)
            {
                CannonStationSO dest = destinations[i];
                if (dest == null) continue;

                Button btn = Instantiate(destinationButtonPrefab, optionContainer);
                TextMeshProUGUI label = btn.GetComponentInChildren<TextMeshProUGUI>();
                if (label != null) label.text = dest.displayName;

                CannonStationSO capturedDest = dest;
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() => OnSelectDestination(capturedDest));

                spawnedButtons.Add(btn.gameObject);
            }
        }

        private void ClearButtons()
        {
            for (int i = 0; i < spawnedButtons.Count; i++)
            {
                if (spawnedButtons[i] != null) Destroy(spawnedButtons[i]);
            }
            spawnedButtons.Clear();
        }

        private void LockPlayerControl(bool locked)
        {
            if (cachedPlayer == null) cachedPlayer = FindAnyObjectByType<PlayerController>();
            if (cachedPlayer != null)
            {
                cachedPlayer.SetControlEnabled(!locked);
            }
        }
    }
}