using System;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using ARShooter.Core;

namespace ARShooter.Networking
{
    [Serializable]
    public class RelayMessage
    {
        public string type;     // "create", "join", "joined", "peer_joined", "hit", "respawn", "error"
        public string room;
        public string team;     // "FFA", "RED", or "BLUE"
        public string sender;
        public string gunName;
        public int damage;
        public bool headshot;
        public int peerCount;
        public string message;
    }

    /// <summary>
    /// Cross-platform WebSocket client supporting FFA (up to 4) and 3v3 Team Elimination (up to 6).
    /// </summary>
    public class PvPRelayClient : MonoBehaviour
    {
        [SerializeField] private string defaultRelayUrl = "wss://ar-shooter-relay.onrender.com";

        private ClientWebSocket _ws;
        private CancellationTokenSource _cts;
        private readonly ConcurrentQueue<string> _incoming = new ConcurrentQueue<string>();

        public bool IsConnected => _ws != null && _ws.State == WebSocketState.Open;
        public string CurrentRoomCode { get; private set; }
        public string LocalTeam { get; private set; } = "RED";

        public event Action<string> OnRoomCreated;
        public event Action<string> OnRoomJoined;
        public event Action<int> OnPeerJoined;
        public event Action<int, bool, string, string, string> OnHitReceived; // dmg, headshot, team, sender, gun
        public event Action OnPeerRespawned;
        public event Action<string> OnError;

        private void Update()
        {
            while (_incoming.TryDequeue(out string json))
            {
                HandleMessage(json);
            }
        }

        public void SetTeam(string team)
        {
            LocalTeam = string.IsNullOrEmpty(team) ? "RED" : team.ToUpperInvariant();
        }

        public async void CreateRoom(string relayUrl = null)
        {
            string code = GenerateRoomCode();
            await ConnectAndSend(string.IsNullOrEmpty(relayUrl) ? defaultRelayUrl : relayUrl,
                new RelayMessage { type = "create", room = code, team = LocalTeam });
        }

        public async void JoinRoom(string roomCode, string relayUrl = null)
        {
            if (string.IsNullOrWhiteSpace(roomCode))
            {
                OnError?.Invoke("Enter a 4-letter squad code.");
                return;
            }
            await ConnectAndSend(string.IsNullOrEmpty(relayUrl) ? defaultRelayUrl : relayUrl,
                new RelayMessage { type = "join", room = roomCode.Trim().ToUpperInvariant(), team = LocalTeam });
        }

        public async void SendHit(int damage, bool isHeadshot, string gunName)
        {
            if (!IsConnected || string.IsNullOrEmpty(CurrentRoomCode)) return;
            string callsign = GameSettings.Instance != null ? GameSettings.Instance.PlayerCallsign : "OPERATOR";
            await SendJson(new RelayMessage
            {
                type = "hit",
                room = CurrentRoomCode,
                team = LocalTeam,
                sender = callsign,
                gunName = gunName,
                damage = damage,
                headshot = isHeadshot
            });
        }

        public async void SendRespawn()
        {
            if (!IsConnected || string.IsNullOrEmpty(CurrentRoomCode)) return;
            await SendJson(new RelayMessage { type = "respawn", room = CurrentRoomCode, team = LocalTeam });
        }

        private async Task ConnectAndSend(string url, RelayMessage initialMsg)
        {
            try
            {
                await DisconnectAsync();
                _ws = new ClientWebSocket();
                _cts = new CancellationTokenSource();
                await _ws.ConnectAsync(new Uri(url), _cts.Token);
                _ = ReceiveLoop(_cts.Token);
                await SendJson(initialMsg);
            }
            catch (Exception ex)
            {
                OnError?.Invoke($"Connection failed: {ex.Message}");
            }
        }

        private async Task SendJson(RelayMessage msg)
        {
            if (!IsConnected) return;
            string json = JsonUtility.ToJson(msg);
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            await _ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, _cts.Token);
        }

        private async Task ReceiveLoop(CancellationToken token)
        {
            byte[] buffer = new byte[2048];
            try
            {
                while (_ws != null && _ws.State == WebSocketState.Open && !token.IsCancellationRequested)
                {
                    var result = await _ws.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                    if (result.MessageType == WebSocketMessageType.Close) break;
                    string json = Encoding.UTF8.GetString(buffer, 0, result.Count);
                    _incoming.Enqueue(json);
                }
            }
            catch (Exception ex)
            {
                if (!token.IsCancellationRequested)
                {
                    _incoming.Enqueue(JsonUtility.ToJson(new RelayMessage { type = "error", message = ex.Message }));
                }
            }
        }

        private void HandleMessage(string json)
        {
            RelayMessage msg = JsonUtility.FromJson<RelayMessage>(json);
            if (msg == null) return;

            switch (msg.type)
            {
                case "created":
                    CurrentRoomCode = msg.room;
                    OnRoomCreated?.Invoke(msg.room);
                    break;
                case "joined":
                    CurrentRoomCode = msg.room;
                    OnRoomJoined?.Invoke(msg.room);
                    break;
                case "peer_joined":
                    OnPeerJoined?.Invoke(msg.peerCount);
                    break;
                case "hit":
                    OnHitReceived?.Invoke(msg.damage, msg.headshot, msg.team, msg.sender, msg.gunName);
                    break;
                case "respawn":
                    OnPeerRespawned?.Invoke();
                    break;
                case "error":
                    OnError?.Invoke(msg.message);
                    break;
            }
        }

        public async Task DisconnectAsync()
        {
            try
            {
                _cts?.Cancel();
                if (_ws != null && _ws.State == WebSocketState.Open)
                {
                    await _ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closing", CancellationToken.None);
                }
            }
            catch { }
            finally
            {
                _ws?.Dispose();
                _ws = null;
            }
        }

        private static string GenerateRoomCode()
        {
            const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            System.Random rng = new System.Random();
            char[] code = new char[4];
            for (int i = 0; i < 4; i++) code[i] = chars[rng.Next(chars.Length)];
            return new string(code);
        }

        private async void OnDestroy()
        {
            await DisconnectAsync();
        }
    }
}
