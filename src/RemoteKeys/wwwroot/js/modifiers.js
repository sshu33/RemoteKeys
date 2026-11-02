// File: src/RemoteKeys/wwwroot/js/modifiers.js
export const SHIFT = "ShiftLeft";

export const MODIFIERS = [
  { key: "ShiftLeft", label: "Shift" },
  { key: "ControlLeft", label: "Ctrl" },
  { key: "AltLeft", label: "Alt", soloOnHold: true },
  { key: "MetaLeft", label: "Win", soloOnHold: true },
];

// 修飾キーの状態（off／once／lock）と、PCに押下中として送っている数を管理する
export function createModifiers(sendKey, onChange) {
  const states = new Map(MODIFIERS.map((m) => [m.key, "off"]));
  const counts = new Map(MODIFIERS.map((m) => [m.key, 0]));

  // 何か所から押されているかを数え、最初の押下と最後の解放だけを送る
  function press(key) {
    const n = counts.get(key);
    counts.set(key, n + 1);
    if (n === 0) sendKey(key, "down");
  }

  function release(key) {
    const n = counts.get(key);
    if (n === 0) return;
    counts.set(key, n - 1);
    if (n === 1) sendKey(key, "up");
  }

  function isDown(key) {
    return counts.get(key) > 0;
  }

  function getState(key) {
    return states.get(key);
  }

  // 解除 → 1回押し → 固定 → 解除
  function cycle(key) {
    const s = states.get(key);
    if (s === "off") {
      states.set(key, "once");
    } else if (s === "once") {
      states.set(key, "lock");
      press(key);
    } else {
      states.set(key, "off");
      release(key);
    }
    onChange();
  }

  // 1回押しを消費して解除に戻す。消費したキーを返す
  function takeOnce() {
    const taken = [];
    for (const [key, s] of states) {
      if (s === "once") {
        states.set(key, "off");
        taken.push(key);
      }
    }
    if (taken.length > 0) onChange();
    return taken;
  }

  // WinとAltの長押し：単独で押して離す
  function tapSolo(key) {
    const s = states.get(key);
    states.set(key, "off");
    if (s === "lock") release(key);
    onChange();
    press(key);
    release(key);
  }

  // 切断や画面の非表示のとき。解放はPC側が行うので、ここでは送らない
  function reset() {
    for (const m of MODIFIERS) {
      states.set(m.key, "off");
      counts.set(m.key, 0);
    }
    onChange();
  }

  return { press, release, isDown, getState, cycle, takeOnce, tapSolo, reset };
}