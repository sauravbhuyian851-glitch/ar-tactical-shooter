using UnityEngine;
using UnityEngine.UI;
using TMPro;
using ARShooter.Networking;

namespace ARShooter.UI
{
    /// <summary>
    /// Mode selector overlay allowing Solo Target Practice or 1v1 Online PvP via room codes.
    /// </summary>
    public class LobbyMenuUI : MonoBehaviour
    {
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private PvPRelayClient relayClient;
        [SerializeField] private PvPMatchController matchController;
        [SerializeField] private Button soloButton;
        [SerializeField] private Button createRoomButton;
        [SerializeField] private Button joinRoomButton;
        [SerializeField] private TMP_InputField roomCodeInput;
        [SerializeField] private TMP_InputField relayUrlInput;
        [SerializeField] private TextMeshProUGUI statusText;

        public void ConfigureReferences(
            GameObject root,
            PvPRelayClient relay,
            PvPMatchController match,
            Button soloBtn,
            Button createBtn,
            Button joinBtn,
            TMP_InputField codeInput,
            TMP_InputField urlInput,
            TextMeshProUGUI status)
        {
            panelRoot = root;
            relayClient = relay;
            matchController = match;
            soloButton = soloBtn;
            createRoomButton = createBtn;
            joinRoomButton = joinBtn;
            roomCodeInput = codeInput;
            relayUrlInput = urlInput;
            statusText = status;
        }

        private void Start()
        {
            if (soloButton != null)
            {
                soloButton.onClick.AddListener(() =>
                {
                    if (panelRoot != null) panelRoot.SetActive(false);
                    matchController?.StartSoloPractice();
                });
            }

            if (createRoomButton != null)
            {
                createRoomButton.onClick.AddListener(() =>
                {
                    SetStatus("Creating room...");
                    string url = relayUrlInput != null ? relayUrlInput.text : null;
                    relayClient?.CreateRoom(url);
                });
            }

            if (joinRoomButton != null)
            {
                joinRoomButton.onClick.AddListener(() =>
                {
                    SetStatus("Joining room...");
                    string code = roomCodeInput != null ? roomCodeInput.text : "";
                    string url = relayUrlInput != null ? relayUrlInput.text : null;
                    relayClient?.JoinRoom(code, url);
                });
            }

            if (relayClient != null)
            {
                relayClient.OnRoomCreated += code => SetStatus($"Room {code} created! Waiting for opponent...");
                relayClient.OnRoomJoined += code =>
                {
                    SetStatus($"Joined room {code}! Starting PvP...");
                    StartPvPNow();
                };
                relayClient.OnPeerJoined += () =>
                {
                    SetStatus("Opponent joined! Starting PvP...");
                    StartPvPNow();
                };
                relayClient.OnError += err => SetStatus($"Error: {err}");
            }
        }

        private void StartPvPNow()
        {
            if (panelRoot != null) panelRoot.SetActive(false);
            matchController?.StartPvPMatch();
        }

        private void SetStatus(string msg)
        {
            if (statusText != null) statusText.text = msg;
        }
    }
}
