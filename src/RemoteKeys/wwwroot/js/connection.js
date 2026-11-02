// File: src/RemoteKeys/wwwroot/js/connection.js
const PING_INTERVAL_MS = 1000;
const PONG_TIMEOUT_MS = 3000;
const RECONNECT_DELAY_MS = 1000;
const CONNECT_TIMEOUT_MS = 3000;
const TOKEN_KEY = "remotekeys.token";

// onStatus(status, name)：status は "connecting"／"connected"／"unpaired"／"invalidCode"／"replaced"
// pairCode：QRコードのURLから取り出した一時コード。最初の接続で1回だけ使う
// beforeSend：移動以外の入力を送る直前に呼ぶ。たまっている移動量を先に送るために使う（仕様6.5）
// onSettings(values)：PCから設定画面の設定が届いたとき
export function createConnection({
  pairCode = null, onStatus, onNumLock, onSettings = () => {}, beforeSend = () => {},
}) {
  let socket = null;
  let authed = false;
  let stopReason = null;
  let pendingPairCode = pairCode;
  let seq = 0;
  let lastPong = 0;
  let pingTimer = null;

  function connect() {
    if (!pendingPairCode && !localStorage.getItem(TOKEN_KEY)) {
      stop("unpaired");
      return;
    }

    const ws = new WebSocket(`ws://${location.host}/ws`);
    socket = ws;
    authed = false;

    // 認証まで済まなければやり直す（回線がないと、接続の試みが止まったままになることがあるため）
    const connectTimer = setTimeout(() => {
      if (ws !== socket || authed) return;
      handleClosed();
      ws.close();
    }, CONNECT_TIMEOUT_MS);

    ws.addEventListener("open", () => {
      if (ws !== socket) return;
      if (pendingPairCode) {
        sendRaw({ type: "pair", code: pendingPairCode });
        // 一時コードは1回だけ使う。失敗しても送り直さない
        pendingPairCode = null;
      } else {
        sendHello();
      }
    });

    ws.addEventListener("message", (e) => {
      if (ws !== socket) return;
      let message;
      try {
        message = JSON.parse(e.data);
      } catch {
        return;
      }
      switch (message.type) {
        case "paired":
          localStorage.setItem(TOKEN_KEY, message.token);
          sendHello();
          break;
        case "welcome":
          clearTimeout(connectTimer);
          authed = true;
          seq = 0;
          lastPong = Date.now();
          pingTimer = setInterval(tick, PING_INTERVAL_MS);
          onStatus("connected", String(message.name ?? ""));
          break;
        case "settings":
          onSettings(message.values);
          break;
        case "pong":
          lastPong = Date.now();
          break;
        case "numlock":
          onNumLock(message.on === true);
          break;
        case "error":
          handleError(message.message);
          break;
      }
    });

    ws.addEventListener("close", () => {
      clearTimeout(connectTimer);
      if (ws !== socket) return;
      handleClosed();
    });
  }

  // 認証できないとき、別の画面に置き換えられたとき、PCのトレイから切断されたときは、自動の再接続を止める
  function handleError(message) {
    if (message === "unauthorized") {
      // PCに登録がないトークンは、持っていても使えないので消す
      localStorage.removeItem(TOKEN_KEY);
      stop("unpaired");
    } else if (message === "invalid code") {
      stop("invalidCode");
    } else if (message === "replaced" || message === "disconnected") {
      // どちらも「未接続」と表示し、画面がもう一度表示されたときに再接続する
      stop("replaced");
    }
  }

  function sendHello() {
    sendRaw({ type: "hello", token: localStorage.getItem(TOKEN_KEY) });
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

  function clearSocket() {
    socket = null;
    authed = false;
    clearInterval(pingTimer);
    pingTimer = null;
  }

  function handleClosed() {
    clearSocket();
    onStatus("connecting");
    if (!stopReason) setTimeout(connect, RECONNECT_DELAY_MS);
  }

  function stop(reason) {
    stopReason = reason;
    const old = socket;
    clearSocket();
    onStatus(reason);
    if (old) old.close();
  }

  // 置き換えで止めた接続を、画面がもう一度表示されたときに再開する
  function resume() {
    if (stopReason !== "replaced") return;
    stopReason = null;
    connect();
  }

  function sendRaw(message) {
    if (socket && socket.readyState === WebSocket.OPEN) {
      socket.send(JSON.stringify(message));
      return true;
    }
    return false;
  }

  // 切断中や認証前の操作はためずに捨てる
  function sendInput(message) {
    if (!authed || !socket || socket.readyState !== WebSocket.OPEN) return;
    // キー・ボタン・スクロールの前に、たまっている移動量を先に送る（順番をまたいでまとめない）
    if (message.type !== "move") beforeSend();
    seq += 1;
    sendRaw({ ...message, seq });
  }

  // 長押し中の合図。seq は付けない（仕様6.2）
  function sendHold(key) {
    if (!authed) return;
    sendRaw({ type: "hold", key });
  }

  // 設定画面の設定をPCに保存する。入力操作ではないので seq は付けない
  function saveSettings(values) {
    if (!authed) return;
    sendRaw({ type: "saveSettings", values });
  }

  // このブラウザのトークンだけを消す。PCのトレイの登録は残る
  function unpair() {
    localStorage.removeItem(TOKEN_KEY);
    stop("unpaired");
  }

  return { connect, resume, sendInput, sendHold, saveSettings, unpair };
}