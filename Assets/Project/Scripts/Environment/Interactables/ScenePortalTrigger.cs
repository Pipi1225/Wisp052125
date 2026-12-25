using UnityEngine;
using CradleOfLight.Core;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Environment.Interfaces;
using CradleOfLight.Player;
using CradleOfLight.UI;

namespace CradleOfLight.Environment.Interactables
{
    /// <summary>
    /// Scene transition portal between levels (e.g. end of Room 5 LVL-01 -> AREA02_TheCradle_Hub).
    /// Automatically saves the destination spawn position, triggers Autosave, and transitions smoothly via GameManager.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class ScenePortalTrigger : MonoBehaviour, IInteractable
    {
        [Header("Destination")]
        [SerializeField] private string targetSceneName = "AREA02_TheCradle_Hub";
        [SerializeField] private Vector3 targetSpawnPosition = Vector3.zero;
        [Tooltip("Player facing direction upon spawning in the new scene (1 = Right, -1 = Left).")]
        [SerializeField] private int spawnFacingDirection = 1;
        [SerializeField] private bool saveDestinationAsCheckpoint = true;

        [Header("Transition Feel (Fade & Walk-in / Walk-out)")]
        [SerializeField] private float fadeDuration = 0.3f;
        [Tooltip("Auto-walk direction during fade-out (-1 = Left, 1 = Right, 0 = Auto-infer from where the Player entered).")]
        [SerializeField] private float walkIntoPortalDirX = 0f;
        [Tooltip("Run speed ratio during portal walk-in/walk-out (0.85 = 85% of normal run speed).")]
        [SerializeField, Range(0.2f, 1.0f)] private float autoWalkSpeedFactor = 0.85f;
        [Tooltip("Duration the Player walks out of darkness in the new scene before regaining control.")]
        [SerializeField, Min(0f)] private float walkOutDuration = 0.4f;

        [Header("Activation Mode")]
        [Tooltip("False: touching the trigger transitions immediately. True: player must press [F] to transition.")]
        [SerializeField] private bool requireInteractKey = false;
        [SerializeField] private string interactPromptLabel = "Enter";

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
            // Can be extended to toggle portal Outline/VFX when nearby if requireInteractKey = true
        }

        private void TriggerSceneTransition(PlayerController player)
        {
            if (isTransitioning) return;
            if (GameManager.Instance != null && GameManager.Instance.IsTransitioningScene) return;

            if (string.IsNullOrWhiteSpace(targetSceneName))
            {
                Debug.LogWarning("[ScenePortalTrigger] Target Scene Name is not set!", this);
                return;
            }

            if (!Application.CanStreamedLevelBeLoaded(targetSceneName))
            {
                Debug.LogWarning($"[ScenePortalTrigger] Scene '{targetSceneName}' is not registered in Build Settings!", this);
                DialogueUI.Instance?.ShowNotification($"Scene '{targetSceneName}' is not in Build Settings!");
                return;
            }

            isTransitioning = true;

            if (player != null)
            {
                float walkInDir = ResolveWalkInDirection(player);
                player.SetAutoWalk(true, walkInDir * autoWalkSpeedFactor);
            }

            // Cache into local variables because this ScenePortalTrigger GameObject will be destroyed after LoadScene finishes
            bool shouldSave = saveDestinationAsCheckpoint;
            string destScene = targetSceneName;
            Vector3 spawnPos = targetSpawnPosition;
            int facingDir = spawnFacingDirection;

            // Pre-update in-memory save data before loading so Start() scripts in the new scene read the right values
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