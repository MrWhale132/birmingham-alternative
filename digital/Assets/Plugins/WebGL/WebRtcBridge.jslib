mergeInto(LibraryManager.library, {
  BrassWebRtc_HostRoom: function (roomCodePtr) {
    var roomCode = UTF8ToString(roomCodePtr);
    if (window.BrassP2P && window.BrassP2P.hostRoom) {
      window.BrassP2P.hostRoom(roomCode);
    } else {
      SendMessage("BrassNetworkBridge", "JsOnError", "BrassP2P JS bridge not loaded in index.html.");
    }
  },

  BrassWebRtc_JoinRoom: function (roomCodePtr) {
    var roomCode = UTF8ToString(roomCodePtr);
    if (window.BrassP2P && window.BrassP2P.joinRoom) {
      window.BrassP2P.joinRoom(roomCode);
    } else {
      SendMessage("BrassNetworkBridge", "JsOnError", "BrassP2P JS bridge not loaded in index.html.");
    }
  },

  BrassWebRtc_SendToPeer: function (peerIdPtr, payloadPtr) {
    var peerId = UTF8ToString(peerIdPtr);
    var payload = UTF8ToString(payloadPtr);
    if (window.BrassP2P && window.BrassP2P.sendToPeer) {
      window.BrassP2P.sendToPeer(peerId, payload);
    }
  },

  BrassWebRtc_SendToHost: function (payloadPtr) {
    var payload = UTF8ToString(payloadPtr);
    if (window.BrassP2P && window.BrassP2P.sendToHost) {
      window.BrassP2P.sendToHost(payload);
    }
  },

  BrassWebRtc_Disconnect: function () {
    if (window.BrassP2P && window.BrassP2P.disconnect) {
      window.BrassP2P.disconnect();
    }
  }
});
