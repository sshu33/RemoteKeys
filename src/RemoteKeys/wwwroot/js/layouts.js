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

// Fn はステップ3で追加する
export const LAYOUTS = [
  { id: "abc", label: "ABC", rows: ABC_ROWS },
  { id: "num", label: "123", rows: NUM_ROWS },
];