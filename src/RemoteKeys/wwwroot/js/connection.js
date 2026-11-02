// File: src/RemoteKeys/wwwroot/js/connection.js
const PING_INTERVAL_MS = 1000;
const PONG_TIMEOUT_MS = 3000;
const RECONNECT_DELAY_MS = 1000;
const CONNECT_TIMEOUT_MS = 3000;

export function createConnection(onStatusChange, onNumLock) {
  let socket = null;
  let seq = 0;
  let lastPong = 0;
  let pingTimer = null;

  function connect() {
    const ws = new WebSocket(`ws://${location.host}/ws`);
    socket = ws;

    // 回線がないと接続の試みが止まったままになることがあるため、時間を区切ってやり直す
    const connectTimer = setTimeout(() => {
      if (ws !== socket || ws.readyState !== WebSocket.CONNECTING) return;
      handleClosed();
      ws.close();
    }, CONNECT_TIMEOUT_MS);

    ws.addEventListener("open", () => {
      clearTimeout(connectTimer);
      if (ws !== socket) return;
      seq = 0;
      lastPong = Date.now();
      pingTimer = setInterval(tick, PING_INTERVAL_MS);
      onStatusChange(true);
    });

    ws.addEventListener("message", (e) => {
      if (ws !== socket) return;
      let message;
      try {
        message = JSON.parse(e.data);
      } catch {
        return;
      }
      if (message.type === "pong") {
        lastPong = Date.now();
      } else if (message.type === "numlock") {
        onNumLock(message.on === true);
      }
    });

    ws.addEventListener("close", () => {
      clearTimeout(connectTimer);
      if (ws !== socket) return;
      handleClosed();
    });
  }

  // 応答が途絶えたら、古い接続を待たずに捨てて再接続する
  function tick() {
    if (Date.now() - lastPong > PONG_TIMEOUT_MS) {
      const old = socket;
      handleClosed();
      old.close();
      return;
    }
    sendRaw({ type: "ping", t: Date.now() });
  }

  function handleClosed() {
    socket = null;
    clearInterval(pingTimer);
    pingTimer = null;
    onStatusChange(false);
    setTimeout(connect, RECONNECT_DELAY_MS);
  }

  function sendRaw(message) {
    if (socket && socket.readyState === WebSocket.OPEN) {
      socket.send(JSON.stringify(message));
      return true;
    }
    return false;
  }

  // 切断中の操作はためずに捨てる
  function sendInput(message) {
    if (!socket || socket.readyState !== WebSocket.OPEN) return;
    seq += 1;
    sendRaw({ ...message, seq });
  }

  // 長押し中の合図。seq は付けない（仕様6.2）
  function sendHold(key) {
    sendRaw({ type: "hold", key });
  }

  return { connect, sendInput, sendHold };
}