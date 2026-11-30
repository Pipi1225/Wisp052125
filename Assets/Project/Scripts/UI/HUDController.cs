using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CradleOfLight.Core;
using CradleOfLight.Core.SaveSystem;

namespace CradleOfLight.UI
{
    /// <summary>
    /// HUD tối giản (GDD 9.1): 3 đốm sáng HP/Lives, Thanh Mana (vạch chia 20), Light Shards (max 999),
    /// Icon hướng gió, Vignette Bullet Time và Icon Autosave xoay 1.5s.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        [Header("Root & Cutscene Fade")]
        [SerializeField] private CanvasGroup hudRootGroup;
        [SerializeField] private float hudFadeSpeed = 5f;

        [Header("Health / Lives (3 Đốm sáng)")]
        [SerializeField] private Image[] healthOrbs;
        [SerializeField] private Color orbActiveColor = new Color(1f, 0.9f, 0.45f, 1f);
        [SerializeField] private Color orbEmptyColor = new Color(0.35f, 0.35f, 0.4f, 0.35f);
        [SerializeField] private Color orbCriticalColor = new Color(1f, 0.3f, 0.3f, 1f);

        [Header("Mana Bar")]
        [SerializeField] private Slider manaBar;
        [SerializeField] private Image manaBorderImage;
        [SerializeField] private Color manaNormalBorder = Color.white;
        [SerializeField] private Color manaLowFlashColor = Color.red;

        [Header("Counters & Indicators")]
        [SerializeField] private TextMeshProUGUI lightShardCounter;
        [SerializeField] private GameObject windDirectionIcon;
        [SerializeField] private CanvasGroup bulletTimeVignette;
        [SerializeField] private GameObject autosaveIcon;
        [SerializeField] private float autosaveDisplayDuration = 1.5f;
        [SerializeField] private float autosaveSpinSpeed = 240f;

        private bool isCriticalHealth = false;
        private float targetHudAlpha = 1f;
        private float targetVignetteAlpha = 0f;
        private Coroutine lowManaRoutine;
        private Coroutine autosaveRoutine;

        private void Start()
        {
            if (autosaveIcon != null) autosaveIcon.SetActive(false);
            if (windDirectionIcon != null) windDirectionIcon.SetActive(false);
            if (bulletTimeVignette != null) bulletTimeVignette.alpha = 0f;

            // Tự động kết nối vào GameManager & SaveManager đã tạo ở Phase 1A
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnStateChanged += HandleGameStateChanged;
                GameManager.Instance.OnBulletTimeChanged += HandleBulletTimeChanged;
            }

            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.OnAutosaveTriggered += ShowAutosaveIndicator;
            }

            // Khởi tạo giá trị mặc định lúc mở game
            UpdateHealth(3);
            UpdateMana(100f, 100f);
            UpdateShards(0);
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnStateChanged -= HandleGameStateChanged;
                GameManager.Instance.OnBulletTimeChanged -= HandleBulletTimeChanged;
            }

            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.OnAutosaveTriggered -= ShowAutosaveIndicator;
            }
        }

        private void Update()
        {
            // Dùng Time.unscaledDeltaTime để HUD mượt kể cả khi Bullet Time (0.1x) hoặc Pause (0x)
            float dt = Time.unscaledDeltaTime;

            if (hudRootGroup != null)
            {
                hudRootGroup.alpha = Mathf.MoveTowards(hudRootGroup.alpha, targetHudAlpha, hudFadeSpeed * dt);
            }

            if (bulletTimeVignette != null)
            {
                bulletTimeVignette.alpha = Mathf.MoveTowards(bulletTimeVignette.alpha, targetVignetteAlpha, 6f * dt);
            }

            // Nhấp nháy đỏ nhẹ khi chỉ còn đúng 1 HP nguy cấp (GDD 9.1)
            if (isCriticalHealth && healthOrbs != null && healthOrbs.Length > 0 && healthOrbs[0] != null)
            {
                float pulse = (Mathf.Sin(Time.unscaledTime * 8f) + 1f) * 0.5f;
                healthOrbs[0].color = Color.Lerp(orbActiveColor, orbCriticalColor, pulse);
            }

            if (autosaveIcon != null && autosaveIcon.activeSelf)
            {
                autosaveIcon.transform.Rotate(0f, 0f, -autosaveSpinSpeed * dt);
            }
        }

        public void UpdateHealth(int currentHP)
        {
            isCriticalHealth = (currentHP == 1);

            if (healthOrbs == null) return;
            for (int i = 0; i < healthOrbs.Length; i++)
            {
                if (healthOrbs[i] == null) continue;
                healthOrbs[i].color = (i < currentHP) ? orbActiveColor : orbEmptyColor;
            }
        }

        public void UpdateMana(float currentMana, float maxMana = 100f)
        {
            if (manaBar == null) return;
            manaBar.maxValue = maxMana;
            manaBar.value = Mathf.Clamp(currentMana, 0f, maxMana);
        }

        public void UpdateShards(int count)
        {
            if (lightShardCounter != null)
            {
                lightShardCounter.text = Mathf.Clamp(count, 0, 999).ToString();
            }
        }

        /// <summary>Gọi khi bắn nhưng Mana < 20: nháy viền đỏ 0.4s (GDD 9.6).</summary>
        [ContextMenu("Test: Low Mana Flash")]
        public void FlashLowMana()
        {
            if (manaBorderImage == null) return;
            if (lowManaRoutine != null) StopCoroutine(lowManaRoutine);
            lowManaRoutine = StartCoroutine(LowManaFlashRoutine());
        }

        public void SetWindIndicator(bool active, Vector2 windDirection)
        {
            if (windDirectionIcon == null) return;
            windDirectionIcon.SetActive(active);
            if (active && windDirection.sqrMagnitude > 0.01f)
            {
                float angle = Mathf.Atan2(windDirection.y, windDirection.x) * Mathf.Rad2Deg;
                windDirectionIcon.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            }
        }

        public void SetHUDVisible(bool visible)
        {
            targetHudAlpha = visible ? 1f : 0f;
        }

        [ContextMenu("Test: Show Autosave Indicator")]
        public void ShowAutosaveIndicator()
        {
            if (autosaveIcon == null) return;
            if (autosaveRoutine != null) StopCoroutine(autosaveRoutine);
            autosaveRoutine = StartCoroutine(AutosaveIndicatorRoutine());
        }

        private void HandleGameStateChanged(GameState newState)
        {
            // Tự động ẩn HUD trong Cutscene / MainMenu (GDD 9.1)
            bool show = (newState != GameState.Cutscene && newState != GameState.MainMenu && newState != GameState.Boot);
            SetHUDVisible(show);
        }

        private void HandleBulletTimeChanged(bool active)
        {
            targetVignetteAlpha = active ? 1f : 0f;
        }

        private IEnumerator LowManaFlashRoutine()
        {
            manaBorderImage.color = manaLowFlashColor;
            yield return new WaitForSecondsRealtime(0.4f);
            manaBorderImage.color = manaNormalBorder;
        }

        private IEnumerator AutosaveIndicatorRoutine()
        {
            autosaveIcon.SetActive(true);
            yield return new WaitForSecondsRealtime(autosaveDisplayDuration);
            autosaveIcon.SetActive(false);
        }

        [ContextMenu("Test: Set HP = 1 (Nhấp nháy nguy cấp)")]
        private void TestCriticalHP() => UpdateHealth(1);

        [ContextMenu("Test: Set HP = 3 (Đầy máu)")]
        private void TestFullHP() => UpdateHealth(3);
    }
}