using UnityEngine;
using CradleOfLight.Core;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Environment.Interfaces;
using CradleOfLight.Player;
using CradleOfLight.UI;

namespace CradleOfLight.Environment.Interactables
{
    /// <summary>
    /// Cổng chuyển cảnh giữa các màn chơi (VD: cuối Phòng 5 LVL-01 -> AREA02_TheCradle_Hub).
    /// Tự lưu tọa độ xuất phát tại Scene mới, gọi Autosave và chuyển cảnh mượt qua GameManager.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class ScenePortalTrigger : MonoBehaviour, IInteractable
    {
        [Header("Destination")]
        [SerializeField] private string targetSceneName = "AREA02_TheCradle_Hub";
        [SerializeField] private Vector3 targetSpawnPosition = Vector3.zero;
        [Tooltip("Hướng mặt của Player khi xuất hiện ở Scene mới (1 = Phải, -1 = Trái).")]
        [SerializeField] private int spawnFacingDirection = 1;
        [SerializeField] private bool saveDestinationAsCheckpoint = true;

        [Header("Transition Feel (Fade & Walk-in / Walk-out)")]
        [SerializeField] private float fadeDuration = 0.3f;
        [Tooltip("Hướng tự bước vào bóng tối lúc tối dần (-1 = Trái, 1 = Phải, 0 = Tự suy từ hướng Player chạm cổng).")]
        [SerializeField] private float walkIntoPortalDirX = 0f;
        [Tooltip("Tỉ lệ tốc độ chạy khi tự bước vào/ra cổng (0.85 = 85% tốc độ chạy bình thường).")]
        [SerializeField, Range(0.2f, 1.0f)] private float autoWalkSpeedFactor = 0.85f;
        [Tooltip("Thời gian Player tự bước ra khỏi bóng tối ở Scene mới trước khi trả quyền điều khiển.")]
        [SerializeField, Min(0f)] private float walkOutDuration = 0.4f;

        [Header("Activation Mode")]
        [Tooltip("False: đi chạm vào Trigger là chuyển cảnh ngay. True: người chơi bấm [F] mới chuyển cảnh.")]
        [SerializeField] private bool requireInteractKey = false;
        [SerializeField] private string interactPromptLabel = "Enter"; //"Tiến tới Cội Nguồn Ánh Sáng";

        private bool isTransitioning = false;

        public string InteractionPrompt => (requireInteractKey && !isTransitioning) ? interactPromptLabel : string.Empty;
        public float HoldDuration => 0f;

        private void Awake()
        {
            GetComponent<Collider2D>().isTrigger = true;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (requireInteractKey || isTransitioning) return;
            if (GameManager.Instance != null && GameManager.Instance.IsTransitioningScene) return;
            if (!other.CompareTag("Player")) return;

            TriggerSceneTransition(other.GetComponent<PlayerController>());
        }

        public void Interact()
        {
            if (!requireInteractKey || isTransitioning) return;
            if (GameManager.Instance != null && GameManager.Instance.IsTransitioningScene) return;
            TriggerSceneTransition(FindAnyObjectByType<PlayerController>());
        }

        public void Highlight(bool state)
        {
            // Có thể mở rộng bật Outline/VFX cổng khi đứng gần nếu requireInteractKey = true
        }

        private void TriggerSceneTransition(PlayerController player)
        {
            if (isTransitioning) return;
            if (GameManager.Instance != null && GameManager.Instance.IsTransitioningScene) return;

            if (string.IsNullOrWhiteSpace(targetSceneName))
            {
                Debug.LogWarning("[ScenePortalTrigger] Chưa nhập Target Scene Name!", this);
                return;
            }

            if (!Application.CanStreamedLevelBeLoaded(targetSceneName))
            {
                Debug.LogWarning($"[ScenePortalTrigger] Scene '{targetSceneName}' chưa được đăng ký trong Build Settings!", this);
                DialogueUI.Instance?.ShowNotification($"Scene '{targetSceneName}' chưa có trong Build Settings!");
                return;
            }

            isTransitioning = true;

            if (player != null)
            {
                float walkInDir = ResolveWalkInDirection(player);
                player.SetAutoWalk(true, walkInDir * autoWalkSpeedFactor);
            }

            // Lưu ra biến cục bộ vì GameObject ScenePortalTrigger ở Scene cũ sẽ bị Destroy sau khi LoadScene xong
            bool shouldSave = saveDestinationAsCheckpoint;
            string destScene = targetSceneName;
            Vector3 spawnPos = targetSpawnPosition;
            int facingDir = spawnFacingDirection;

            // Cập nhật sẵn dữ liệu trong RAM trước khi load để các script Start() ở Scene mới đọc đúng
            if (shouldSave && SaveManager.Instance != null && SaveManager.Instance.CurrentData != null)
            {
                SaveManager.Instance.CurrentData.currentSceneName = destScene;
                SaveManager.Instance.CurrentData.lastCheckpointPosition = spawnPos;
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.LoadSceneWithFade(
                    destScene,
                    spawnPos,
                    facingDir,
                    fadeDuration,
                    () =>
                    {
                        if (shouldSave && SaveManager.Instance != null && SaveManager.Instance.CurrentData != null)
                        {
                            SaveManager.Instance.CurrentData.currentSceneName = destScene;
                            SaveManager.Instance.CurrentData.lastCheckpointPosition = spawnPos;
                            SaveManager.Instance.TriggerAutosave();
                        }
                    },
                    walkOutDuration,
                    autoWalkSpeedFactor);
            }
            else
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(destScene);
            }
        }

        private float ResolveWalkInDirection(PlayerController player)
        {
            if (Mathf.Abs(walkIntoPortalDirX) > 0.01f)
            {
                return Mathf.Sign(walkIntoPortalDirX);
            }

            float deltaX = transform.position.x - player.transform.position.x;
            if (Mathf.Abs(deltaX) > 0.05f)
            {
                return Mathf.Sign(deltaX);
            }

            if (player.Movement != null && player.Movement.FacingDirection != 0)
            {
                return player.Movement.FacingDirection;
            }

            return spawnFacingDirection >= 0 ? 1f : -1f;
        }
    }
}