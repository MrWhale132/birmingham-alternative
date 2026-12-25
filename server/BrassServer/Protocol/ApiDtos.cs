using System;
using System.Collections.Generic;
using System.Text.Json;
using BrassEngine.Core;

namespace BrassServer.Protocol
{
    public static class BrassJson
    {
        /// <summary>
        /// Matches UnityEngine.JsonUtility conventions:
        /// public fields included, exact PascalCase names, enums as integers.
        /// </summary>
        public static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            IncludeFields = true,
            PropertyNamingPolicy = null,
            PropertyNameCaseInsensitive = true
        };
    }

    [Serializable]
    public class ErrorResponse
    {
        public string Error;
    }

    [Serializable]
    public class QueueJoinRequest
    {
        public string PlayerName;
        public int PlayerCount = 2; // 2, 3, or 4
    }

    [Serializable]
    public class QueueJoinResponse
    {
        public string QueueId;
        public string Token;
        public string Status; // "waiting" | "matched"
        public int WaitingCount;
        public int TargetPlayerCount;
        public string RoomCode;
        public int PlayerId;
    }

    [Serializable]
    public class QueueStatusResponse
    {
        public string Status; // "waiting" | "matched" | "not_found"
        public int WaitingCount;
        public int TargetPlayerCount;
        public string RoomCode;
        public int PlayerId;
        public string Token;
    }

    [Serializable]
    public class CreateRoomRequest
    {
        public string PlayerName;
    }

    [Serializable]
    public class JoinRoomRequest
    {
        public string PlayerName;
    }

    [Serializable]
    public class RoomSessionResponse
    {
        public string RoomCode;
        public int PlayerId;
        public string Token;
        public bool IsHost;
        public int Version;
    }

    [Serializable]
    public class RoomLobbyPlayer
    {
        public int PlayerId;
        public string Name;
        public bool IsHost;
        public bool IsConnected;
    }

    [Serializable]
    public class RoomLobbySnapshot
    {
        public string RoomCode;
        public int HostPlayerId;
        public bool IsStarted;
        public int MinPlayers;
        public int MaxPlayers;
        public List<RoomLobbyPlayer> Players = new List<RoomLobbyPlayer>();
    }

    [Serializable]
    public class RoomStateResponse
    {
        public int Version;
        public bool GameStarted;
        public string RoomCode;
        public int PlayerId;
        public string ConfigJson;
        public RoomLobbySnapshot Lobby;
        public PlayerViewState View;
    }

    [Serializable]
    public class SubmitActionRequest
    {
        public string ActionJson;
    }

    [Serializable]
    public class SubmitActionResponse
    {
        public bool Success;
        public int Version;
        public string Error;
        public PlayerViewState View;
    }
}
