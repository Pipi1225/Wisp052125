using System;
using UnityEngine;
using CradleOfLight.Environment.Interfaces;
using CradleOfLight.Player;

namespace CradleOfLight.Environment.Hazards
{
    /// <summary>
    /// Dark spikes hazard: deals 1 HP (Campaign) or 1 Life (Survival), knockback 0.2s + safe ledge respawn + 1.5s i-frames.
    /// Supports continuous damage after i-frames expire if the Player remains standing on the spikes.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class DarkSpikes : MonoBehaviour
    {
        [Header("Hazard Settings")]
        [SerializeField] private int damageAmount = 1;
        [SerializeField] private bool respawnToSafeGround = true;

        /// <summary>
        /// PlayerStats subscribes to this event when integrated (player, damage, sourcePos, respawnToSafeGround).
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

            Debug.Log($"[DarkSpikes] Player hit spikes! Damage: {damageAmount} | RespawnSafeGround: {respawnToSafeGround}");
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