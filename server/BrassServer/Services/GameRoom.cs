using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text.Json;
using BrassEngine.Core;
using BrassServer.Protocol;

namespace BrassServer.Services
{
    public sealed class RoomSeat
    {
        public int PlayerId;
        public string Name;
        public string Token;
        public bool IsHost;
        public DateTime LastSeenUtc;
    }

    /// <summary>
    /// Thread-safe authoritative container for a single lobby or active match.
    /// </summary>
    public sealed class GameRoom
    {
        private static readonly TimeSpan ConnectedWindow = TimeSpan.FromSeconds(20);

        private readonly object _gate = new object();
        private readonly GameConfig _config;
        private readonly string _configJson;
        private readonly List<RoomSeat> _seats = new List<RoomSeat>();
        private GameState _state;
        private int _version = 1;

        public string RoomCode { get; }
        public bool IsPrivate { get; }
        public DateTime CreatedUtc { get; }
        public DateTime LastActivityUtc { get; private set; }

        public GameRoom(string roomCode, GameConfig config, bool isPrivate)
        {
            RoomCode = roomCode;
            _config = config;
            _configJson = JsonSerializer.Serialize(config, BrassJson.Options);
            IsPrivate = isPrivate;
            CreatedUtc = DateTime.UtcNow;
            LastActivityUtc = CreatedUtc;
        }

        public static string GenerateToken()
        {
            Span<byte> bytes = stackalloc byte[24];
            RandomNumberGenerator.Fill(bytes);
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }

        public static string SanitizeName(string rawName, string fallback)
        {
            if (string.IsNullOrWhiteSpace(rawName)) return fallback;
            var trimmed = rawName.Trim();
            return trimmed.Length > 24 ? trimmed.Substring(0, 24) : trimmed;
        }

        public RoomSeat AddSeat(string playerName, bool isHost, string fixedToken = null)
        {
            lock (_gate)
            {
                if (_state != null) return null;
                if (_seats.Count >= _config.MaxPlayers) return null;

                var seat = new RoomSeat
                {
                    PlayerId = _seats.Count,
                    Name = SanitizeName(playerName, $"Player {_seats.Count + 1}"),
                    Token = string.IsNullOrEmpty(fixedToken) ? GenerateToken() : fixedToken,
                    IsHost = isHost,
                    LastSeenUtc = DateTime.UtcNow
                };
                _seats.Add(seat);
                _version++;
                LastActivityUtc = DateTime.UtcNow;
                return seat;
            }
        }

        public int GetVersion()
        {
            lock (_gate) return _version;
        }

        public bool IsStarted()
        {
            lock (_gate) return _state != null;
        }

        public RoomSeat Authenticate(string token)
        {
            if (string.IsNullOrWhiteSpace(token)) return null;
            lock (_gate)
            {
                for (int i = 0; i < _seats.Count; i++)
                {
                    if (string.Equals(_seats[i].Token, token, StringComparison.Ordinal))
                    {
                        _seats[i].LastSeenUtc = DateTime.UtcNow;
                        LastActivityUtc = DateTime.UtcNow;
                        return _seats[i];
                    }
                }
                return null;
            }
        }

        public (bool Success, string Error, int Version) StartGame(int requesterPlayerId, int seed = 0, bool requireHost = true)
        {
            lock (_gate)
            {
                if (_state != null)
                    return (false, "Game has already started.", _version);

                var seat = _seats.Find(s => s.PlayerId == requesterPlayerId);
                if (seat == null)
                    return (false, "Seat not found.", _version);

                if (requireHost && !seat.IsHost)
                    return (false, "Only the host can start the game.", _version);

                if (_seats.Count < _config.MinPlayers || _seats.Count > _config.MaxPlayers)
                    return (false, $"Need {_config.MinPlayers}-{_config.MaxPlayers} players to start.", _version);

                if (seed == 0) seed = Environment.TickCount;

                var names = new List<string>(_seats.Count);
                for (int i = 0; i < _seats.Count; i++)
                    names.Add(_seats[i].Name);

                _state = GameEngine.CreateNewGame(_config, names, seed);
                _version++;
                LastActivityUtc = DateTime.UtcNow;
                return (true, null, _version);
            }
        }

        public RoomStateResponse BuildStateResponse(int viewerPlayerId, int sinceVersion, out bool unchanged)
        {
            lock (_gate)
            {
                if (sinceVersion > 0 && sinceVersion >= _version)
                {
                    unchanged = true;
                    return null;
                }

                unchanged = false;
                var now = DateTime.UtcNow;
                var lobby = new RoomLobbySnapshot
                {
                    RoomCode = RoomCode,
                    HostPlayerId = GetHostPlayerIdUnsafe(),
                    IsStarted = _state != null,
                    MinPlayers = _config.MinPlayers,
                    MaxPlayers = _config.MaxPlayers
                };

                for (int i = 0; i < _seats.Count; i++)
                {
                    var s = _seats[i];
                    lobby.Players.Add(new RoomLobbyPlayer
                    {
                        PlayerId = s.PlayerId,
                        Name = s.Name,
                        IsHost = s.IsHost,
                        IsConnected = (now - s.LastSeenUtc) <= ConnectedWindow
                    });
                }

                return new RoomStateResponse
                {
                    Version = _version,
                    GameStarted = _state != null,
                    RoomCode = RoomCode,
                    PlayerId = viewerPlayerId,
                    ConfigJson = _configJson,
                    Lobby = lobby,
                    View = _state != null ? PlayerViewState.FromGameState(_state, viewerPlayerId) : null
                };
            }
        }

        public SubmitActionResponse ApplyAction(int playerId, PlayerAction action)
        {
            lock (_gate)
            {
                if (_state == null)
                    return new SubmitActionResponse { Success = false, Version = _version, Error = "Game has not started yet." };

                if (action == null)
                    return new SubmitActionResponse { Success = false, Version = _version, Error = "Invalid action payload." };

                var result = GameEngine.ApplyAction(_state, _config, playerId, action);
                if (!result.Success)
                {
                    return new SubmitActionResponse
                    {
                        Success = false,
                        Version = _version,
                        Error = result.Error,
                        View = PlayerViewState.FromGameState(_state, playerId)
                    };
                }

                _state = result.State;
                _version++;
                LastActivityUtc = DateTime.UtcNow;

                return new SubmitActionResponse
                {
                    Success = true,
                    Version = _version,
                    View = PlayerViewState.FromGameState(_state, playerId)
                };
            }
        }

        private int GetHostPlayerIdUnsafe()
        {
            for (int i = 0; i < _seats.Count; i++)
            {
                if (_seats[i].IsHost) return _seats[i].PlayerId;
            }
            return _seats.Count > 0 ? _seats[0].PlayerId : 0;
        }
    }
}
