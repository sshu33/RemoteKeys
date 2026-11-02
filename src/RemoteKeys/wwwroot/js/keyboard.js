// File: src/RemoteKeys/wwwroot/js/keyboard.js
import { MODIFIERS, SHIFT, createModifiers } from "./modifiers.js";
import { vibrate } from "./settings.js";

// PC側で長押しの連続入力を行うキー（仕様7.3）
const REPEAT_KEYS = new Set([
  "Backspace", "Delete", "ArrowUp", "ArrowDown", "ArrowLeft", "ArrowRight", "Space", "Enter",
]);
const NUM_LOCK = "NumLock";
const HOLD_INTERVAL_MS = 100;
const SOLO_HOLD_MS = 500;

function div(className, text) {
  const el = document.createElement("div");
  el.className = className.trim();
  el.textContent = text;
  return el;
}

// onPanelChange(id)：表示するパネルが変わったとき。id は各パネルのID、または "settings"（設定画面）
export function createKeyboard({ toolbarEl, panelsEl, layouts, send, sendHold, onPanelChange = () => {} }) {
  // 指（pointerId）ごとに、押しているキーを記録する
  const active = new Map();
  const modEls = [];
  const letterEls = [];
  // NumLockの状態で中身が変わるキー
  const dualEls = [];
  const toggleEls = [];
  const panels = [];
  const tabs = [];
  // PCから知らされたNumLockの状態
  let numLock = false;
  const mods = createModifiers((key, action) => send({ type: "key", key, action }), render);

  buildToolbar();
  for (const layout of layouts) buildPanel(layout);
  showPanel(layouts[0].id);
  render();
  renderNumLock();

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
    if (layout.columns) {
      // 縦や横に複数マスを使うキーがあるパネルは、グリッドで並べる
      panelEl.classList.add("grid");
      panelEl.style.gridTemplateColumns = `repeat(${layout.columns}, 1fr)`;
      panelEl.style.gridTemplateRows = `repeat(${layout.rows.length}, 1fr)`;
      for (const cell of layout.rows.flat()) panelEl.append(createCell(cell));
    } else {
      for (const row of layout.rows) {
        const rowEl = div("row", "");
        for (const cell of row) rowEl.append(createCell(cell));
        panelEl.append(rowEl);
      }
    }
    panels.push({ id: layout.id, el: panelEl });
    panelsEl.append(panelEl);
  }

  function createCell(cell) {
    let el;
    if (cell.spacer) {
      // 配置をそろえるための空き。押しても何も送らない
      el = div("key spacer", "");
    } else if (cell.numLockToggle) {
      el = createToggleEl(cell);
    } else if (cell.mod) {
      el = createModEl(cell, "key");
    } else {
      el = createKeyEl(cell);
    }
    if (cell.colSpan) el.style.gridColumn = `span ${cell.colSpan}`;
    if (cell.rowSpan) el.style.gridRow = `span ${cell.rowSpan}`;
    return el;
  }

  // "settings" を渡すと、キーボードのパネルをすべて隠し、どのタブも選んでいない表示にする
  function showPanel(id) {
    for (const p of panels) p.el.hidden = p.id !== id;
    for (const t of tabs) t.el.classList.toggle("selected", t.id === id);
    onPanelChange(id);
  }

  // cell は通常のキー、または NumLockで中身が変わるキー（fn／num）
  function createKeyEl(cell) {
    const pick = () => (cell.num ? (numLock ? cell.num : cell.fn) : cell);
    const def = pick();
    const el = div(`key ${def.className}`, def.label);
    if (cell.upper) letterEls.push({ el, def: cell });
    if (cell.num) dualEls.push({ el, pick });
    el.addEventListener("pointerdown", (e) => press(e, pick(), el));
    el.addEventListener("pointerleave", release);
    return el;
  }

  // NUMキー。PCのNumLockを切り替える。表示はPCから知らされた状態で変わる（setNumLock）
  function createToggleEl(cell) {
    const el = div("key toggle small", cell.label);
    toggleEls.push(el);
    el.addEventListener("pointerdown", (e) => {
      e.preventDefault();
      vibrate();
      send({ type: "key", key: NUM_LOCK, action: "down" });
      send({ type: "key", key: NUM_LOCK, action: "up" });
    });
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

  function renderNumLock() {
    for (const el of toggleEls) el.classList.toggle("on", numLock);
    for (const { el, pick } of dualEls) {
      const def = pick();
      const pressed = el.classList.contains("active");
      el.className = `key ${def.className}`.trim();
      el.classList.toggle("active", pressed);
      el.textContent = def.label;
    }
  }

  // PCから知らされたNumLockの状態を表示に反映する。押している最中のキーは、押したときのキーで解放する
  function setNumLock(on) {
    numLock = on;
    renderNumLock();
  }

  // マウスのクリックにも修飾キーの1回押しを使う（仕様6.4）。押した修飾キーを返す
  function pressOnce() {
    const once = mods.takeOnce();
    for (const key of once) mods.press(key);
    return once;
  }

  // pressOnce で押した修飾キーを、押したのと逆の順に離す
  function releaseOnce(keys) {
    for (const key of [...keys].reverse()) mods.release(key);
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

  return { reset, setNumLock, pressOnce, releaseOnce, showPanel };
}