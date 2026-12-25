using System;
using UnityEngine;

namespace CradleOfLight.Environment.Hazards
{
    /// <summary>
    /// Dark abyss pit: in Campaign Mode, immediately respawns at the nearest safe ledge (0 HP lost);
    /// in Survival Mode, deducts 1 Life before respawning.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class DarkAbyss : MonoBehaviour
    {
        /// <summary>PlayerStats subscribes to this event to invoke FallIntoAbyss().</summary>
        public static event Action<GameObject> OnPlayerFellIntoAbyss;

        private void Awake()
        {
            GetComponent<Collider2D>().isTrigger = true;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!other.CompareTag("Player")) return;

            Debug.Log("[DarkAbyss] Player fell into the abyss -> Triggering respawn at the nearest safe ledge!");
            OnPlayerFellIntoAbyss?.Invoke(other.gameObject);
        }
    }
}