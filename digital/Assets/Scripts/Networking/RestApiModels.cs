using System;
using System.Collections.Generic;
using BrassEngine.Core;

namespace BrassEngine.Networking
{
    [Serializable]
    public class RestErrorResponse
    {
        public string Error;
    }

    [Serializable]
    public class RestQueueJoinRequest
    {
        public string PlayerName;
        public int PlayerCount = 2;
    }

    [Serializable]
    public class RestQueueJoinResponse
    {
        public string QueueId;
        public string Token;
        public string Status;
        public int WaitingCount;
        public int TargetPlayerCount;
        public string RoomCode;
        public int PlayerId;
    }

    [Serializable]
    public class RestQueueStatusResponse
    {
        public string Status;
        public int WaitingCount;
        public int TargetPlayerCount;
        public string RoomCode;
        public int PlayerId;
        public string Token;
    }

    [Serializable]
    public class RestCreateRoomRequest
    {
        public string PlayerName;
    }

    [Serializable]
    public class RestJoinRoomRequest
    {
        public string PlayerName;
    }

    [Serializable]
    public class RestRoomSessionResponse
    {
        public string RoomCode;
        public int PlayerId;
        public string Token;
        public bool IsHost;
        public int Version;
    }

    [Serializable]
    public class RestRoomLobbyPlayer
    {
        public int PlayerId;
        public string Name;
        public bool IsHost;
        public bool IsConnected;
    }

    [Serializable]
    public class RestRoomLobbySnapshot
    {
        public string RoomCode;
        public int HostPlayerId;
        public bool IsStarted;
        public int MinPlayers;
        public int MaxPlayers;
        public List<RestRoomLobbyPlayer> Players = new List<RestRoomLobbyPlayer>();
    }

    [Serializable]
    public class RestRoomStateResponse
    {
        public int Version;
        public bool GameStarted;
        public string RoomCode;
        public int PlayerId;
        public string ConfigJson;
        public RestRoomLobbySnapshot Lobby;
        public PlayerViewState View;
    }

    [Serializable]
    public class RestSubmitActionRequest
    {
        public string ActionJson;
    }

    [Serializable]
    public class RestSubmitActionResponse
    {
        public bool Success;
        public int Version;
        public string Error;
        public PlayerViewState View;
    }
}
