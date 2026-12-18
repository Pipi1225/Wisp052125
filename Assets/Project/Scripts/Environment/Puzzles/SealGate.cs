using System.Collections;
using UnityEngine;
using CradleOfLight.Core.Audio;
using CradleOfLight.Core.SaveSystem;
using CradleOfLight.Environment.Interfaces;

namespace CradleOfLight.Environment.Puzzles
{
    /// <summary>
    /// Cửa phong ấn đá 2 chiều: mở vĩnh viễn và kích hoạt Autosave khi Player đi qua.
    /// </summary>
    public class SealGate : MonoBehaviour, IActivatable
    {
        private static readonly int IsOpenHash = Animator.StringToHash("IsOpen");

        [Header("Gate Identity")]
        [SerializeField] private string gateID = "GATE_LVL01_Room1";
        [SerializeField] private bool isOpen = false;

        [Header("Movement & Colliders")]
        [SerializeField] private Transform gateDoorTransform;
        [SerializeField] private Collider2D barrierCollider;
        [Tooltip("False = tắt collider khi mở (cửa bình thường). True = giữ nguyên collider Ground để dùng cửa làm cầu/bệ đứng sau khi nâng lên.")]
        [SerializeField] private bool keepColliderWhenOpen = false;
        [SerializeField] private Vector3 openOffset = new Vector3(0f, 3.0f, 0f);
        [SerializeField] private float slideSpeed = 4.0f;

        [Header("Animation (Chuẩn Unity Animator)")]
        [SerializeField] private Animator gateAnimator;
        [SerializeField] private SpriteRenderer gateRenderer;

        [Header("Audio")]
        [SerializeField] private SoundData gateOpenSFX;

        private Vector3 closedPos;
        private Vector3 openPos;
        private Coroutine slideRoutine;

        public bool IsOpen => isOpen;
        public string GateID => gateID;

        private void Awake()
        {
            if (gateDoorTransform == null) gateDoorTransform = transform;
            if (gateAnimator == null) gateAnimator = gateDoorTransform.GetComponentInChildren<Animator>();
            if (gateRenderer == null) gateRenderer = gateDoorTransform.GetComponentInChildren<SpriteRenderer>();

            closedPos = gateDoorTransform.localPosition;
            openPos = closedPos + openOffset;

            if (gateAnimator != null)
            {
                if (gateRenderer != null) gateRenderer.color = Color.white;
                gateAnimator.SetBool(IsOpenHash, isOpen);
            }
        }

        private void Start()
        {
            // Tự động mở lại cửa nếu file Save / WorldState đã ghi nhận mở trước đó
            if (SaveManager.Instance != null && SaveManager.Instance.WorldState.IsGateOpened(gateID))
            {
                OpenGate(instant: true);
            }
        }

        public void Activate()
        {
            OpenGate(instant: false);
        }

        public void Deactivate()
        {
            // Cửa phong ấn 2 chiều giữ mở vĩnh viễn sau khi đã mở (theo GDD 4.1)
            // Chỉ đóng lại nếu bạn tạo biến thể cổng hẹn giờ không có gateID
            if (string.IsNullOrEmpty(gateID))
            {
                CloseGate();
            }
        }

        [ContextMenu("Test: Open Gate")]
        public void OpenGate(bool instant = false)
        {
            if (isOpen && !instant) return;
            isOpen = true;

            if (barrierCollider != null && !keepColliderWhenOpen) barrierCollider.enabled = false;
            if (gateAnimator != null) gateAnimator.SetBool(IsOpenHash, true);

            if (SaveManager.Instance != null && !string.IsNullOrEmpty(gateID))
            {
                SaveManager.Instance.WorldState.RegisterGateOpened(gateID);
            }

            if (instant)
            {
                gateDoorTransform.localPosition = openPos;
            }
            else
            {
                AudioManager.Instance?.PlaySFX(gateOpenSFX, transform.position);
                if (slideRoutine != null) StopCoroutine(slideRoutine);
                slideRoutine = StartCoroutine(SlideDoorRoutine(openPos));
            }
        }

        private void CloseGate()
        {
            isOpen = false;
            if (barrierCollider != null) barrierCollider.enabled = true;
            if (gateAnimator != null) gateAnimator.SetBool(IsOpenHash, false);
            if (slideRoutine != null) StopCoroutine(slideRoutine);
            slideRoutine = StartCoroutine(SlideDoorRoutine(closedPos));
        }

        private IEnumerator SlideDoorRoutine(Vector3 targetLocalPos)
        {
            while (Vector3.Distance(gateDoorTransform.localPosition, targetLocalPos) > 0.01f)
            {
                gateDoorTransform.localPosition = Vector3.MoveTowards(
                    gateDoorTransform.localPosition,
                    targetLocalPos,
                    slideSpeed * Time.deltaTime
                );
                yield return null;
            }
            gateDoorTransform.localPosition = targetLocalPos;
        }

        /// <summary>Gắn một BoxCollider2D (IsTrigger = true) ở khung cửa để bắt sự kiện Player đi qua</summary>
        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!isOpen) return;
            if (other.CompareTag("Player"))
            {
                OnPlayerPassThrough();
            }
        }

        public void OnPlayerPassThrough()
        {
            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.TriggerAutosave();
            }
        }
    }
}