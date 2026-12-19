using UnityEngine;
using ARShooter.Core;
using ARShooter.Targets;
using ARShooter.Weapon;

namespace ARShooter.Networking
{
    /// <summary>
    /// Bridges WeaponController, GameManager, and PvPRelayClient for 1v1 PvP vs Solo Practice.
    /// </summary>
    public class PvPMatchController : MonoBehaviour
    {
        [SerializeField] private PvPRelayClient relayClient;
        [SerializeField] private WeaponController weapon;
        [SerializeField] private DroneSpawner droneSpawner;

        public bool IsPvPMode { get; private set; }

        public void SetReferences(PvPRelayClient relay, WeaponController weaponCtrl, DroneSpawner spawner)
        {
            relayClient = relay;
            weapon = weaponCtrl;
            droneSpawner = spawner;
        }

        private void Start()
        {
            if (weapon != null)
            {
                weapon.OnTargetHit += HandleLocalHit;
            }

            if (relayClient != null)
            {
                relayClient.OnHitReceived += HandleRemoteHit;
            }
        }

        public void StartSoloPractice()
        {
            IsPvPMode = false;
            if (droneSpawner != null) droneSpawner.gameObject.SetActive(true);
            GameManager.Instance?.StartMatch();
        }

        public void StartPvPMatch()
        {
            IsPvPMode = true;
            if (droneSpawner != null) droneSpawner.gameObject.SetActive(false);
            GameManager.Instance?.StartMatch();
        }

        private void HandleLocalHit(int damage, Vector3 worldPos, bool isHeadshot)
        {
            if (!IsPvPMode || relayClient == null) return;
            relayClient.SendHit(damage, isHeadshot);
        }

        private void HandleRemoteHit(int damage, bool isHeadshot)
        {
            if (!IsPvPMode || GameManager.Instance == null) return;
            GameManager.Instance.ApplyDamage(damage);
        }
    }
}
