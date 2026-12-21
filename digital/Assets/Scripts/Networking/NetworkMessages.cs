using System;
using System.Collections.Generic;

namespace BrassEngine.Networking
{
    [Serializable]
    public class NetEnvelope
    {
        public string Type;
        public string Payload;
    }

    [Serializable]
    public class JoinRequestMsg
    {
        public string PlayerName;
    }

    [Serializable]
    public class LobbyPlayerInfo
    {
        public int PlayerId;
        public string PeerId;
        public string Name;
        public bool IsHost;
    }

    [Serializable]
    public class LobbyUpdateMsg
    {
        public string RoomCode;
        public List<LobbyPlayerInfo> Players = new List<LobbyPlayerInfo>();
    }

    [Serializable]
    public class StartGameMsg
    {
        public string ConfigJson;
        public string ViewJson;
    }

    [Serializable]
    public class ActionRequestMsg
    {
        public string ActionJson;
    }

    [Serializable]
    public class StateUpdateMsg
    {
        public string ViewJson;
    }

    [Serializable]
    public class ActionRejectedMsg
    {
        public string Error;
    }
}
