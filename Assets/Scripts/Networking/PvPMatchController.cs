using UnityEngine;
using ARShooter.Core;
using ARShooter.Targets;
using ARShooter.Weapon;

namespace ARShooter.Networking
{
    /// <summary>
    /// Bridges WeaponController, GameManager, DroneSpawner, and PvPRelayClient
    /// for Solo Practice, 1v1 PvP, and Team Deathmatch.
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
            weapon?.ResetMatchStats();
            GameManager.Instance?.StartMatch();
            if (droneSpawner != null)
            {
                droneSpawner.gameObject.SetActive(true);
                droneSpawner.ClearAndRespawn();
            }
        }

        public void StartPvPMatch()
        {
            IsPvPMode = true;
            if (droneSpawner != null) droneSpawner.gameObject.SetActive(false);
            weapon?.ResetMatchStats();
            GameManager.Instance?.StartMatch();
        }

        public void RestartCurrentMode()
        {
            if (IsPvPMode)
            {
                relayClient?.SendRespawn();
                StartPvPMatch();
            }
            else
            {
                StartSoloPractice();
            }
        }

        private void HandleLocalHit(int damage, Vector3 worldPos, bool isHeadshot)
        {
            if (!IsPvPMode || relayClient == null) return;
            relayClient.SendHit(damage, isHeadshot);
        }

        private void HandleRemoteHit(int damage, bool isHeadshot, string attackerTeam)
        {
            if (!IsPvPMode || GameManager.Instance == null || relayClient == null) return;
            // Ignore friendly fire in Team Deathmatch when both players share a team
            if (!string.IsNullOrEmpty(attackerTeam) && attackerTeam == relayClient.LocalTeam)
            {
                return;
            }
            GameManager.Instance.ApplyDamage(damage);
        }
    }
}
