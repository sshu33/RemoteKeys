// File: src/RemoteKeys/wwwroot/js/touchpad.js
// 指の移動量に掛ける倍率。スマホ側の加速はまだ入れない（Windows側の加速が効くかを確かめてから決める）
const SPEED = 2.0;
// スクロール帯をこの距離（px）なぞるごとに1段階スクロールする
const SCROLL_STEP_PX = 24;
const WHEEL_DELTA = 120;
const VIBRATE_MS = 10;

export function createTouchpad({ padEl, stripEl, buttonsEl, send, pressOnce, releaseOnce }) {
  // タッチパッドとスクロール帯に触れている指（pointerId → { mode, x, y }）
  const touches = new Map();
  // マウスボタンを押している指（pointerId → { button, el, once }）
  const buttons = new Map();
  let pendingX = 0;
  let pendingY = 0;
  let frame = 0;
  let scrollAcc = 0;

  padEl.addEventListener("pointerdown", onPadDown);
  padEl.addEventListener("pointermove", onPadMove);
  for (const el of buttonsEl.querySelectorAll("[data-button]")) {
    el.addEventListener("pointerdown", (e) => pressButton(e, el));
  }
  // 指がどこで離れても、確実に受け取る
  document.addEventListener("pointerup", onUp);
  document.addEventListener("pointercancel", onUp);

  function onPadDown(e) {
    e.preventDefault();
    const mode = stripEl.contains(e.target) ? "scroll" : "move";
    // 移動とスクロールは、それぞれ最初の指1本だけを使う
    for (const t of touches.values()) {
      if (t.mode === mode) return;
    }
    touches.set(e.pointerId, { mode, x: e.clientX, y: e.clientY });
    if (mode === "scroll") {
      scrollAcc = 0;
      stripEl.classList.add("active");
    }
  }

  function onPadMove(e) {
    const t = touches.get(e.pointerId);
    if (!t) return;
    const dx = e.clientX - t.x;
    const dy = e.clientY - t.y;
    t.x = e.clientX;
    t.y = e.clientY;

    if (t.mode === "scroll") {
      scroll(dy);
      return;
    }
    // 描画1回分（約16ms）ごとにまとめて送る（仕様6.5）
    pendingX += dx * SPEED;
    pendingY += dy * SPEED;
    if (!frame) frame = requestAnimationFrame(onFrame);
  }

  function onFrame() {
    frame = 0;
    flush();
  }

  // たまっている移動量を送る。1未満の端数は次に持ち越す
  function flush() {
    const dx = Math.trunc(pendingX);
    const dy = Math.trunc(pendingY);
    if (dx === 0 && dy === 0) return;
    pendingX -= dx;
    pendingY -= dy;
    send({ type: "move", dx, dy });
  }

  // 指を上へなぞると上スクロール（正の値）
  function scroll(dy) {
    scrollAcc -= dy;
    const steps = Math.trunc(scrollAcc / SCROLL_STEP_PX);
    if (steps === 0) return;
    scrollAcc -= steps * SCROLL_STEP_PX;
    send({ type: "wheel", dy: steps * WHEEL_DELTA });
  }

  function pressButton(e, el) {
    e.preventDefault();
    if (buttons.has(e.pointerId)) return;
    const button = el.dataset.button;
    for (const b of buttons.values()) {
      if (b.button === button) return;
    }
    if (navigator.vibrate) navigator.vibrate(VIBRATE_MS);

    // 修飾キーの1回押しはクリックにも使う。ボタンを離すまで修飾キーも押したままにする（仕様6.4）
    const once = pressOnce();
    send({ type: "button", button, action: "down" });
    buttons.set(e.pointerId, { button, el, once });
    el.classList.add("active");
  }

  function onUp(e) {
    const t = touches.get(e.pointerId);
    if (t) {
      touches.delete(e.pointerId);
      if (t.mode === "scroll") stripEl.classList.remove("active");
    }

    const b = buttons.get(e.pointerId);
    if (b) {
      buttons.delete(e.pointerId);
      b.el.classList.remove("active");
      send({ type: "button", button: b.button, action: "up" });
      releaseOnce(b.once);
    }
  }

  // 切断や画面の非表示のとき、表示と記録だけを消す（解放はPC側が行う）
  function reset() {
    touches.clear();
    for (const b of buttons.values()) b.el.classList.remove("active");
    buttons.clear();
    stripEl.classList.remove("active");
    pendingX = 0;
    pendingY = 0;
    scrollAcc = 0;
  }

  return { flush, reset };
}