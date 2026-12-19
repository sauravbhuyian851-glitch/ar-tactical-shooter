using UnityEngine;

namespace ARShooter.Targets
{
    /// <summary>
    /// Collider-level hitbox for virtual AR drones and bosses (Eye weakpoint vs Body/Wings).
    /// </summary>
    public class TargetHitbox : MonoBehaviour
    {
        [SerializeField] private TargetDrone owner;
        [SerializeField] private bool isCriticalZone;

        public bool IsCriticalZone => isCriticalZone;

        public void Configure(TargetDrone drone, bool critical)
        {
            owner = drone;
            isCriticalZone = critical;
        }

        public void ApplyDirectDamage(int dmg, bool stun, bool rocketSplash, bool shrapnelOnKill)
        {
            if (owner == null) return;

            if (rocketSplash)
            {
                TargetDrone[] all = FindObjectsOfType<TargetDrone>();
                foreach (var d in all)
                {
                    if (d != owner && Vector3.Distance(d.transform.position, owner.transform.position) <= 3.5f)
                    {
                        d.TakeDamage(Mathf.RoundToInt(dmg * 0.6f), false);
                    }
                }
            }

            owner.TakeDamage(dmg, stun, shrapnelOnKill);
        }
    }
}
