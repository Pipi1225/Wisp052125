using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using CradleOfLight.Core.SaveSystem;

namespace CradleOfLight.Core
{
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Core References")]
        [SerializeField] private SaveManager saveManager;

        [Header("State & Bullet Time")]
        [SerializeField] private GameState currentState = GameState.Gameplay;
        [SerializeField] private float bulletTimeScale = 0.1f;

        [Header("Hub Fallback (Survival Mode Game Over)")]
        [SerializeField] private string hubSceneName = "AREA02_TheCradle_Hub";
        [SerializeField] private Vector3 hubSpawnPosition = Vector3.zero;

        private float defaultFixedDeltaTime;
        private GameState stateBeforePause = GameState.Gameplay;

        public GameState CurrentState => currentState;
        public SaveManager SaveManager => saveManager;

        /// <summary>AudioManager, CameraZoomController, HUDController đăng ký lắng nghe</summary>
        public event Action<GameState> OnStateChanged;
        public event Action<bool> OnBulletTimeChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            defaultFixedDeltaTime = Time.fixedDeltaTime;
            if (saveManager == null)
            {
                saveManager = GetComponentInChildren<SaveManager>();
            }
        }

        public void ChangeState(GameState newState)
        {
            if (currentState == newState) return;

            if (newState == GameState.Paused)
            {
                stateBeforePause = currentState;
                Time.timeScale = 0f;
            }
            else if (currentState == GameState.Paused)
            {
                Time.timeScale = (newState == GameState.BulletTime) ? bulletTimeScale : 1f;
                Time.fixedDeltaTime = defaultFixedDeltaTime * Time.timeScale;
            }

            currentState = newState;
            OnStateChanged?.Invoke(currentState);
            Debug.Log($"[GameManager] State -> {currentState}");
        }

        public void SetBulletTime(bool active)
        {
            if (currentState == GameState.Paused || currentState == GameState.Cutscene) return;

            Time.timeScale = active ? bulletTimeScale : 1f;
            Time.fixedDeltaTime = defaultFixedDeltaTime * Time.timeScale;

            ChangeState(active ? GameState.BulletTime : GameState.Gameplay);
            OnBulletTimeChanged?.Invoke(active);
        }

        public void ResumeFromPause()
        {
            if (currentState == GameState.Paused)
            {
                ChangeState(stateBeforePause);
            }
        }

        public void LoadScene(string sceneName, Action onLoaded = null)
        {
            StartCoroutine(LoadSceneAsync(sceneName, onLoaded));
        }

        public IEnumerator LoadSceneAsync(string sceneName, Action onLoaded = null)
        {
            // Khôi phục tốc độ thời gian trước khi chuyển cảnh
            Time.timeScale = 1f;
            Time.fixedDeltaTime = defaultFixedDeltaTime;

            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
            while (op != null && !op.isDone)
            {
                yield return null;
            }

            onLoaded?.Invoke();
        }

        public void TriggerGameOver()
        {
            ChangeState(GameState.GameOver);

            // Luật Survival Mode (GDD 4.7): Ép ghi đè tọa độ về Hub + Autosave tức thì chống Alt+F4
            if (saveManager != null && saveManager.CurrentData.gameMode == "Survival")
            {
                saveManager.CurrentData.currentSceneName = hubSceneName;
                saveManager.CurrentData.lastCheckpointPosition = hubSpawnPosition;
                saveManager.CurrentData.currentHealth = 3;
                saveManager.TriggerAutosave();
            }
        }

        public void TriggerVictory()
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = defaultFixedDeltaTime;
            ChangeState(GameState.Victory);
            if (saveManager != null)
            {
                saveManager.TriggerAutosave();
            }
        }
    }
}