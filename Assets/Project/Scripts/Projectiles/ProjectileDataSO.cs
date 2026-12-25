using UnityEngine;

namespace CradleOfLight.Projectiles
{
    /// <summary>
    /// Data-driven configuration (ScriptableObject) for Light Projectile types (Base, Flame, Flora).
    /// </summary>
    [CreateAssetMenu(fileName = "NewProjectileData", menuName = "Cradle of Light/Projectiles/Projectile Data")]
    public class ProjectileDataSO : ScriptableObject
    {
        [Header("Identity")]
        public string projectileName = "BaseLightBullet";

        [Header("Ballistics & Reflection")]
        [Min(0.1f)] public float baseSpeed = 16.0f;
        [Min(0)] public int maxBounceLimit = 3;
        [Min(0.1f)] public float lifeTime = 5.0f;
        [Min(0.01f)] public float circleCastRadius = 0.1f;

        [Header("Damage & AOE Explosion")]
        [Min(0.1f)] public float baseExplosionRadius = 1.5f;
        [Min(1)] public int baseDamage = 1;
        [Min(1)] public int empoweredDamage = 2;
    }
}
