using System;
using System.Collections.Generic;
using BrassEngine.Core;
using UnityEngine;

namespace BrassEngine.Networking
{
    /// <summary>
    /// Runs on the Host player's client. Holds the authoritative GameState and validates all actions.
    /// </summary>
    public class HostGameController
    {
        private readonly INetworkTransport _transport;
        private readonly GameConfig _config;
        private readonly string _roomCode;
        private readonly List<LobbyPlayerInfo> _lobbyPlayers = new List<LobbyPlayerInfo>();
        private GameState _authoritativeState;

        public GameState AuthoritativeState => _authoritativeState;
        public IReadOnlyList<LobbyPlayerInfo> LobbyPlayers => _lobbyPlayers;

        public event Action<LobbyUpdateMsg> OnLobbyChanged;
        public event Action<PlayerViewState> OnHostViewUpdated;
        public event Action<string> OnLog;

        public HostGameController(INetworkTransport transport, GameConfig config, string roomCode, string hostPlayerName)
        {
            _transport = transport;
            _config = config;
            _roomCode = roomCode;

            _lobbyPlayers.Add(new LobbyPlayerInfo
            {
                PlayerId = 0,
                PeerId = "HOST",
                Name = string.IsNullOrWhiteSpace(hostPlayerName) ? "Host" : hostPlayerName,
                IsHost = true
            });

            _transport.OnRoomHosted += code =>
            {
                OnLog?.Invoke($"Room hosted: {code}");
                BroadcastLobby();
            };
            _transport.OnPeerJoined += HandlePeerJoined;
            _transport.OnPeerLeft += HandlePeerLeft;
            _transport.OnMessageReceived += HandleMessage;
        }

        public void StartHosting()
        {
            _transport.HostRoom(_roomCode);
        }

        public bool StartGame(int seed = 0)
        {
            if (_lobbyPlayers.Count < _config.MinPlayers || _lobbyPlayers.Count > _config.MaxPlayers)
            {
                OnLog?.Invoke($"Need {_config.MinPlayers}-{_config.MaxPlayers} players to start.");
                return false;
            }

            if (seed == 0) seed = Environment.TickCount;
            var names = new List<string>();
            for (int i = 0; i < _lobbyPlayers.Count; i++)
                names.Add(_lobbyPlayers[i].Name);

            _authoritativeState = GameEngine.CreateNewGame(_config, names, seed);

            string configJson = JsonUtility.ToJson(_config);
            for (int i = 0; i < _lobbyPlayers.Count; i++)
            {
                var lp = _lobbyPlayers[i];
                var view = PlayerViewState.FromGameState(_authoritativeState, lp.PlayerId);
                string viewJson = JsonUtility.ToJson(view);

                if (lp.IsHost)
                {
                    OnHostViewUpdated?.Invoke(view);
                }
                else
                {
                    var msg = new StartGameMsg { ConfigJson = configJson, ViewJson = viewJson };
                    SendEnvelope(lp.PeerId, "START_GAME", JsonUtility.ToJson(msg));
                }
            }
            return true;
        }

        public void SubmitHostAction(PlayerAction action)
        {
            ProcessPlayerAction("HOST", 0, action);
        }

        private void HandlePeerJoined(string peerId)
        {
            if (_authoritativeState != null)
            {
                // Re-send current state if reconnecting, or reject if full
                OnLog?.Invoke($"Peer {peerId} connected after game start.");
                return;
            }

            if (_lobbyPlayers.Count >= _config.MaxPlayers)
            {
                SendEnvelope(peerId, "ERROR", JsonUtility.ToJson(new ActionRejectedMsg { Error = "Room is full." }));
                return;
            }

            _lobbyPlayers.Add(new LobbyPlayerInfo
            {
                PlayerId = _lobbyPlayers.Count,
                PeerId = peerId,
                Name = $"Player {_lobbyPlayers.Count + 1}",
                IsHost = false
            });
            BroadcastLobby();
        }

        private void HandlePeerLeft(string peerId)
        {
            if (_authoritativeState == null)
            {
                _lobbyPlayers.RemoveAll(p => p.PeerId == peerId);
                for (int i = 0; i < _lobbyPlayers.Count; i++) _lobbyPlayers[i].PlayerId = i;
                BroadcastLobby();
            }
            else
            {
                OnLog?.Invoke($"Peer {peerId} disconnected during game.");
            }
        }

        private void HandleMessage(string fromPeerId, string rawPayload)
        {
            var env = JsonUtility.FromJson<NetEnvelope>(rawPayload);
            if (env == null) return;

            if (env.Type == "JOIN_REQUEST")
            {
                var req = JsonUtility.FromJson<JoinRequestMsg>(env.Payload);
                var lp = _lobbyPlayers.Find(p => p.PeerId == fromPeerId);
                if (lp != null && req != null && !string.IsNullOrWhiteSpace(req.PlayerName))
                {
                    lp.Name = req.PlayerName.Trim();
                    BroadcastLobby();
                }
            }
            else if (env.Type == "ACTION_REQUEST")
            {
                var req = JsonUtility.FromJson<ActionRequestMsg>(env.Payload);
                var lp = _lobbyPlayers.Find(p => p.PeerId == fromPeerId);
                if (lp != null && req != null)
                {
                    var action = JsonUtility.FromJson<PlayerAction>(req.ActionJson);
                    ProcessPlayerAction(fromPeerId, lp.PlayerId, action);
                }
            }
        }

        private void ProcessPlayerAction(string senderPeerId, int playerId, PlayerAction action)
        {
            if (_authoritativeState == null) return;
            var result = GameEngine.ApplyAction(_authoritativeState, _config, playerId, action);
            if (!result.Success)
            {
                if (senderPeerId == "HOST")
                    OnLog?.Invoke($"Action rejected: {result.Error}");
                else
                    SendEnvelope(senderPeerId, "ACTION_REJECTED", JsonUtility.ToJson(new ActionRejectedMsg { Error = result.Error }));
                return;
            }

            _authoritativeState = result.State;
            BroadcastGameState();
        }

        private void BroadcastLobby()
        {
            var msg = new LobbyUpdateMsg
            {
                RoomCode = _roomCode,
                Players = new List<LobbyPlayerInfo>(_lobbyPlayers)
            };
            OnLobbyChanged?.Invoke(msg);
            string json = JsonUtility.ToJson(msg);
            for (int i = 0; i < _lobbyPlayers.Count; i++)
            {
                if (!_lobbyPlayers[i].IsHost)
                    SendEnvelope(_lobbyPlayers[i].PeerId, "LOBBY_UPDATE", json);
            }
        }

        private void BroadcastGameState()
        {
            for (int i = 0; i < _lobbyPlayers.Count; i++)
            {
                var lp = _lobbyPlayers[i];
                var view = PlayerViewState.FromGameState(_authoritativeState, lp.PlayerId);
                if (lp.IsHost)
                {
                    OnHostViewUpdated?.Invoke(view);
                }
                else
                {
                    var msg = new StateUpdateMsg { ViewJson = JsonUtility.ToJson(view) };
                    SendEnvelope(lp.PeerId, "STATE_UPDATE", JsonUtility.ToJson(msg));
                }
            }
        }

        private void SendEnvelope(string peerId, string type, string payload)
        {
            var env = new NetEnvelope { Type = type, Payload = payload };
            _transport.SendToPeer(peerId, JsonUtility.ToJson(env));
        }
    }
}
