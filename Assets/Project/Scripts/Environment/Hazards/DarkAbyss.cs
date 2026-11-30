using System;
using UnityEngine;

namespace CradleOfLight.Environment.Hazards
{
    /// <summary>
    /// Hố sâu vực thẳm: Campaign Mode tái tạo tức thì tại mỏm đất an toàn gần nhất (0 mất HP);
    /// Survival Mode trừ 1 Mạng rồi tái tạo.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class DarkAbyss : MonoBehaviour
    {
        /// <summary>PlayerStats đăng ký event này để gọi FallIntoAbyss().</summary>
        public static event Action<GameObject> OnPlayerFellIntoAbyss;

        private void Awake()
        {
            GetComponent<Collider2D>().isTrigger = true;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (!other.CompareTag("Player")) return;

            Debug.Log("[DarkAbyss] Player rơi xuống vực sâu -> Kích hoạt tái tạo tại mỏm đất an toàn gần nhất!");
            OnPlayerFellIntoAbyss?.Invoke(other.gameObject);
        }
    }
}