using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Enemies.Base;

namespace CradleOfLight.Core.Audio
{
    /// <summary>
    /// Coordinates BGM (2.0s fade), SFX (2D spatial panning), Bullet Time low-pass filter (0.2s),
    /// and volume settings from PauseMenuUI / MainMenuUI.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        /// <summary>Effective SFX volume (Master * SFX, 0 when muted) so local looping AudioSources like WindZone stay synced with PauseMenuUI.</summary>
        public float EffectiveSFXVolume => isMuted ? 0f : sfxVolume * masterVolume;

        /// <summary>Default gameplay BGM (used as fallback and automatically resumed when leaving MainMenu into gameplay).</summary>
        public SoundData DefaultBGM => defaultBGM;

        [Header("Default BGM (Auto-plays when starting Gameplay)")]
        [SerializeField] private SoundData defaultBGM;
        [SerializeField] private string mainMenuSceneName = "MainMenu";

        [Header("Purified Wind / Hub BGM (M09.06)")]
        [SerializeField] private SoundData purifiedWindBGM;
        [SerializeField] private string hubSceneName = "AREA02_TheCradle_Hub";
        [SerializeField] private string purifiedAreaID = "AREA_Wind";

        [Header("Shared UI Audio")]
        [SerializeField] private SoundData uiClickSFX;

        [Header("Audio Sources & Filters")]
        [SerializeField] private AudioSource bgmSource;
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioLowPassFilter lowPassFilter;

        [Header("Bullet Time & Pause Tuning")]
        [SerializeField] private float normalCutoffFreq = 22000f;
        [SerializeField] private float bulletTimeCutoffFreq = 850f;
        [SerializeField] private float filterTransitionTime = 0.2f;
        [SerializeField] private float spatialPanMaxDistance = 14f;

        private float masterVolume = 1f;
        private float bgmVolume = 0.8f;
        private float sfxVolume = 1f;
        private bool isMuted = false;

        private float currentBgmDataVolume = 1f;
        private float bgmDuckMultiplier = 1f;
        private bool wasInMainMenu = false;
        private Coroutine bgmFadeRoutine;
        private Coroutine lowPassRoutine;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (transform.parent == null) DontDestroyOnLoad(gameObject);

