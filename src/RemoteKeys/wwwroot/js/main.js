// File: src/RemoteKeys/wwwroot/js/main.js
import { createConnection } from "./connection.js";
import { createKeyboard } from "./keyboard.js";
import { LAYOUTS } from "./layouts.js";

const dot = document.getElementById("status-dot");
const statusText = document.getElementById("status-text");

const connection = createConnection((connected) => {
  dot.classList.toggle("connected", connected);
  statusText.textContent = connected ? "接続中" : "未接続";
  if (!connected) {
    keyboard.reset();
  }
});

const keyboard = createKeyboard({
  toolbarEl: document.getElementById("toolbar"),
  panelsEl: document.getElementById("panels"),
  layouts: LAYOUTS,
  send: (message) => connection.sendInput(message),
  sendHold: (key) => connection.sendHold(key),
});

document.addEventListener("contextmenu", (e) => e.preventDefault());

document.addEventListener("visibilitychange", () => {
  if (document.visibilityState === "hidden") {
    keyboard.reset();
    connection.sendInput({ type: "releaseAll" });
  }
});

connection.connect();