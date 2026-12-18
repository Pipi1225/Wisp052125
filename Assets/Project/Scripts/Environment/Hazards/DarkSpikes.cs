using System;
using UnityEngine;
using CradleOfLight.Environment.Interfaces;
using CradleOfLight.Player;

namespace CradleOfLight.Environment.Hazards
{
    /// <summary>
    /// Bãi gai đen: gây 1 HP (Campaign) hoặc 1 Mạng (Survival), đẩy lùi 0.2s + tái tạo mỏm an toàn + 1.5s i-frames.
    /// Hỗ trợ trừ máu liên tục sau khi hết i-frames nếu Player vẫn đứng yên trên bãi gai.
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

        private GameObject overlappingPlayer;

        private void OnDisable()
        {
            overlappingPlayer = null;
        }

        private void Update()
        {
            if (overlappingPlayer != null)
            {
                TriggerSpikeHit(overlappingPlayer);
            }
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (collision.gameObject.CompareTag("Player"))
            {
                overlappingPlayer = collision.gameObject;
                TriggerSpikeHit(overlappingPlayer);
            }
        }

        private void OnCollisionStay2D(Collision2D collision)
        {
            if (collision.gameObject.CompareTag("Player"))
            {
                overlappingPlayer = collision.gameObject;
                TriggerSpikeHit(overlappingPlayer);
            }
        }

        private void OnCollisionExit2D(Collision2D collision)
        {
            if (collision.gameObject == overlappingPlayer)
            {
                overlappingPlayer = null;
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.CompareTag("Player"))
            {
                overlappingPlayer = other.gameObject;
                TriggerSpikeHit(overlappingPlayer);
            }
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (other.CompareTag("Player"))
            {
                overlappingPlayer = other.gameObject;
                TriggerSpikeHit(overlappingPlayer);
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (other.gameObject == overlappingPlayer)
            {
                overlappingPlayer = null;
            }
        }

        private void TriggerSpikeHit(GameObject player)
        {
            if (player == null) return;

            if (player.TryGetComponent<PlayerStats>(out var stats))
            {
                if (stats.IsInvulnerable || stats.IsDead) return;
            }

            Debug.Log($"[DarkSpikes] Player chạm gai! Sát thương: {damageAmount} | RespawnSafeGround: {respawnToSafeGround}");
            if (OnPlayerHitSpikes != null)
            {
                OnPlayerHitSpikes.Invoke(player, damageAmount, transform.position, respawnToSafeGround);
            }
            else if (player.TryGetComponent<IDamageable>(out var damageable))
            {
                damageable.TakeDamage(damageAmount);
            }
        }
    }
}