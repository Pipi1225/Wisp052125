using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using CradleOfLight.Core.SaveSystem;
using UnityEngine.UI;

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

        [Header("Scene Transition Fade")]
        [SerializeField] private float defaultFadeDuration = 0.3f;
        private CanvasGroup screenFaderGroup;
        private bool isTransitioningScene = false;

        public bool IsTransitioningScene => isTransitioningScene;
        public static bool HasPendingPortalSpawn { get; private set; }
        public static Vector3 PendingPortalSpawnPosition { get; private set; }
        public static int PendingPortalFacingDirection { get; private set; } = 1;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }

            Instance = this;
            // DontDestroyOnLoad chỉ hoạt động trên Root GameObject (trong Scene đang đặt GameManager dưới CORE_and_UI)
            if (transform.parent != null)
            {
                transform.SetParent(null, true);
            }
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

        public static bool TryConsumePendingPortalSpawn(out Vector3 spawnPos, out int facingDir)
        {
            if (!HasPendingPortalSpawn)
            {
                spawnPos = Vector3.zero;
                facingDir = 1;
                return false;
            }

            spawnPos = PendingPortalSpawnPosition;
            facingDir = PendingPortalFacingDirection;
            HasPendingPortalSpawn = false;
            return true;
        }

        /// <summary>
        /// Chuyển cảnh mượt kiểu Metroidvania (Hollow Knight):
        /// Player tự bước vào bóng tối lúc Fade Out -> LoadScene -> Player tự bước ra khỏi bóng tối lúc Fade In -> Trả quyền điều khiển.
        /// </summary>
        public void LoadSceneWithFade(
            string sceneName,
            Vector3 spawnPosition,
            int facingDirection = 1,
            float fadeDuration = -1f,
            Action onBeforeFadeIn = null,
            float walkOutDuration = 0.4f,
            float walkOutSpeedFactor = 0.85f)
        {
            if (isTransitioningScene) return;
            float dur = fadeDuration > 0f ? fadeDuration : defaultFadeDuration;
            StartCoroutine(LoadSceneWithFadeRoutine(sceneName, spawnPosition, facingDirection, dur, onBeforeFadeIn, walkOutDuration, walkOutSpeedFactor));
        }

        private IEnumerator LoadSceneWithFadeRoutine(
            string sceneName,
            Vector3 spawnPosition,
            int facingDirection,
            float fadeDuration,
            Action onBeforeFadeIn,
            float walkOutDuration,
            float walkOutSpeedFactor)
        {
            isTransitioningScene = true;
            EnsureScreenFader();

            // 1. Màn hình tối dần (0 -> 1) trong lúc Player ở Scene cũ đang tự bước vào bóng tối
            yield return FadeScreenRoutine(0f, 1f, fadeDuration);

            // 2. Lưu tọa độ spawn chờ cho Player ở Scene mới
            int safeFacing = facingDirection >= 0 ? 1 : -1;
            HasPendingPortalSpawn = true;
            PendingPortalSpawnPosition = spawnPosition;
            PendingPortalFacingDirection = safeFacing;

            // 3. Khôi phục tốc độ thời gian & Load Scene mới
            Time.timeScale = 1f;
            Time.fixedDeltaTime = defaultFixedDeltaTime;

            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
            while (op != null && !op.isDone)
            {
                yield return null;
            }

            // Khóa input & kích hoạt tự bước ra NGAY lập tức trước frame Update đầu tiên của Scene mới
            var newPlayer = FindAnyObjectByType<CradleOfLight.Player.PlayerController>();
            bool doWalkOut = newPlayer != null && walkOutDuration > 0.01f && Mathf.Abs(walkOutSpeedFactor) > 0.01f;
            if (newPlayer != null)
            {
                if (doWalkOut)
                {
                    newPlayer.SetAutoWalk(true, safeFacing * Mathf.Clamp01(walkOutSpeedFactor));
                }
                else
                {
                    newPlayer.SetControlEnabled(false);
                }
            }

            // Chờ 1 frame để Start() của Player và CameraFollow2D hoàn tất định vị
            yield return null;

            onBeforeFadeIn?.Invoke();

            // 4. Màn hình sáng dần lại (1 -> 0) đồng thời Player bước ra khỏi lối hang
            yield return FadeScreenRoutine(1f, 0f, fadeDuration);

            // Nếu walkOutDuration dài hơn fadeDuration -> cho đi thêm phần dư để thấy rõ bước ra khỏi bóng tối
            float extraWalkTime = doWalkOut ? (walkOutDuration - fadeDuration) : 0f;
            if (extraWalkTime > 0.01f)
            {
                yield return new WaitForSecondsRealtime(extraWalkTime);
            }

            if (newPlayer != null)
            {
                if (doWalkOut)
                {
                    newPlayer.SetAutoWalk(false);
                }
                else
                {
                    newPlayer.SetControlEnabled(true);
                }
            }

            ChangeState(GameState.Gameplay);
            isTransitioningScene = false;
        }

        private IEnumerator FadeScreenRoutine(float fromAlpha, float toAlpha, float duration)
        {
            if (screenFaderGroup == null) yield break;

            screenFaderGroup.blocksRaycasts = true;
            float elapsed = 0f;
            float safeDur = Mathf.Max(0.01f, duration);

            while (elapsed < safeDur)
            {
                elapsed += Time.unscaledDeltaTime;
                screenFaderGroup.alpha = Mathf.Lerp(fromAlpha, toAlpha, Mathf.Clamp01(elapsed / safeDur));
                yield return null;
            }

            screenFaderGroup.alpha = toAlpha;
            screenFaderGroup.blocksRaycasts = toAlpha > 0.01f;
        }

        private void EnsureScreenFader()
        {
            if (screenFaderGroup != null) return;

            GameObject canvasObj = new GameObject("SceneTransitionFader");
            canvasObj.transform.SetParent(transform, false);

            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 999;

            screenFaderGroup = canvasObj.AddComponent<CanvasGroup>();
            screenFaderGroup.alpha = 0f;
            screenFaderGroup.interactable = false;
            screenFaderGroup.blocksRaycasts = false;

            GameObject imgObj = new GameObject("BlackOverlay");
            imgObj.transform.SetParent(canvasObj.transform, false);

            Image img = imgObj.AddComponent<Image>();
            img.color = Color.black;
            img.raycastTarget = false;

            RectTransform rt = img.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}