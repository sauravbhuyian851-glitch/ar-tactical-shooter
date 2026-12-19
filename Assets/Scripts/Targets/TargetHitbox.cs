using UnityEngine;

namespace ARShooter.Targets
{
    /// <summary>
    /// Collider-level hitbox for virtual AR targets (supports critical/head vs body damage).
    /// </summary>
    public class TargetHitbox : MonoBehaviour
    {
        [SerializeField] private TargetDrone owner;
        [SerializeField] private int damageValue = 90;
        [SerializeField] private bool isCriticalZone;

        public bool IsCriticalZone => isCriticalZone;

        public void Configure(TargetDrone drone, int damage, bool critical)
        {
            owner = drone;
            damageValue = damage;
            isCriticalZone = critical;
        }

        public int ApplyHit(float multiplier = 1f)
        {
            int finalDamage = Mathf.Max(1, Mathf.RoundToInt(damageValue * multiplier));
            if (owner != null)
            {
                owner.TakeDamage(finalDamage);
            }
            return finalDamage;
        }
    }
}
