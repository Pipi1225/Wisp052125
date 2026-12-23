using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using CradleOfLight.Core;
using CradleOfLight.Core.SaveSystem;

namespace CradleOfLight.UI.WorldMap
{
    /// <summary>
    /// Tracks the Player's live world position across all stitched regions and smoothly clears
    /// Fog-of-War cells (Method A) in WorldState so exploration persists in the Save file.
    /// Attach to GameManager.prefab (DontDestroyOnLoad).
    /// </summary>
    public class WorldMapTracker : MonoBehaviour
    {
        public static WorldMapTracker Instance { get; private set; }

        [Header("World Map Configuration")]
        [SerializeField] private WorldMapConfigSO mapConfig;

        [Header("Fog-of-War Reveal Settings (World Units)")]
        [Tooltip("Radius around the Player revealed as they explore (approx. camera half-view = 10-12 units).")]
        [SerializeField, Min(2f)] private float revealRadius = 11.5f;
        [SerializeField, Min(0.05f)] private float sampleInterval = 0.2f;

        private Transform cachedPlayer;
        private string cachedSceneName = string.Empty;
        private float sampleTimer = 0f;

        public WorldMapConfigSO MapConfig => mapConfig;
        public event Action OnFogChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void Start()
        {
            cachedSceneName = SceneManager.GetActiveScene().name;
            TryRevealAtCurrentPlayer();
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            cachedSceneName = scene.name;
            cachedPlayer = null;
            sampleTimer = 0f;
            TryRevealAtCurrentPlayer();
        }

        private void Update()
        {
            if (mapConfig == null) return;
            if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.MainMenu) return;

            sampleTimer += Time.unscaledDeltaTime;
            if (sampleTimer < sampleInterval) return;
            sampleTimer = 0f;

            TryRevealAtCurrentPlayer();
        }

        public void SetConfig(WorldMapConfigSO config)
        {
            mapConfig = config;
        }

        public bool TryGetPlayerGlobalPosition(out Vector2 globalPos, out string sceneName)
        {
            sceneName = SceneManager.GetActiveScene().name;
            if (mapConfig == null)
            {
                globalPos = Vector2.zero;
                return false;
            }

            if (cachedPlayer == null)
            {
                GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
                if (playerObj != null) cachedPlayer = playerObj.transform;
            }

            if (cachedPlayer == null)
            {
                globalPos = Vector2.zero;
                return false;
            }

            globalPos = mapConfig.SceneToGlobalWorld(sceneName, cachedPlayer.position);
            return true;
        }

        public void TryRevealAtCurrentPlayer()
        {
            if (mapConfig == null || SaveManager.Instance == null || SaveManager.Instance.WorldState == null) return;
            if (GameManager.Instance != null && (GameManager.Instance.IsTransitioningScene || GameManager.Instance.CurrentState == GameState.MainMenu)) return;

            string activeScene = string.IsNullOrEmpty(cachedSceneName)
                ? SceneManager.GetActiveScene().name
                : cachedSceneName;

            if (!mapConfig.TryGetRegion(activeScene, out _)) return;

            if (!TryGetPlayerGlobalPosition(out Vector2 globalPos, out _)) return;

            RevealAtGlobalPosition(globalPos, revealRadius);
        }

        public void RevealAtGlobalPosition(Vector2 globalPos, float radius)
        {
            if (mapConfig == null || SaveManager.Instance == null || SaveManager.Instance.WorldState == null) return;

            int cs = Mathf.Max(1, mapConfig.fogCellSize);
            mapConfig.GetFogGridDimensions(out int gridW, out int gridH);

            int minGx = Mathf.Max(0, Mathf.FloorToInt((globalPos.x - radius - mapConfig.worldMin.x) / cs));
            int maxGx = Mathf.Min(gridW - 1, Mathf.FloorToInt((globalPos.x + radius - mapConfig.worldMin.x) / cs));
            int minGy = Mathf.Max(0, Mathf.FloorToInt((globalPos.y - radius - mapConfig.worldMin.y) / cs));
            int maxGy = Mathf.Min(gridH - 1, Mathf.FloorToInt((globalPos.y + radius - mapConfig.worldMin.y) / cs));

            float rSq = radius * radius;
            bool changed = false;
            WorldState ws = SaveManager.Instance.WorldState;

            for (int gy = minGy; gy <= maxGy; gy++)
            {
                float cellCenterY = mapConfig.worldMin.y + (gy + 0.5f) * cs;
                float dy = cellCenterY - globalPos.y;
                float dySq = dy * dy;

                for (int gx = minGx; gx <= maxGx; gx++)
                {
                    float cellCenterX = mapConfig.worldMin.x + (gx + 0.5f) * cs;
                    float dx = cellCenterX - globalPos.x;
                    if (dx * dx + dySq <= rSq)
                    {
                        if (ws.RegisterMapCellExplored(gx, gy))
                        {
                            changed = true;
                        }
                    }
                }
            }

            if (changed)
            {
                OnFogChanged?.Invoke();
            }
        }
    }
}
