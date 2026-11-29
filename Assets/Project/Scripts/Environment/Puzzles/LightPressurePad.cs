using System.Collections.Generic;
using UnityEngine;
using CradleOfLight.Environment.Interfaces;

namespace CradleOfLight.Environment.Puzzles
{
    /// <summary>
    /// Bệ Đá Ánh Sáng (LVL-01 Phòng 1): Tinh linh lướt chạm vào bệ sẽ mở cửa đá.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class LightPressurePad : MonoBehaviour
    {
        [Header("Targets (Kéo SealGate vào đây)")]
        [SerializeField] private List<MonoBehaviour> targetBehaviours = new List<MonoBehaviour>();

        [Header("Visual Feedback (Tùy chọn)")]
        [SerializeField] private SpriteRenderer padRenderer;
        [SerializeField] private Color inactiveColor = new Color(0.4f, 0.6f, 0.7f);
        [SerializeField] private Color activeColor = new Color(1f, 0.9f, 0.4f);

        private readonly List<IActivatable> targets = new List<IActivatable>();
        private bool isActivated = false;

        private void Awake()
        {
            GetComponent<Collider2D>().isTrigger = true;
            foreach (var mb in targetBehaviours)
            {
                if (mb is IActivatable activatable)
                {
                    targets.Add(activatable);
                }
            }
            if (padRenderer != null) padRenderer.color = inactiveColor;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (isActivated) return;
            if (!other.CompareTag("Player")) return;

            isActivated = true;
            if (padRenderer != null) padRenderer.color = activeColor;

            foreach (var target in targets)
            {
                target.Activate();
            }
        }
    }
}