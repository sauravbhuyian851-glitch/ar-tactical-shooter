using System;
using UnityEngine;
using ARShooter.AR;
using ARShooter.Core;
using ARShooter.Targets;
using ARShooter.Weapon;

namespace ARShooter.Networking
{
    /// <summary>
    /// Coordinates Solo, Practice, Squad Free-For-All, and 3v3 Teams + Armory Rules (Even Footing).
    /// </summary>
    public class PvPMatchController : MonoBehaviour
    {
        [SerializeField] private PvPRelayClient relayClient;
        [SerializeField] private WeaponController weapon;
        [SerializeField] private ThrowableSystem throwables;
        [SerializeField] private DroneSpawner droneSpawner;
        [SerializeField] private ARCameraPermissionHelper cameraHelper;

        public bool IsPvPMode { get; private set; }
        public bool EvenFooting { get; set; }
        public string LastAttackerCallsign { get; private set; } = "OPPONENT";

        public event Action<string> OnTaggedByCard;

        public void SetReferences(PvPRelayClient relay, WeaponController weaponCtrl, ThrowableSystem throwSys, DroneSpawner spawner, ARCameraPermissionHelper camHelper = null)
        {
            relayClient = relay;
            weapon = weaponCtrl;
            throwables = throwSys;
            droneSpawner = spawner;
            cameraHelper = camHelper;
        }

        private void Start()
        {
            if (weapon != null) weapon.OnTargetHit += HandleLocalHit;
            if (throwables != null) throwables.OnFragThrownPvP += HandleFragPvP;
            if (relayClient != null) relayClient.OnHitReceived += HandleRemoteHit;
        }

        public void StartSoloOrPractice(MatchMode mode)
        {
            IsPvPMode = false;
            cameraHelper?.RecenterGyro();
            weapon?.ResetMatchStats(false);
            throwables?.ResetCharges();
            GameManager.Instance?.StartMatch(mode);
            if (droneSpawner != null)
            {
                droneSpawner.gameObject.SetActive(true);
                droneSpawner.ClearAndRespawn();
            }
        }

        public void StartSquadMatch(MatchMode mode)
        {
            IsPvPMode = true;
            cameraHelper?.RecenterGyro();
            if (droneSpawner != null) droneSpawner.gameObject.SetActive(false);
            weapon?.ResetMatchStats(EvenFooting);
            throwables?.ResetCharges();
            GameManager.Instance?.StartMatch(mode);
        }

        public void RestartCurrentMode()
        {
            MatchMode mode = GameManager.Instance != null ? GameManager.Instance.ActiveMode : MatchMode.Solo;
            if (IsPvPMode)
            {
                relayClient?.SendRespawn();
                StartSquadMatch(mode);
            }
            else
            {
                StartSoloOrPractice(mode);
            }
        }

        private void HandleLocalHit(int damage, Vector3 worldPos, bool isHeadshot)
        {
            if (!IsPvPMode || relayClient == null) return;
            string gunName = weapon?.ActiveGun?.displayName ?? "VIPER";
            relayClient.SendHit(damage, isHeadshot, gunName);
        }

        private void HandleFragPvP(int damage)
        {
            if (!IsPvPMode || relayClient == null) return;
            relayClient.SendHit(damage, false, "FRAG GRENADE");
        }

        private void HandleRemoteHit(int damage, bool isHeadshot, string attackerTeam, string attackerName, string gunName)
        {
            if (!IsPvPMode || GameManager.Instance == null || relayClient == null) return;

            if (GameManager.Instance.ActiveMode == MatchMode.Teams && attackerTeam == relayClient.LocalTeam)
            {
                return;
            }

            LastAttackerCallsign = string.IsNullOrEmpty(attackerName) ? "OPPONENT" : attackerName;
            GameManager.Instance.ApplyDamage(damage);

            if (GameManager.Instance.CurrentHealth == 0)
            {
                OnTaggedByCard?.Invoke(LastAttackerCallsign);
                GameManager.Instance.PostFeed($"TAGGED BY {LastAttackerCallsign} · {gunName}");
            }
        }
    }
}
