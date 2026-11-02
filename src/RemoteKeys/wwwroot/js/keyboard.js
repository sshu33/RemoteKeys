// File: src/RemoteKeys/wwwroot/js/keyboard.js
import { MODIFIERS, SHIFT, createModifiers } from "./modifiers.js";

// PC側で長押しの連続入力を行うキー（仕様7.3）
const REPEAT_KEYS = new Set([
  "Backspace", "Delete", "ArrowUp", "ArrowDown", "ArrowLeft", "ArrowRight", "Space", "Enter",
]);
const HOLD_INTERVAL_MS = 100;
const SOLO_HOLD_MS = 500;
const VIBRATE_MS = 10;

function div(className, text) {
  const el = document.createElement("div");
  el.className = className.trim();
  el.textContent = text;
  return el;
}

function vibrate() {
  if (navigator.vibrate) navigator.vibrate(VIBRATE_MS);
}

export function createKeyboard({ toolbarEl, panelsEl, layouts, send, sendHold }) {
  // 指（pointerId）ごとに、押しているキーを記録する
  const active = new Map();
  const modEls = [];
  const letterEls = [];
  const panels = [];
  const tabs = [];
  const mods = createModifiers((key, action) => send({ type: "key", key, action }), render);

  buildToolbar();
  for (const layout of layouts) buildPanel(layout);
  showPanel(layouts[0].id);
  render();

  // パネルを切り替えて要素が隠れても、指を離したことを確実に受け取る
  document.addEventListener("pointerup", release);
  document.addEventListener("pointercancel", release);

  function buildToolbar() {
    for (const layout of layouts) {
      const el = div("tool panel-tab", layout.label);
      el.addEventListener("pointerdown", (e) => {
        e.preventDefault();
        vibrate();
        showPanel(layout.id);
      });
      tabs.push({ id: layout.id, el });
      toolbarEl.append(el);
    }
    toolbarEl.append(div("toolbar-gap", ""));
    for (const m of MODIFIERS) {
      toolbarEl.append(createModEl({ label: m.label, mod: m.key }, "tool"));
    }
  }

  function buildPanel(layout) {
    const panelEl = div("panel", "");
    for (const row of layout.rows) {
      const rowEl = div("row", "");
      for (const def of row) {
        rowEl.append(def.mod ? createModEl(def, "key") : createKeyEl(def));
      }
      panelEl.append(rowEl);
    }
    panels.push({ id: layout.id, el: panelEl });
    panelsEl.append(panelEl);
  }

  function showPanel(id) {
    for (const p of panels) p.el.hidden = p.id !== id;
    for (const t of tabs) t.el.classList.toggle("selected", t.id === id);
  }

  function createKeyEl(def) {
    const el = div(`key ${def.className}`, def.label);
    if (def.upper) letterEls.push({ el, def });
    el.addEventListener("pointerdown", (e) => press(e, def, el));
    el.addEventListener("pointerleave", release);
    return el;
  }

  // 修飾キー。ShiftとCtrlは触れた時点で切り替え、WinとAltは長押しを見分けるため指を離した時点で切り替える
  function createModEl(def, base) {
    const el = div(`${base} mod ${def.className ?? ""}`, def.label);
    modEls.push({ key: def.mod, el });
    const soloOnHold = MODIFIERS.find((m) => m.key === def.mod)?.soloOnHold;
    let pointerId = null;
    let timer = null;
    let fired = false;

    el.addEventListener("pointerdown", (e) => {
      e.preventDefault();
      if (el.hasPointerCapture(e.pointerId)) el.releasePointerCapture(e.pointerId);
      if (pointerId !== null) return;
      vibrate();
      if (!soloOnHold) {
        mods.cycle(def.mod);
        return;
      }
      pointerId = e.pointerId;
      fired = false;
      el.classList.add("active");
      timer = setTimeout(() => {
        fired = true;
        vibrate();
        mods.tapSolo(def.mod);
      }, SOLO_HOLD_MS);
    });

    const end = (commit) => (e) => {
      if (e.pointerId !== pointerId) return;
      clearTimeout(timer);
      pointerId = null;
      el.classList.remove("active");
      if (commit && !fired) mods.cycle(def.mod);
    };
    el.addEventListener("pointerup", end(true));
    el.addEventListener("pointercancel", end(false));
    el.addEventListener("pointerleave", end(false));
    return el;
  }

  function press(e, def, el) {
    e.preventDefault();
    // タッチは押した要素に自動で捕捉されるため、外して「キーの外に出た」を検出できるようにする
    if (el.hasPointerCapture(e.pointerId)) el.releasePointerCapture(e.pointerId);
    if (active.has(e.pointerId)) return;
    vibrate();

    const fixedShift = def.shift !== undefined;
    // 1回押しは記号でも消費する。記号のShiftは下で別に合わせる
    const once = mods.takeOnce().filter((key) => !(fixedShift && key === SHIFT));
    const entry = { el, def, once, shiftAdjust: null, holdTimer: null };

    for (const key of once) mods.press(key);
    if (def.shift === true && !mods.isDown(SHIFT)) {
      mods.press(SHIFT);
      entry.shiftAdjust = "pressed";
    } else if (def.shift === false && mods.isDown(SHIFT)) {
      send({ type: "key", key: SHIFT, action: "up" });
      entry.shiftAdjust = "lifted";
    }

    send({ type: "key", key: def.key, action: "down" });
    if (REPEAT_KEYS.has(def.key)) {
      entry.holdTimer = setInterval(() => sendHold(def.key), HOLD_INTERVAL_MS);
    }

    active.set(e.pointerId, entry);
    el.classList.add("active");
  }

  function release(e) {
    const entry = active.get(e.pointerId);
    if (!entry) return;

    active.delete(e.pointerId);
    clearInterval(entry.holdTimer);
    entry.el.classList.remove("active");
    send({ type: "key", key: entry.def.key, action: "up" });

    if (entry.shiftAdjust === "pressed") {
      mods.release(SHIFT);
    } else if (entry.shiftAdjust === "lifted" && mods.isDown(SHIFT)) {
      send({ type: "key", key: SHIFT, action: "down" });
    }
    for (const key of [...entry.once].reverse()) mods.release(key);
  }

  function render() {
    for (const { key, el } of modEls) {
      const s = mods.getState(key);
      el.classList.toggle("once", s === "once");
      el.classList.toggle("lock", s === "lock");
    }
    const upper = mods.getState(SHIFT) !== "off";
    for (const { el, def } of letterEls) {
      el.textContent = upper ? def.upper : def.label;
    }
  }

  // 切断や画面の非表示のとき、表示と記録だけを消す（解放はPC側が行う）
  function reset() {
    for (const entry of active.values()) {
      clearInterval(entry.holdTimer);
      entry.el.classList.remove("active");
    }
    active.clear();
    mods.reset();
  }

  return { reset };
}