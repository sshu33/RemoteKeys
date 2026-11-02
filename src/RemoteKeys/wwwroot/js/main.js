// File: src/RemoteKeys/wwwroot/js/main.js
import { createConnection } from "./connection.js";
import { createKeyboard } from "./keyboard.js";
import { LAYOUTS } from "./layouts.js";
import { APPEARANCE, SETTINGS, createSettingsPanel, vibrate } from "./settings.js";
import { createTouchpad } from "./touchpad.js";

const dot = document.getElementById("status-dot");
const statusText = document.getElementById("status-text");
const keyboardToggle = document.getElementById("keyboard-toggle");
const settingsToggle = document.getElementById("settings-toggle");
const panelsEl = document.getElementById("panels");

// 再読み込みや履歴から一時コードを再送しないよう、URLから消す（仕様9章）
const pairCode = new URLSearchParams(location.search).get("pair");
if (pairCode !== null) {
  history.replaceState(null, "", location.pathname);
}

// 接続中はPC名だけを表示する
const STATUS_TEXT = {
  connecting: "未接続",
  replaced: "未接続",
  unpaired: "未登録",
  invalidCode: "コードが無効",
};

const connection = createConnection({
  pairCode,
  onStatus: (status, name) => {
    const connected = status === "connected";
    dot.classList.toggle("connected", connected);
    statusText.textContent = connected ? name : STATUS_TEXT[status];
    settings.setConnected(connected);
    if (!connected) {
      keyboard.reset();
      touchpad.reset();
      // 再接続するとPCから最新の状態が届く
      keyboard.setNumLock(false);
    }
  },
  onNumLock: (on) => keyboard.setNumLock(on),
  onSettings: (values) => settings.applyFromPc(values),
  beforeSend: () => touchpad.flush(),
});

// キーボードの初期化で表示するパネルが決まるため、先に作っておく
const settings = createSettingsPanel({
  panelsEl,
  save: (values) => connection.saveSettings(values),
  unpair: () => connection.unpair(),
  openAppearance: () => keyboard.showPanel(APPEARANCE),
});

// 設定画面を閉じたときに戻るパネル
let lastPanel = LAYOUTS[0].id;

const keyboard = createKeyboard({
  toolbarEl: document.getElementById("toolbar"),
  panelsEl,
  layouts: LAYOUTS,
  send: (message) => connection.sendInput(message),
  sendHold: (key) => connection.sendHold(key),
  onPanelChange: (id) => {
    const view = id === SETTINGS || id === APPEARANCE ? id : null;
    settings.setView(view);
    settingsToggle.classList.toggle("selected", view !== null);
    if (!view) lastPanel = id;
  },
});

const touchpad = createTouchpad({
  padEl: document.getElementById("touchpad"),
  stripEl: document.getElementById("scroll-strip"),
  buttonsEl: document.getElementById("mouse-buttons"),
  send: (message) => connection.sendInput(message),
  pressOnce: () => keyboard.pressOnce(),
  releaseOnce: (keys) => keyboard.releaseOnce(keys),
});

function setKeyboardHidden(hidden) {
  document.body.classList.toggle("keyboard-hidden", hidden);
  keyboardToggle.classList.toggle("off", hidden);
}

// キーボードを隠すとタッチパッドが広がる。修飾キーの列は残す。ページを開いたときは表示から始める
keyboardToggle.addEventListener("pointerdown", (e) => {
  e.preventDefault();
  vibrate();
  setKeyboardHidden(!document.body.classList.contains("keyboard-hidden"));
});

// 設定画面はキーボードの場所に出す（タッチパッドで試しながら調整できるように）
// 見た目の画面では設定画面に戻り、設定画面では元のパネルに戻る
settingsToggle.addEventListener("pointerdown", (e) => {
  e.preventDefault();
  vibrate();
  const view = settings.getView();
  if (view === APPEARANCE) {
    keyboard.showPanel(SETTINGS);
  } else if (view === SETTINGS) {
    keyboard.showPanel(lastPanel);
  } else {
    setKeyboardHidden(false);
    keyboard.showPanel(SETTINGS);
  }
});

document.addEventListener("contextmenu", (e) => e.preventDefault());

document.addEventListener("visibilitychange", () => {
  if (document.visibilityState === "hidden") {
    keyboard.reset();
    touchpad.reset();
    connection.sendInput({ type: "releaseAll" });
  } else {
    // 別の画面に置き換えられて止まっていたら、表示されたときに接続し直す
    connection.resume();
  }
});

connection.connect();