using UnityEngine;
using UnityEngine.UI;
using ARShooter.Core;
using ARShooter.Networking;
using ARShooter.Weapon;

namespace ARShooter.UI
{
    /// <summary>
    /// Clean Light Wars-style Home Screen with Top Header, Center Gun Showcase tag,
    /// Bottom Action Bar, and Squad Room modal navigation.
    /// </summary>
    public class LobbyMenuUI : MonoBehaviour
    {
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private GameObject safetyConfirmModal;
        [SerializeField] private PvPRelayClient relayClient;
        [SerializeField] private PvPMatchController matchController;
        [SerializeField] private ArmoryAndMetaUI metaUI;

        [SerializeField] private Text homeBucksText;
        [SerializeField] private Text homeDropsText;
        [SerializeField] private Text homeGunText;
        [SerializeField] private Text homeRankText;

        [SerializeField] private Button soloButton;
        [SerializeField] private Button practiceButton;
        [SerializeField] private Button openSquadButton;
        [SerializeField] private Button createFFAButton;
        [SerializeField] private Button createTeamsButton;
        [SerializeField] private Button joinRoomButton;
        [SerializeField] private Button armoryRulesButton;
        [SerializeField] private Text armoryRulesLabel;
        [SerializeField] private Button teamToggleButton;
        [SerializeField] private Text teamToggleLabel;
        [SerializeField] private Button openArmoryButton;
        [SerializeField] private Button openSupplyButton;
        [SerializeField] private Button openSettingsButton;
        [SerializeField] private Button confirmSafetyButton;
        [SerializeField] private InputField roomCodeInput;
        [SerializeField] private InputField relayUrlInput;
        [SerializeField] private Text statusText;

        private string _selectedTeam = "RED";
        private MatchMode _pendingSquadMode = MatchMode.FreeForAll;
        private System.Action _pendingPlayAction;

        public void ConfigureReferences(
            GameObject root, GameObject safetyModal,
            PvPRelayClient relay, PvPMatchController match, ArmoryAndMetaUI meta,
            Text bucksTxt, Text dropsTxt, Text gunTxt, Text rankTxt,
            Button soloBtn, Button practiceBtn, Button squadBtn, Button ffaBtn, Button teamsBtn, Button joinBtn,
            Button rulesBtn, Text rulesLbl, Button teamBtn, Text teamLbl,
            Button armoryBtn, Button supplyBtn, Button settingsBtn, Button confirmSafeBtn,
            InputField codeInput, InputField urlInput, Text status)
        {
            panelRoot = root;
            safetyConfirmModal = safetyModal;
            relayClient = relay;
            matchController = match;
            metaUI = meta;
            homeBucksText = bucksTxt;
            homeDropsText = dropsTxt;
            homeGunText = gunTxt;
            homeRankText = rankTxt;
            soloButton = soloBtn;
            practiceButton = practiceBtn;
            openSquadButton = squadBtn;
            createFFAButton = ffaBtn;
            createTeamsButton = teamsBtn;
            joinRoomButton = joinBtn;
            armoryRulesButton = rulesBtn;
            armoryRulesLabel = rulesLbl;
            teamToggleButton = teamBtn;
            teamToggleLabel = teamLbl;
            openArmoryButton = armoryBtn;
            openSupplyButton = supplyBtn;
            openSettingsButton = settingsBtn;
            confirmSafetyButton = confirmSafeBtn;
            roomCodeInput = codeInput;
            relayUrlInput = urlInput;
            statusText = status;
        }

