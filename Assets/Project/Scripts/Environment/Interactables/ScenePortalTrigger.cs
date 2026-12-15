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
        [SerializeField] private bool saveDestinationAsCheckpoint = true;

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
            if (!other.CompareTag("Player")) return;

            TriggerSceneTransition(other.GetComponent<PlayerController>());
        }

        public void Interact()
        {
            if (!requireInteractKey || isTransitioning) return;
            TriggerSceneTransition(FindAnyObjectByType<PlayerController>());
        }

        public void Highlight(bool state)
        {
            // Có thể mở rộng bật Outline/VFX cổng khi đứng gần nếu requireInteractKey = true
        }

        private void TriggerSceneTransition(PlayerController player)
        {
            if (isTransitioning) return;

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
                player.SetControlEnabled(false);
            }

            if (saveDestinationAsCheckpoint && SaveManager.Instance != null && SaveManager.Instance.CurrentData != null)
            {
                SaveManager.Instance.CurrentData.currentSceneName = targetSceneName;
                SaveManager.Instance.CurrentData.lastCheckpointPosition = targetSpawnPosition;
                SaveManager.Instance.TriggerAutosave();
            }

            if (GameManager.Instance != null)
            {
                GameManager.Instance.LoadScene(targetSceneName, () =>
                {
                    GameManager.Instance.ChangeState(GameState.Gameplay);
                });
            }
            else
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(targetSceneName);
            }
        }
    }
}