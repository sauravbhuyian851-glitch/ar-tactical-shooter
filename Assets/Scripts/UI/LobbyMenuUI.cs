using UnityEngine;
using UnityEngine.UI;
using ARShooter.Networking;
using ARShooter.Weapon;

namespace ARShooter.UI
{
    /// <summary>
    /// Mode, Weapon, and Team selector overlay supporting Solo Practice, 1v1, and Team Deathmatch.
    /// </summary>
    public class LobbyMenuUI : MonoBehaviour
    {
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private PvPRelayClient relayClient;
        [SerializeField] private PvPMatchController matchController;
        [SerializeField] private WeaponController weaponController;
        [SerializeField] private Button soloButton;
        [SerializeField] private Button createRoomButton;
        [SerializeField] private Button joinRoomButton;
        [SerializeField] private Button weaponToggleButton;
        [SerializeField] private Text weaponToggleLabel;
        [SerializeField] private Button teamToggleButton;
        [SerializeField] private Text teamToggleLabel;
        [SerializeField] private InputField roomCodeInput;
        [SerializeField] private InputField relayUrlInput;
        [SerializeField] private Text statusText;

        private WeaponType _selectedWeapon = WeaponType.TacticalRifle;
        private string _selectedTeam = "RED";

        public void ConfigureReferences(
            GameObject root,
            PvPRelayClient relay,
            PvPMatchController match,
            WeaponController weapon,
            Button soloBtn,
            Button createBtn,
            Button joinBtn,
            Button weaponBtn,
            Text weaponLbl,
            Button teamBtn,
            Text teamLbl,
            InputField codeInput,
            InputField urlInput,
            Text status)
        {
            panelRoot = root;
            relayClient = relay;
            matchController = match;
            weaponController = weapon;
            soloButton = soloBtn;
            createRoomButton = createBtn;
            joinRoomButton = joinBtn;
            weaponToggleButton = weaponBtn;
            weaponToggleLabel = weaponLbl;
            teamToggleButton = teamBtn;
            teamToggleLabel = teamLbl;
            roomCodeInput = codeInput;
            relayUrlInput = urlInput;
            statusText = status;
        }

        private void Start()
        {
            if (weaponToggleButton != null)
            {
                weaponToggleButton.onClick.AddListener(() =>
                {
                    _selectedWeapon = _selectedWeapon == WeaponType.TacticalRifle
                        ? WeaponType.HeavySMG
                        : WeaponType.TacticalRifle;
                    weaponController?.SelectWeapon(_selectedWeapon);
                    if (weaponToggleLabel != null)
                    {
                        weaponToggleLabel.text = _selectedWeapon == WeaponType.TacticalRifle
                            ? "WEAPON: RIFLE (20)"
                            : "WEAPON: SMG (30)";
                    }
                });
            }

            if (teamToggleButton != null)
            {
                teamToggleButton.onClick.AddListener(() =>
                {
                    _selectedTeam = _selectedTeam == "RED" ? "BLUE" : "RED";
                    relayClient?.SetTeam(_selectedTeam);
                    if (teamToggleLabel != null)
                    {
                        teamToggleLabel.text = $"TEAM: {_selectedTeam}";
                    }
                    if (teamToggleButton.image != null)
                    {
                        teamToggleButton.image.color = _selectedTeam == "RED"
                            ? new Color(0.75f, 0.22f, 0.22f)
                            : new Color(0.2f, 0.42f, 0.85f);
                    }
                });
            }

            if (soloButton != null)
            {
                soloButton.onClick.AddListener(() =>
                {
                    weaponController?.SelectWeapon(_selectedWeapon);
                    if (panelRoot != null) panelRoot.SetActive(false);
                    matchController?.StartSoloPractice();
                });
            }

            if (createRoomButton != null)
            {
                createRoomButton.onClick.AddListener(() =>
                {
                    relayClient?.SetTeam(_selectedTeam);
                    SetStatus("Creating room...");
                    string url = relayUrlInput != null ? relayUrlInput.text : null;
                    relayClient?.CreateRoom(url);
                });
            }

            if (joinRoomButton != null)
            {
                joinRoomButton.onClick.AddListener(() =>
                {
                    relayClient?.SetTeam(_selectedTeam);
                    SetStatus("Joining room...");
                    string code = roomCodeInput != null ? roomCodeInput.text : "";
                    string url = relayUrlInput != null ? relayUrlInput.text : null;
                    relayClient?.JoinRoom(code, url);
                });
            }

            if (relayClient != null)
            {
                relayClient.OnRoomCreated += code => SetStatus($"Room {code} ({_selectedTeam}) ready! Waiting for players...");
                relayClient.OnRoomJoined += code =>
                {
                    SetStatus($"Joined {code} as {_selectedTeam}! Starting...");
                    StartPvPNow();
                };
                relayClient.OnPeerJoined += count =>
                {
                    SetStatus($"Player joined ({count} in room)! Starting...");
                    StartPvPNow();
                };
                relayClient.OnError += err => SetStatus($"Error: {err}");
            }
        }

        private void StartPvPNow()
        {
            weaponController?.SelectWeapon(_selectedWeapon);
            if (panelRoot != null) panelRoot.SetActive(false);
            matchController?.StartPvPMatch();
        }

        private void SetStatus(string msg)
        {
            if (statusText != null) statusText.text = msg;
        }
    }
}
