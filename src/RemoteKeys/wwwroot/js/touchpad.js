// File: src/RemoteKeys/wwwroot/js/touchpad.js
import { getSetting, vibrate } from "./settings.js";

// 指の移動量に掛ける倍率は、設定の「マウスの感度」（初期値2.0）。スマホ側の加速は入れていない
// スクロール帯をこの距離（px）なぞるごとに1段階スクロールする。設定の「スクロールの速さ」で割る
const SCROLL_STEP_PX = 24;
const WHEEL_DELTA = 120;
// タップの判定（仕様8.7）。触れてから離すまでの時間と、動いた距離の上限
const TAP_MAX_MS = 200;
const TAP_MAX_PX = 10;
// タップの後、左クリックを送るまで待つ時間。この間に触れると、続けてのタップかドラッグになる
const TAP_WAIT_MS = 250;

export function createTouchpad({ padEl, stripEl, buttonsEl, send, pressOnce, releaseOnce }) {
  // タッチパッドとスクロール帯に触れている指（pointerId → 指の記録）
  // mode は "move"（移動）、"scroll"（スクロール帯）、"second"（2本指のタップの判定だけに使う2本目の指）
  const touches = new Map();
  // マウスボタンを押している指（pointerId → { button, el, once }）
  const buttons = new Map();
  let pendingX = 0;
  let pendingY = 0;
  let frame = 0;
  let scrollAcc = 0;
  // 待っている左クリックがあるか
  let clickPending = false;
  // 待っているクリックを送るまでのタイマー。次に触れている間は止める（0なら動いていない）
  let clickTimer = 0;
  // 最後のタップで指を離した時刻
  let lastTapAt = -Infinity;
  // 2本指のタップの判定中 { startAt, fingers, upCount }
  let twoFinger = null;

  padEl.addEventListener("pointerdown", onPadDown);
  padEl.addEventListener("pointermove", onPadMove);
  for (const el of buttonsEl.querySelectorAll("[data-button]")) {
    el.addEventListener("pointerdown", (e) => pressButton(e, el));
  }
  // 指がどこで離れても、確実に受け取る
  document.addEventListener("pointerup", onUp);
  document.addEventListener("pointercancel", onUp);

  function findTouch(mode) {
    for (const t of touches.values()) {
      if (t.mode === mode) return t;
    }
    return null;
  }

  function onPadDown(e) {
    e.preventDefault();
    const mode = stripEl.contains(e.target) ? "scroll" : "move";

    // 移動とスクロールは、それぞれ最初の指1本だけを使う
    if (mode === "scroll") {
      if (findTouch("scroll")) return;
      touches.set(e.pointerId, { mode, x: e.clientX, y: e.clientY });
      scrollAcc = 0;
      stripEl.classList.add("active");
      return;
    }

    const first = findTouch("move");
    if (first) {
      startTwoFinger(first, e);
      return;
    }

    const now = performance.now();
    // 画面のマウスボタンを押している間は、タップでクリックしない
    const tapOk = buttons.size === 0;
    const t = {
      mode,
      x: e.clientX,
      y: e.clientY,
      startX: e.clientX,
      startY: e.clientY,
      startAt: now,
      tapOk,
      far: false,
      drag: false,
      inTwoFinger: false,
      // タップの直後に触れた指は、続けてのタップかドラッグかが決まるまでポインターを動かさない
      // （2回のクリックの間に位置がずれると、Windowsがダブルクリックとみなさないため）
      afterTap: tapOk && now - lastTapAt <= TAP_WAIT_MS,
      heldX: 0,
      heldY: 0,
      decideTimer: 0,
    };
    if (t.afterTap) {
      // 次に触れたので、待っているクリックのタイマーを止める。タップかドラッグかが決まるまで送らない
      stopClickTimer();
      t.decideTimer = setTimeout(() => decide(t), TAP_MAX_MS);
    }
    touches.set(e.pointerId, t);
  }

  // 2本目の指は動かすのには使わず、2本指のタップの判定だけに使う
  function startTwoFinger(first, e) {
    if (twoFinger || !first.tapOk || first.far || first.drag || buttons.size > 0) return;
    if (performance.now() - first.startAt > TAP_MAX_MS) return;

    const second = {
      mode: "second",
      x: e.clientX,
      y: e.clientY,
      startX: e.clientX,
      startY: e.clientY,
      far: false,
      inTwoFinger: true,
    };
    touches.set(e.pointerId, second);
    // 1本目の指は、続けてのタップやドラッグとしては扱わない
    clearTimeout(first.decideTimer);
    first.afterTap = false;
    first.inTwoFinger = true;
    twoFinger = { startAt: first.startAt, fingers: [first, second], upCount: 0 };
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

    if (!t.far && Math.hypot(e.clientX - t.startX, e.clientY - t.startY) > TAP_MAX_PX) {
      t.far = true;
    }
    if (t.mode === "second") return;

    const speed = getSetting("sensitivity");
    if (t.afterTap) {
      t.heldX += dx * speed;
      t.heldY += dy * speed;
      if (t.far) decide(t);
      return;
    }
    addMove(dx * speed, dy * speed);
  }

  // タップの直後に触れた指が、動いたか長く触れていたとき。
  // クリックを待っていればドラッグにし、待っていなければ普通の移動にする
  function decide(t) {
    if (!t.afterTap) return;
    clearTimeout(t.decideTimer);
    t.afterTap = false;
    if (clickPending) {
      // 待っていたクリックは送らず、左ボタンの押下に置き換える（ノートPCのタッチパッドと同じ）
      cancelClick();
      t.drag = true;
      send({ type: "button", button: "left", action: "down" });
    }
    addMove(t.heldX, t.heldY);
  }

  function addMove(dx, dy) {
    if (dx === 0 && dy === 0) return;
    // 描画1回分（約16ms）ごとにまとめて送る（仕様6.5）
    pendingX += dx;
    pendingY += dy;
    if (!frame) frame = requestAnimationFrame(onFrame);
  }

  function onFrame() {
    frame = 0;
    flushMove();
  }

  // たまっている移動量を送る。1未満の端数は次に持ち越す
  function flushMove() {
    const dx = Math.trunc(pendingX);
    const dy = Math.trunc(pendingY);
    if (dx === 0 && dy === 0) return;
    pendingX -= dx;
    pendingY -= dy;
    send({ type: "move", dx, dy });
  }

  // タップでのクリック。修飾キーの1回押しは使わず、消費もしない。振動しない（仕様8.7）
  function click(button) {
    send({ type: "button", button, action: "down" });
    send({ type: "button", button, action: "up" });
  }

  // 1回目のタップの後、クリックを待ち始める
  function waitClick() {
    clickPending = true;
    clickTimer = setTimeout(() => {
      clickTimer = 0;
      flushClick();
    }, TAP_WAIT_MS);
  }

  function stopClickTimer() {
    clearTimeout(clickTimer);
    clickTimer = 0;
  }

  function cancelClick() {
    stopClickTimer();
    clickPending = false;
  }

  // 待っているクリックがあれば、すぐに送る
  function flushClick() {
    if (!clickPending) return;
    cancelClick();
    click("left");
  }

  // キー・ボタン・スクロールを送る前に呼ぶ（connection.js の beforeSend）。
  // たまっている移動量と、待っているクリックを先に送る（仕様6.5）
  function flush() {
    flushMove();
    flushClick();
  }

  // 指を上へなぞると上スクロール（正の値）
  function scroll(dy) {
    const step = SCROLL_STEP_PX / getSetting("scrollSpeed");
    scrollAcc -= dy;
    const steps = Math.trunc(scrollAcc / step);
    if (steps === 0) return;
    scrollAcc -= steps * step;
    send({ type: "wheel", dy: steps * WHEEL_DELTA });
  }

  function pressButton(e, el) {
    e.preventDefault();
    if (buttons.has(e.pointerId)) return;
    const button = el.dataset.button;
    for (const b of buttons.values()) {
      if (b.button === button) return;
    }
    vibrate();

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
      if (t.mode === "scroll") {
        stripEl.classList.remove("active");
      } else {
        endTouch(t);
      }
    }

    const b = buttons.get(e.pointerId);
    if (b) {
      buttons.delete(e.pointerId);
      b.el.classList.remove("active");
      send({ type: "button", button: b.button, action: "up" });
      releaseOnce(b.once);
    }
  }

  function endTouch(t) {
    clearTimeout(t.decideTimer);
    const now = performance.now();

    if (t.inTwoFinger) {
      endTwoFinger(now);
      return;
    }
    // タップしてからのドラッグは、指を離したら解放する
    if (t.drag) {
      send({ type: "button", button: "left", action: "up" });
      return;
    }

    const isTap = t.tapOk && buttons.size === 0 && !t.far && now - t.startAt <= TAP_MAX_MS;
    if (!isTap) {
      if (t.afterTap) {
        // タップにもドラッグにもならなかった。待っていたクリックを送ってから、止めていた分を動かす
        flushClick();
        addMove(t.heldX, t.heldY);
      }
      return;
    }

    lastTapAt = now;
    if (clickPending) {
      // 続けてのタップ：待っているクリックとあわせて、すぐに送る（ダブルクリック）
      flushClick();
      click("left");
    } else if (t.afterTap) {
      // 3回目以降の続けてのタップ
      click("left");
    } else {
      // 1回のタップ：続けて触れるかを待ってから送る
      waitClick();
    }
  }

  // 2本の指がどちらも離れたら、最初に触れてからの時間と動いた距離で判定する
  function endTwoFinger(now) {
    if (!twoFinger) return;
    twoFinger.upCount += 1;
    if (twoFinger.upCount < twoFinger.fingers.length) return;
    const ok = now - twoFinger.startAt <= TAP_MAX_MS
      && buttons.size === 0
      && twoFinger.fingers.every((f) => !f.far);
    twoFinger = null;
    // 右クリックを送るときも、待っていたクリックが先に送られる（flush）
    if (ok) {
      click("right");
    } else {
      flushClick();
    }
  }

  // 切断や画面の非表示のとき、表示と記録だけを消す（解放はPC側が行う）
  // 待っているクリックは捨て、タップしてからのドラッグも終える
  function reset() {
    for (const t of touches.values()) clearTimeout(t.decideTimer);
    touches.clear();
    for (const b of buttons.values()) b.el.classList.remove("active");
    buttons.clear();
    stripEl.classList.remove("active");
    pendingX = 0;
    pendingY = 0;
    scrollAcc = 0;
    cancelClick();
    lastTapAt = -Infinity;
    twoFinger = null;
  }

  return { flush, reset };
}