using System.Collections.Generic;
using UnityEngine;
using CradleOfLight.Environment.Interfaces;

namespace CradleOfLight.Environment.Puzzles
{
    /// <summary>
    /// Bệ Đá Ánh Sáng (LVL-01 Phòng 1): Tinh linh lướt chạm vào bệ sẽ kích hoạt
    /// Animator chuẩn (Bool "IsActivated" = true) để chạy clip lún nút và mở cửa đá phong ấn.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class LightPressurePad : MonoBehaviour
    {
        private static readonly int IsActivatedHash = Animator.StringToHash("IsActivated");

        [Header("Targets (Kéo SealGate vào đây)")]
        [SerializeField] private List<MonoBehaviour> targetBehaviours = new List<MonoBehaviour>();

        [Header("Animation (Chuẩn Unity Animator)")]
        [SerializeField] private Animator padAnimator;

        [Header("Fallback Grey-box (Chỉ chạy khi chưa gắn Animator)")]
        [SerializeField] private SpriteRenderer padRenderer;
        [SerializeField] private Color inactiveColor = new Color(0.4f, 0.6f, 0.7f);
        [SerializeField] private Color activeColor = new Color(1f, 0.9f, 0.4f);

        private readonly List<IActivatable> targets = new List<IActivatable>();
        private bool isActivated = false;

        private void Awake()
        {
            GetComponent<Collider2D>().isTrigger = true;
            if (padAnimator == null) padAnimator = GetComponentInChildren<Animator>();
            if (padRenderer == null) padRenderer = GetComponentInChildren<SpriteRenderer>();

            targets.Clear();
            foreach (var mb in targetBehaviours)
            {
                if (mb is IActivatable activatable)
                {
                    targets.Add(activatable);
                }
            }

            if (padAnimator != null)
            {
                if (padRenderer != null) padRenderer.color = Color.white;
                padAnimator.SetBool(IsActivatedHash, false);
            }
            else if (padRenderer != null)
            {
                padRenderer.color = inactiveColor;
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (isActivated) return;
            if (!other.CompareTag("Player")) return;

            ActivatePad();
        }

        [ContextMenu("Test: Activate Pad (Giả lập đạp lên bệ)")]
        public void ActivatePad()
        {
            if (isActivated) return;
            isActivated = true;

            if (padAnimator != null)
            {
                padAnimator.SetBool(IsActivatedHash, true);
            }
            else if (padRenderer != null)
            {
                padRenderer.color = activeColor;
            }

            foreach (var target in targets)
            {
                target.Activate();
            }
        }
    }
}