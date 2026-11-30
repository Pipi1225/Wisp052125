using System;
using UnityEngine;
using CradleOfLight.Environment.Interfaces;

namespace CradleOfLight.Environment.Hazards
{
    /// <summary>
    /// Bãi gai đen: gây 1 HP (Campaign) hoặc 1 Mạng (Survival), đẩy lùi 0.2s + tái tạo mỏm an toàn + 1.5s i-frames.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class DarkSpikes : MonoBehaviour
    {
        [Header("Hazard Settings")]
        [SerializeField] private int damageAmount = 1;
        [SerializeField] private bool respawnToSafeGround = true;

        /// <summary>
        /// PlayerStats sẽ đăng ký event này khi ghép code (player, damage, sourcePos, respawnToSafeGround).
        /// </summary>
        public static event Action<GameObject, int, Vector2, bool> OnPlayerHitSpikes;

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (collision.gameObject.CompareTag("Player"))
            {
                TriggerSpikeHit(collision.gameObject);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.CompareTag("Player"))
            {
                TriggerSpikeHit(other.gameObject);
            }
        }

        private void TriggerSpikeHit(GameObject player)
        {
            Debug.Log($"[DarkSpikes] Player chạm gai! Sát thương: {damageAmount} | RespawnSafeGround: {respawnToSafeGround}");

            // Nếu Player implement IDamageable thì gọi trực tiếp, đồng thời bắn event đầy đủ thông số cho PlayerStats
            if (player.TryGetComponent<IDamageable>(out var damageable))
            {
                damageable.TakeDamage(damageAmount);
            }

            OnPlayerHitSpikes?.Invoke(player, damageAmount, transform.position, respawnToSafeGround);
        }
    }
}