using System;
using BrassEngine.Core;
using UnityEngine;

namespace BrassEngine.Networking
{
    /// <summary>
    /// Runs on remote players' browsers. Sends ActionRequests to Host and renders sanitized PlayerViewState.
    /// </summary>
    public class ClientGameController
    {
        private readonly INetworkTransport _transport;
        private readonly string _playerName;

        public GameConfig ActiveConfig { get; private set; }
        public PlayerViewState LatestView { get; private set; }
        public LobbyUpdateMsg LatestLobby { get; private set; }

        public event Action<LobbyUpdateMsg> OnLobbyUpdated;
        public event Action<GameConfig, PlayerViewState> OnGameStarted;
        public event Action<PlayerViewState> OnStateUpdated;
        public event Action<string> OnError;

        public ClientGameController(INetworkTransport transport, string playerName)
        {
            _transport = transport;
            _playerName = string.IsNullOrWhiteSpace(playerName) ? "Guest" : playerName;

            _transport.OnConnectedToHost += () =>
            {
                var req = new JoinRequestMsg { PlayerName = _playerName };
                var env = new NetEnvelope { Type = "JOIN_REQUEST", Payload = JsonUtility.ToJson(req) };
                _transport.SendToHost(JsonUtility.ToJson(env));
            };
            _transport.OnMessageReceived += HandleMessage;
            _transport.OnError += err => OnError?.Invoke(err);
        }

        public void JoinRoom(string roomCode)
        {
            _transport.JoinRoom(roomCode);
        }

        public void SubmitAction(PlayerAction action)
        {
            var req = new ActionRequestMsg { ActionJson = JsonUtility.ToJson(action) };
            var env = new NetEnvelope { Type = "ACTION_REQUEST", Payload = JsonUtility.ToJson(req) };
            _transport.SendToHost(JsonUtility.ToJson(env));
        }

        private void HandleMessage(string fromPeerId, string rawPayload)
        {
            var env = JsonUtility.FromJson<NetEnvelope>(rawPayload);
            if (env == null) return;

            if (env.Type == "LOBBY_UPDATE")
            {
                LatestLobby = JsonUtility.FromJson<LobbyUpdateMsg>(env.Payload);
                OnLobbyUpdated?.Invoke(LatestLobby);
            }
            else if (env.Type == "START_GAME")
            {
                var msg = JsonUtility.FromJson<StartGameMsg>(env.Payload);
                ActiveConfig = JsonUtility.FromJson<GameConfig>(msg.ConfigJson);
                LatestView = JsonUtility.FromJson<PlayerViewState>(msg.ViewJson);
                OnGameStarted?.Invoke(ActiveConfig, LatestView);
            }
            else if (env.Type == "STATE_UPDATE")
            {
                var msg = JsonUtility.FromJson<StateUpdateMsg>(env.Payload);
                LatestView = JsonUtility.FromJson<PlayerViewState>(msg.ViewJson);
                OnStateUpdated?.Invoke(LatestView);
            }
            else if (env.Type == "ACTION_REJECTED" || env.Type == "ERROR")
            {
                var msg = JsonUtility.FromJson<ActionRejectedMsg>(env.Payload);
                OnError?.Invoke(msg != null ? msg.Error : "Action rejected by host.");
            }
        }
    }
}
