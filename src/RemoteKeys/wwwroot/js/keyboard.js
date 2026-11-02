// File: src/RemoteKeys/wwwroot/js/keyboard.js
export function createKeyboard(container, layout, send) {
  // 指（pointerId）ごとに、押しているキーを記録する
  const active = new Map();

  for (const row of layout) {
    const rowEl = document.createElement("div");
    rowEl.className = "row";

    for (const def of row) {
      const el = document.createElement("div");
      el.className = `key ${def.className}`.trim();
      el.textContent = def.label;

      el.addEventListener("pointerdown", (e) => press(e, def.key, el));
      el.addEventListener("pointerup", release);
      el.addEventListener("pointercancel", release);
      el.addEventListener("pointerleave", release);

      rowEl.append(el);
    }
    container.append(rowEl);
  }

  function press(e, keyId, el) {
    e.preventDefault();
    // タッチは押した要素に自動で捕捉されるため、外して「キーの外に出た」を検出できるようにする
    if (el.hasPointerCapture(e.pointerId)) {
      el.releasePointerCapture(e.pointerId);
    }
    if (active.has(e.pointerId)) return;

    active.set(e.pointerId, { keyId, el });
    el.classList.add("active");
    send({ type: "key", key: keyId, action: "down" });
  }

  function release(e) {
    const entry = active.get(e.pointerId);
    if (!entry) return;

    active.delete(e.pointerId);
    entry.el.classList.remove("active");
    send({ type: "key", key: entry.keyId, action: "up" });
  }

  // 切断や画面の非表示のとき、表示と記録だけを消す（解放はPC側が行う）
  function reset() {
    for (const { el } of active.values()) {
      el.classList.remove("active");
    }
    active.clear();
  }

  return { reset };
}