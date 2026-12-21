using System;

namespace BrassEngine.Networking
{
    public interface INetworkTransport
    {
        bool IsHost { get; }
        bool IsConnected { get; }
        string LocalPeerId { get; }

        event Action<string> OnRoomHosted;
        event Action OnConnectedToHost;
        event Action<string> OnPeerJoined;
        event Action<string> OnPeerLeft;
        event Action<string, string> OnMessageReceived; // (fromPeerId, payload)
        event Action<string> OnError;

        void HostRoom(string roomCode);
        void JoinRoom(string roomCode);
        void SendToPeer(string peerId, string payload);
        void SendToHost(string payload);
        void Disconnect();
    }
}
