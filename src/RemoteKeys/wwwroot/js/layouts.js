// File: src/RemoteKeys/wwwroot/js/layouts.js
function k(label, key, className = "") {
  return { label, key, className };
}

// ステップ1の検証用の仮の配置
export const STEP1_LAYOUT = [
  [k("a", "KeyA"), k("i", "KeyI"), k("u", "KeyU"), k("e", "KeyE"), k("o", "KeyO")],
  [k("k", "KeyK"), k("s", "KeyS"), k("t", "KeyT"), k("n", "KeyN"), k("h", "KeyH")],
  [k("m", "KeyM"), k("y", "KeyY"), k("r", "KeyR"), k("w", "KeyW"), k("ー", "Minus")],
  [k("半/全", "HankakuZenkaku", "small"), k("⌫", "Backspace")],
  [k("Space", "Space", "wide small"), k("Enter", "Enter", "small")],
];