            EnsureAudioComponents();
            LoadVolumeSettings();
            wasInMainMenu = IsMainMenuScene(SceneManager.GetActiveScene().name);
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            BossBase.OnBossDefeated += HandleBossDefeated;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            BossBase.OnBossDefeated -= HandleBossDefeated;
        }

        private void Start()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnBulletTimeChanged += SetLowPassFilter;
                GameManager.Instance.OnStateChanged += HandleGameStateChanged;
            }

            // Do not override MainMenu music when starting the game from MainMenu.unity
            string activeScene = SceneManager.GetActiveScene().name;
            bool inMainMenu = IsMainMenuScene(activeScene);
            if (!inMainMenu && !bgmSource.isPlaying)
            {
                SoundData startBgm = ResolveSceneBGM(activeScene);
                if (startBgm != null) PlayBGM(startBgm, 1.0f);
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            bool isNowMainMenu = IsMainMenuScene(scene.name);

            if (isNowMainMenu)
            {
                bgmDuckMultiplier = 1.0f;
                SetLowPassFilter(false);
                ApplyBgmVolume();
            }
            else
            {
                SoundData desiredBgm = ResolveSceneBGM(scene.name);
                if (desiredBgm != null && (wasInMainMenu || bgmSource.clip != desiredBgm.clip))
                {
                    // Smoothly crossfade when entering gameplay from MainMenu or entering purified Hub
                    float fade = (desiredBgm == purifiedWindBGM) ? 2.0f : 1.5f;
                    PlayBGM(desiredBgm, fade);
                }
            }

            wasInMainMenu = isNowMainMenu;
        }

        private void HandleBossDefeated(BossBase boss)
        {
            if (boss == null || purifiedWindBGM == null) return;
            if (!string.IsNullOrEmpty(purifiedAreaID) &&
                string.Equals(boss.AreaID, purifiedAreaID, StringComparison.OrdinalIgnoreCase))
            {
                PlayBGM(purifiedWindBGM, 2.0f);
            }
        }

        private SoundData ResolveSceneBGM(string sceneName)
        {
            if (purifiedWindBGM != null &&
                !string.IsNullOrEmpty(hubSceneName) &&
                string.Equals(sceneName, hubSceneName, StringComparison.OrdinalIgnoreCase) &&
                IsWindAreaPurified())
            {
                return purifiedWindBGM;
            }

            return defaultBGM;
        }

        private bool IsWindAreaPurified()
        {
            return !string.IsNullOrEmpty(purifiedAreaID) &&
                   SaveManager.Instance != null &&
                   SaveManager.Instance.WorldState != null &&
                   SaveManager.Instance.WorldState.IsAreaPurified(purifiedAreaID);
        }

        private bool IsMainMenuScene(string sceneName)
        {
            return !string.IsNullOrEmpty(mainMenuSceneName) &&
                   string.Equals(sceneName, mainMenuSceneName, StringComparison.OrdinalIgnoreCase);
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnBulletTimeChanged -= SetLowPassFilter;
                GameManager.Instance.OnStateChanged -= HandleGameStateChanged;
            }
        }

        private void EnsureAudioComponents()
        {
            if (bgmSource == null)
            {
                bgmSource = gameObject.AddComponent<AudioSource>();
                bgmSource.loop = true;
                bgmSource.playOnAwake = false;
            }

            if (sfxSource == null)
            {
                sfxSource = gameObject.AddComponent<AudioSource>();
                sfxSource.playOnAwake = false;
            }

            if (lowPassFilter == null)
            {
                lowPassFilter = bgmSource.GetComponent<AudioLowPassFilter>();
                if (lowPassFilter == null) lowPassFilter = bgmSource.gameObject.AddComponent<AudioLowPassFilter>();
            }

            lowPassFilter.cutoffFrequency = normalCutoffFreq;
        }

        public void PlayBGM(SoundData data, float fadeDuration = 2.0f)
        {
            if (data == null || data.clip == null) return;
            if (bgmSource.clip == data.clip && bgmSource.isPlaying) return;

            if (bgmFadeRoutine != null) StopCoroutine(bgmFadeRoutine);
            bgmFadeRoutine = StartCoroutine(FadeBgmRoutine(data, fadeDuration));
        }

        public void PlayUIClick(SoundData overrideSFX = null)
        {
            SoundData clipToPlay = overrideSFX != null ? overrideSFX : uiClickSFX;
            if (clipToPlay != null)
            {
                PlaySFX(clipToPlay);
            }
        }

        public void PlaySFX(SoundData data, Vector3? worldPosition = null)
        {
            if (data == null || data.clip == null || isMuted) return;

            float pan = 0f;
            if (worldPosition.HasValue && Camera.main != null)
            {
                float dx = worldPosition.Value.x - Camera.main.transform.position.x;
                pan = Mathf.Clamp(dx / spatialPanMaxDistance, -0.85f, 0.85f);
            }

            float finalVolume = data.volume * sfxVolume * masterVolume;

            // If trim bounds (startTime / maxDuration) are set -> play via temporary AudioSource with smooth fade-out
            if (data.startTime > 0f || data.maxDuration > 0f)
            {
                StartCoroutine(PlayTrimmedSFXRoutine(data, finalVolume, pan));
                return;
            }

            sfxSource.panStereo = pan;
            sfxSource.pitch = data.pitch;
            sfxSource.PlayOneShot(data.clip, finalVolume);
        }

        private IEnumerator PlayTrimmedSFXRoutine(SoundData data, float startVolume, float pan)
        {
            if (data.clip.loadState == AudioDataLoadState.Unloaded)
            {
                data.clip.LoadAudioData();
            }

            while (data.clip != null && data.clip.loadState == AudioDataLoadState.Loading)
            {
                yield return null;
            }

            if (data.clip == null || data.clip.loadState != AudioDataLoadState.Loaded) yield break;

            float clipLen = data.clip.length;
            float startSec = Mathf.Clamp(data.startTime, 0f, Mathf.Max(0f, clipLen - 0.05f));
            float remaining = clipLen - startSec;
            float playDur = data.maxDuration > 0f ? Mathf.Min(data.maxDuration, remaining) : remaining;
            if (playDur <= 0.02f) yield break;

            GameObject tempObj = new GameObject($"SFX_Trimmed_{data.soundID}");
            tempObj.transform.SetParent(transform);
            AudioSource src = tempObj.AddComponent<AudioSource>();
            src.clip = data.clip;
            src.volume = startVolume;
            src.pitch = data.pitch;
            src.panStereo = pan;
            src.loop = false;
            src.playOnAwake = false;
            src.time = startSec;
            src.Play();

            // Calculate real-time duration accounting for pitch to trim accurately
            float realPlayDur = playDur / Mathf.Max(0.1f, Mathf.Abs(data.pitch));
            float fadeDur = Mathf.Clamp(data.fadeOutDuration, 0f, realPlayDur * 0.5f);
            float holdDur = Mathf.Max(0f, realPlayDur - fadeDur);

            if (holdDur > 0f)
            {
                yield return new WaitForSecondsRealtime(holdDur);
            }

            if (fadeDur > 0f)
            {
                float elapsed = 0f;
                while (elapsed < fadeDur && src != null)
                {
                    elapsed += Time.unscaledDeltaTime;
                    src.volume = Mathf.Lerp(startVolume, 0f, Mathf.Clamp01(elapsed / fadeDur));
                    yield return null;
                }
            }

            if (tempObj != null) Destroy(tempObj);
        }

        public void SetLowPassFilter(bool active)
        {
            if (lowPassRoutine != null) StopCoroutine(lowPassRoutine);
            lowPassRoutine = StartCoroutine(LowPassTransitionRoutine(active));
        }

        [ContextMenu("Test: Play Default BGM")]
        private void TestPlayDefaultBGM() => PlayBGM(defaultBGM, 1.0f);

        [ContextMenu("Test: Bullet Time LowPass ON")]
        private void TestLowPassOn() => SetLowPassFilter(true);

        [ContextMenu("Test: Bullet Time LowPass OFF")]
        private void TestLowPassOff() => SetLowPassFilter(false);

        private void HandleGameStateChanged(GameState state)
        {
            if (state == GameState.Paused)
            {
                bgmDuckMultiplier = 0.5f;
                ApplyBgmVolume();
            }
            else if (state == GameState.Gameplay || state == GameState.MainMenu)
            {
                bgmDuckMultiplier = 1.0f;
                if (state == GameState.MainMenu) SetLowPassFilter(false);
                ApplyBgmVolume();
            }
        }

        private IEnumerator FadeBgmRoutine(SoundData nextData, float duration)
        {
            float half = Mathf.Max(0.1f, duration * 0.5f);

            if (bgmSource.isPlaying)
            {
                float startVol = bgmSource.volume;
                float t = 0f;
                while (t < half)
                {
                    t += Time.unscaledDeltaTime;
                    bgmSource.volume = Mathf.Lerp(startVol, 0f, t / half);
                    yield return null;
                }
            }

            bgmSource.clip = nextData.clip;
            bgmSource.loop = nextData.isLooping;
            bgmSource.pitch = nextData.pitch;
            currentBgmDataVolume = nextData.volume;
            bgmSource.volume = 0f;
            bgmSource.Play();

            float targetVol = GetTargetBgmVolume();
            float elapsed = 0f;
            while (elapsed < half)
            {
                elapsed += Time.unscaledDeltaTime;
                bgmSource.volume = Mathf.Lerp(0f, targetVol, elapsed / half);
                yield return null;
            }
            ApplyBgmVolume();
        }

        private IEnumerator LowPassTransitionRoutine(bool active)
        {
            float startFreq = lowPassFilter.cutoffFrequency;
            float targetFreq = active ? bulletTimeCutoffFreq : normalCutoffFreq;
            float startDuck = bgmDuckMultiplier;
            float targetDuck = active ? 0.5f : 1.0f;

            float elapsed = 0f;
            while (elapsed < filterTransitionTime)
            {
                elapsed += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(elapsed / filterTransitionTime);
                lowPassFilter.cutoffFrequency = Mathf.Lerp(startFreq, targetFreq, k);
                bgmDuckMultiplier = Mathf.Lerp(startDuck, targetDuck, k);
                ApplyBgmVolume();
                yield return null;
            }

            lowPassFilter.cutoffFrequency = targetFreq;
            bgmDuckMultiplier = targetDuck;
            ApplyBgmVolume();
        }

        public void SetMasterVolume(float val)
        {
            masterVolume = Mathf.Clamp01(val);
            PlayerPrefs.SetFloat("Audio_Master", masterVolume);
            ApplyBgmVolume();
        }

        public void SetBGMVolume(float val)
        {
            bgmVolume = Mathf.Clamp01(val);
            PlayerPrefs.SetFloat("Audio_BGM", bgmVolume);
            ApplyBgmVolume();
        }

        public void SetSFXVolume(float val)
        {
            sfxVolume = Mathf.Clamp01(val);
            PlayerPrefs.SetFloat("Audio_SFX", sfxVolume);
        }

        public void SetMuted(bool muted)
        {
            isMuted = muted;
            PlayerPrefs.SetInt("Audio_Muted", muted ? 1 : 0);
            ApplyBgmVolume();
        }

        private void LoadVolumeSettings()
        {
            masterVolume = PlayerPrefs.GetFloat("Audio_Master", 1f);
            bgmVolume = PlayerPrefs.GetFloat("Audio_BGM", 0.8f);
            sfxVolume = PlayerPrefs.GetFloat("Audio_SFX", 1f);
            isMuted = PlayerPrefs.GetInt("Audio_Muted", 0) == 1;
            ApplyBgmVolume();
        }

        private float GetTargetBgmVolume() => isMuted ? 0f : currentBgmDataVolume * bgmVolume * masterVolume * bgmDuckMultiplier;
        private void ApplyBgmVolume()
        {
            if (bgmSource != null) bgmSource.volume = GetTargetBgmVolume();
        }
    }
}
