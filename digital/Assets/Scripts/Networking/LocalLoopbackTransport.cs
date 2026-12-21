using System;
using System.Collections.Generic;

namespace BrassEngine.Networking
{
    /// <summary>
    /// In-memory transport for testing Host + multiple Clients in Unity Editor Play Mode or unit tests.
    /// </summary>
    public class LocalLoopbackTransport : INetworkTransport
    {
        private static readonly Dictionary<string, LocalLoopbackTransport> Rooms = new Dictionary<string, LocalLoopbackTransport>();

        private string _roomCode;
        private readonly Dictionary<string, LocalLoopbackTransport> _peers = new Dictionary<string, LocalLoopbackTransport>();
        private LocalLoopbackTransport _hostTransport;

        public bool IsHost { get; private set; }
        public bool IsConnected { get; private set; }
        public string LocalPeerId { get; } = Guid.NewGuid().ToString("N").Substring(0, 8);

        public event Action<string> OnRoomHosted;
        public event Action OnConnectedToHost;
        public event Action<string> OnPeerJoined;
        public event Action<string> OnPeerLeft;
        public event Action<string, string> OnMessageReceived;
        public event Action<string> OnError;

        public void HostRoom(string roomCode)
        {
            IsHost = true;
            IsConnected = true;
            _roomCode = roomCode;
            Rooms[roomCode] = this;
            OnRoomHosted?.Invoke(roomCode);
        }

        public void JoinRoom(string roomCode)
        {
            if (!Rooms.TryGetValue(roomCode, out var host))
            {
                OnError?.Invoke($"Room '{roomCode}' not found.");
                return;
            }
            IsHost = false;
            IsConnected = true;
            _roomCode = roomCode;
            _hostTransport = host;
            host._peers[LocalPeerId] = this;
            OnConnectedToHost?.Invoke();
            host.OnPeerJoined?.Invoke(LocalPeerId);
        }

        public void SendToPeer(string peerId, string payload)
        {
            if (!IsHost) return;
            if (_peers.TryGetValue(peerId, out var peer))
            {
                peer.OnMessageReceived?.Invoke("HOST", payload);
            }
        }

        public void SendToHost(string payload)
        {
            if (IsHost)
            {
                OnMessageReceived?.Invoke(LocalPeerId, payload);
            }
            else if (_hostTransport != null)
            {
                _hostTransport.OnMessageReceived?.Invoke(LocalPeerId, payload);
            }
        }

        public void Disconnect()
        {
            if (IsHost && !string.IsNullOrEmpty(_roomCode))
            {
                Rooms.Remove(_roomCode);
                _peers.Clear();
            }
            else if (_hostTransport != null)
            {
                _hostTransport._peers.Remove(LocalPeerId);
                _hostTransport.OnPeerLeft?.Invoke(LocalPeerId);
                _hostTransport = null;
            }
            IsConnected = false;
        }
    }
}
