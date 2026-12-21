using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace BrassEngine.Networking
{
    /// <summary>
    /// Unity WebGL P2P transport backed by PeerJS WebRTC DataChannels in WebRtcBridge.jslib.
    /// Must live on a GameObject named "BrassNetworkBridge" so JS SendMessage callbacks reach it.
    /// </summary>
    public class WebGLWebRtcTransport : MonoBehaviour, INetworkTransport
    {
        public bool IsHost { get; private set; }
        public bool IsConnected { get; private set; }
        public string LocalPeerId { get; private set; } = "local";

        public event Action<string> OnRoomHosted;
        public event Action OnConnectedToHost;
        public event Action<string> OnPeerJoined;
        public event Action<string> OnPeerLeft;
        public event Action<string, string> OnMessageReceived;
        public event Action<string> OnError;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern void BrassWebRtc_HostRoom(string roomCode);

        [DllImport("__Internal")]
        private static extern void BrassWebRtc_JoinRoom(string roomCode);

        [DllImport("__Internal")]
        private static extern void BrassWebRtc_SendToPeer(string peerId, string payload);

        [DllImport("__Internal")]
        private static extern void BrassWebRtc_SendToHost(string payload);

        [DllImport("__Internal")]
        private static extern void BrassWebRtc_Disconnect();
#endif

        public void HostRoom(string roomCode)
        {
            IsHost = true;
#if UNITY_WEBGL && !UNITY_EDITOR
            BrassWebRtc_HostRoom(roomCode);
#else
            OnError?.Invoke("WebGLWebRtcTransport only runs in WebGL builds. Use LocalLoopbackTransport in Editor.");
#endif
        }

        public void JoinRoom(string roomCode)
        {
            IsHost = false;
#if UNITY_WEBGL && !UNITY_EDITOR
            BrassWebRtc_JoinRoom(roomCode);
#else
            OnError?.Invoke("WebGLWebRtcTransport only runs in WebGL builds. Use LocalLoopbackTransport in Editor.");
#endif
        }

        public void SendToPeer(string peerId, string payload)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            BrassWebRtc_SendToPeer(peerId, payload);
#endif
        }

        public void SendToHost(string payload)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            BrassWebRtc_SendToHost(payload);
#endif
        }

        public void Disconnect()
        {
            IsConnected = false;
#if UNITY_WEBGL && !UNITY_EDITOR
            BrassWebRtc_Disconnect();
#endif
        }

        // --- Callbacks invoked from WebRtcBridge.jslib via SendMessage ---

        public void JsOnRoomHosted(string roomCode)
        {
            IsConnected = true;
            LocalPeerId = "HOST";
            OnRoomHosted?.Invoke(roomCode);
        }

        public void JsOnConnectedToHost(string peerId)
        {
            IsConnected = true;
            LocalPeerId = peerId;
            OnConnectedToHost?.Invoke();
        }

        public void JsOnPeerJoined(string peerId)
        {
            OnPeerJoined?.Invoke(peerId);
        }

        public void JsOnPeerLeft(string peerId)
        {
            OnPeerLeft?.Invoke(peerId);
        }

        public void JsOnMessageReceived(string packed)
        {
            // Format: "<peerId>|<jsonPayload>"
            int sep = packed.IndexOf('|');
            if (sep <= 0) return;
            string fromPeerId = packed.Substring(0, sep);
            string payload = packed.Substring(sep + 1);
            OnMessageReceived?.Invoke(fromPeerId, payload);
        }

        public void JsOnError(string error)
        {
            OnError?.Invoke(error);
        }
    }
}
