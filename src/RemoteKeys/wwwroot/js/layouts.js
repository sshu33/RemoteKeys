// File: src/RemoteKeys/wwwroot/js/layouts.js
function k(label, key, className = "") {
  return { label, key, className };
}

function letter(ch) {
  const upper = ch.toUpperCase();
  return { label: ch, upper, key: `Key${upper}`, className: "" };
}

// shift: true＝必ずShiftを押して送る、false＝必ずShiftを離して送る（仕様6.4）
function sym(label, key, shift, className = "") {
  return { label, key, shift, className };
}

function mod(label, key, className = "") {
  return { label, mod: key, className };
}

// 何も置かない場所（配置をそろえるための空き）
function gap() {
  return { spacer: true };
}

// テンキー。Shiftが押されていると移動キーとして動くため、Shiftを離して送る
function pad(label, key) {
  return sym(label, key, false);
}

// PCのNumLockの状態で中身が変わるキー。fn＝オフのとき、num＝オンのとき
function dual(fn, num) {
  return { fn, num };
}

function fkey(n) {
  return k(`F${n}`, `F${n}`, "small");
}

const letters = (s) => [...s].map(letter);
const digits = [..."1234567890"].map((d) => sym(d, `Digit${d}`, false));

const ABC_ROWS = [
  letters("qwertyuiop"),
  [...letters("asdfghjkl"), k("ー", "Minus")],
  [mod("Shift", "ShiftLeft", "w15 small"), ...letters("zxcvbnm"), k("⌫", "Backspace", "w15")],
  [
    k("あ/A", "HankakuZenkaku", "w15 small"),
    k("、", "Comma"),
    k("Space", "Space", "space small"),
    k("。", "Period"),
    k("Enter", "Enter", "w15 small"),
  ],
  [
    k("Esc", "Escape", "small"),
    k("←", "ArrowLeft"),
    k("↑", "ArrowUp"),
    k("↓", "ArrowDown"),
    k("→", "ArrowRight"),
  ],
];

const NUM_ROWS = [
  digits,
  [
    sym("!", "Digit1", true), sym("\"", "Digit2", true), sym("#", "Digit3", true),
    sym("$", "Digit4", true), sym("%", "Digit5", true), sym("&", "Digit6", true),
    sym("'", "Digit7", true), sym("(", "Digit8", true), sym(")", "Digit9", true),
    sym("=", "Minus", true),
  ],
  [
    sym("-", "Minus", false), sym("^", "Caret", false), sym("~", "Caret", true),
    sym("￥", "Yen", false), sym("|", "Yen", true), sym("@", "At", false),
    sym("`", "At", true), sym("[", "BracketOpen", false), sym("]", "BracketClose", false),
    sym(";", "Semicolon", false),
  ],
  [
    sym("+", "Semicolon", true), sym(":", "Colon", false), sym("*", "Colon", true),
    sym("{", "BracketOpen", true), sym("}", "BracketClose", true), sym("<", "Comma", true),
    sym(">", "Period", true), sym("/", "Slash", false), sym("?", "Slash", true),
    sym("\\", "Ro", false),
  ],
  [
    sym("_", "Ro", true),
    k("Esc", "Escape", "small"),
    k("Tab", "Tab", "small"),
    k("無変換", "Muhenkan", "small"),
    k("変換", "Henkan", "small"),
    k("⌫", "Backspace"),
    k("Enter", "Enter", "small"),
  ],
];

// RemoteMouseと同じ配置（7列）。Enterは縦2マス。5行目はEnterが使うマスを除いて並べる
const FN_ROWS = [
  [
    k("Esc", "Escape", "small"),
    k("Tab", "Tab", "small"),
    { numLockToggle: true, label: "NUM" },
    dual(fkey(1), k("⌫", "Backspace")),
    dual(fkey(2), pad("/", "NumpadDivide")),
    dual(fkey(3), pad("*", "NumpadMultiply")),
    pad("-", "NumpadSubtract"),
  ],
  [
    k("Insert", "Insert", "small"),
    k("Home", "Home", "small"),
    k("PgUp", "PageUp", "small"),
    dual(fkey(4), pad("7", "Numpad7")),
    dual(fkey(5), pad("8", "Numpad8")),
    dual(fkey(6), pad("9", "Numpad9")),
    pad("+", "NumpadAdd"),
  ],
  [
    k("Delete", "Delete", "small"),
    k("End", "End", "small"),
    k("PgDn", "PageDown", "small"),
    dual(fkey(7), pad("4", "Numpad4")),
    dual(fkey(8), pad("5", "Numpad5")),
    dual(fkey(9), pad("6", "Numpad6")),
    // JIS配列のテンキーには「=」がないため、Shift＋-で送る
    sym("=", "Minus", true),
  ],
  [
    gap(),
    k("↑", "ArrowUp"),
    gap(),
    dual(fkey(10), pad("1", "Numpad1")),
    dual(fkey(11), pad("2", "Numpad2")),
    dual(fkey(12), pad("3", "Numpad3")),
    { ...k("Enter", "Enter", "small"), rowSpan: 2 },
  ],
  [
    k("←", "ArrowLeft"),
    k("↓", "ArrowDown"),
    k("→", "ArrowRight"),
    // NumLockがオフのときにテンキーの0と.を送るとInsertとDeleteになるため、通常のキーで送る
    { ...dual(sym("0", "Digit0", false), pad("0", "Numpad0")), colSpan: 2 },
    dual(sym(".", "Period", false), pad(".", "NumpadDecimal")),
  ],
];

export const LAYOUTS = [
  { id: "abc", label: "ABC", rows: ABC_ROWS },
  { id: "num", label: "123", rows: NUM_ROWS },
  { id: "fn", label: "Fn", rows: FN_ROWS, columns: 7 },
];