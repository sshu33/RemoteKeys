// File: src/RemoteKeys/wwwroot/js/main.js
import { createConnection } from "./connection.js";
import { createKeyboard } from "./keyboard.js";
import { LAYOUTS } from "./layouts.js";
import { createTouchpad } from "./touchpad.js";

const dot = document.getElementById("status-dot");
const statusText = document.getElementById("status-text");
const keyboardToggle = document.getElementById("keyboard-toggle");

const connection = createConnection(
  (connected) => {
    dot.classList.toggle("connected", connected);
    statusText.textContent = connected ? "接続中" : "未接続";
    if (!connected) {
      keyboard.reset();
      touchpad.reset();
      // 再接続するとPCから最新の状態が届く
      keyboard.setNumLock(false);
    }
  },
  (on) => keyboard.setNumLock(on),
  () => touchpad.flush(),
);

const keyboard = createKeyboard({
  toolbarEl: document.getElementById("toolbar"),
  panelsEl: document.getElementById("panels"),
  layouts: LAYOUTS,
  send: (message) => connection.sendInput(message),
  sendHold: (key) => connection.sendHold(key),
});

const touchpad = createTouchpad({
  padEl: document.getElementById("touchpad"),
  stripEl: document.getElementById("scroll-strip"),
  buttonsEl: document.getElementById("mouse-buttons"),
  send: (message) => connection.sendInput(message),
  pressOnce: () => keyboard.pressOnce(),
  releaseOnce: (keys) => keyboard.releaseOnce(keys),
});

// キーボードを隠すとタッチパッドが広がる。修飾キーの列は残す。ページを開いたときは表示から始める
keyboardToggle.addEventListener("pointerdown", (e) => {
  e.preventDefault();
  if (navigator.vibrate) navigator.vibrate(10);
  const hidden = document.body.classList.toggle("keyboard-hidden");
  keyboardToggle.classList.toggle("off", hidden);
});

document.addEventListener("contextmenu", (e) => e.preventDefault());

document.addEventListener("visibilitychange", () => {
  if (document.visibilityState === "hidden") {
    keyboard.reset();
    touchpad.reset();
    connection.sendInput({ type: "releaseAll" });
  }
});

connection.connect();