        private void Start()
        {
            if (safetyConfirmModal != null) safetyConfirmModal.SetActive(false);

            if (ProgressionManager.Instance != null)
            {
                ProgressionManager.Instance.OnProgressionChanged += RefreshHomeLabels;
            }
            RefreshHomeLabels();

            if (soloButton != null)
                soloButton.onClick.AddListener(() => RunWithSafetyCheck(() =>
                {
                    if (panelRoot != null) panelRoot.SetActive(false);
                    matchController?.StartSoloOrPractice(MatchMode.Solo);
                }));

            if (practiceButton != null)
                practiceButton.onClick.AddListener(() => RunWithSafetyCheck(() =>
                {
                    if (panelRoot != null) panelRoot.SetActive(false);
                    matchController?.StartSoloOrPractice(MatchMode.Practice);
                }));

            if (openSquadButton != null)
                openSquadButton.onClick.AddListener(() => metaUI?.OpenSquad());

            if (armoryRulesButton != null && matchController != null)
                armoryRulesButton.onClick.AddListener(() =>
                {
                    matchController.EvenFooting = !matchController.EvenFooting;
                    if (armoryRulesLabel != null)
                        armoryRulesLabel.text = matchController.EvenFooting ? "RULES: BASE STATS" : "RULES: GUNSMITH ON";
                });

            if (teamToggleButton != null)
                teamToggleButton.onClick.AddListener(() =>
                {
                    _selectedTeam = _selectedTeam == "RED" ? "BLUE" : "RED";
                    relayClient?.SetTeam(_selectedTeam);
                    if (teamToggleLabel != null) teamToggleLabel.text = $"TEAM: {_selectedTeam}";
                    if (teamToggleButton.image != null)
                    {
                        teamToggleButton.image.color = _selectedTeam == "RED"
                            ? new Color(0.75f, 0.22f, 0.22f)
                            : new Color(0.2f, 0.42f, 0.85f);
                    }
                });

            if (createFFAButton != null)
                createFFAButton.onClick.AddListener(() => RunWithSafetyCheck(() =>
                {
                    _pendingSquadMode = MatchMode.FreeForAll;
                    relayClient?.SetTeam("FFA");
                    SetStatus("Creating 4P Free-For-All room...");
                    relayClient?.CreateRoom(relayUrlInput != null ? relayUrlInput.text : null);
                }));

            if (createTeamsButton != null)
                createTeamsButton.onClick.AddListener(() => RunWithSafetyCheck(() =>
                {
                    _pendingSquadMode = MatchMode.Teams;
                    relayClient?.SetTeam(_selectedTeam);
                    SetStatus("Creating 3v3 Teams room...");
                    relayClient?.CreateRoom(relayUrlInput != null ? relayUrlInput.text : null);
                }));

            if (joinRoomButton != null)
                joinRoomButton.onClick.AddListener(() => RunWithSafetyCheck(() =>
                {
                    _pendingSquadMode = MatchMode.Teams;
                    relayClient?.SetTeam(_selectedTeam);
                    SetStatus("Joining room...");
                    relayClient?.JoinRoom(roomCodeInput != null ? roomCodeInput.text : "",
                                          relayUrlInput != null ? relayUrlInput.text : null);
                }));

            if (confirmSafetyButton != null)
                confirmSafetyButton.onClick.AddListener(() =>
                {
                    if (GameSettings.Instance != null) GameSettings.Instance.SafetyAcknowledgedThisSession = true;
                    if (safetyConfirmModal != null) safetyConfirmModal.SetActive(false);
                    _pendingPlayAction?.Invoke();
                    _pendingPlayAction = null;
                });

            if (openArmoryButton != null) openArmoryButton.onClick.AddListener(() => metaUI?.OpenArmory());
            if (openSupplyButton != null) openSupplyButton.onClick.AddListener(() => metaUI?.OpenSupplyDrops());
            if (openSettingsButton != null) openSettingsButton.onClick.AddListener(() => metaUI?.OpenSettings());

            if (relayClient != null)
            {
                relayClient.OnRoomCreated += code => SetStatus($"Squad Code: {code}  — Share with friends!");
                relayClient.OnRoomJoined += code => { SetStatus($"Joined {code}! Starting..."); StartSquadNow(); };
                relayClient.OnPeerJoined += count => { SetStatus($"Squad size: {count}! Starting..."); StartSquadNow(); };
                relayClient.OnError += err => SetStatus($"Error: {err}");
            }
        }

        private void RefreshHomeLabels()
        {
            var prog = ProgressionManager.Instance;
            if (prog == null) return;
            if (homeBucksText != null) homeBucksText.text = $"L$ {prog.LBucks}";
            if (homeDropsText != null) homeDropsText.text = $"DROPS ({prog.SupplyDropsAvailable})";
            if (homeRankText != null) homeRankText.text = $"RANK: {prog.GetRankTitle()}";
            if (homeGunText != null)
            {
                var g = WeaponCatalog.GetGun(prog.ActiveLoadout.gunId);
                var f = WeaponCatalog.GetFinish(prog.ActiveLoadout.finishId);
                homeGunText.text = $"{g.displayName}  ·  {f.displayName}  [{g.gunClass}]";
            }
        }

        private void RunWithSafetyCheck(System.Action action)
        {
            if (GameSettings.Instance != null && GameSettings.Instance.SafetyAcknowledgedThisSession)
            {
                action?.Invoke();
                return;
            }
            _pendingPlayAction = action;
            if (safetyConfirmModal != null) safetyConfirmModal.SetActive(true);
        }

        private void StartSquadNow()
        {
            metaUI?.CloseAll();
            if (panelRoot != null) panelRoot.SetActive(false);
            matchController?.StartSquadMatch(_pendingSquadMode);
        }

        private void SetStatus(string msg)
        {
            if (statusText != null) statusText.text = msg;
        }
    }
}
