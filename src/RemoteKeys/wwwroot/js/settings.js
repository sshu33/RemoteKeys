// File: src/RemoteKeys/wwwroot/js/settings.js
// 設定画面と見た目の画面の設定（仕様8.9）。正本はPC側の settings.json。
// PCから届いた値をこのブラウザにも覚えておき、ページを開いてからつながるまでの間もその設定で表示する
const CACHE_KEY = "remotekeys.settings";
const VIBRATE_MS = 10;
const UNPAIR_CONFIRM_MS = 3000;

// パネルのID（keyboard.js の showPanel に渡す）
export const SETTINGS = "settings";
export const APPEARANCE = "appearance";

// 範囲はPC側の PhoneSettings と合わせる。並びは見た目の画面の並び（2行×5個）
const ACCENTS = [
  "mono", "sage", "terracotta", "amber", "indigo",
  "rose", "slate", "olive", "teal", "mauve",
];
const DEFAULTS = { sensitivity: 2.0, scrollSpeed: 1.0, vibrate: true, accent: "sage", dark: true };
const RANGES = { sensitivity: [1.0, 4.0], scrollSpeed: [0.5, 2.0] };

let current = normalize(loadCache());
applyLook();

function loadCache() {
  try {
    return JSON.parse(localStorage.getItem(CACHE_KEY)) ?? {};
  } catch {
    return {};
  }
}

// 範囲内に収め、0.1刻みにする
function clampValue(value, [min, max], fallback) {
  const n = Number(value);
  if (value === null || !Number.isFinite(n)) return fallback;
  return Math.round(Math.min(max, Math.max(min, n)) * 10) / 10;
}

function normalize(v) {
  const values = v && typeof v === "object" ? v : {};
  return {
    sensitivity: clampValue(values.sensitivity, RANGES.sensitivity, DEFAULTS.sensitivity),
    scrollSpeed: clampValue(values.scrollSpeed, RANGES.scrollSpeed, DEFAULTS.scrollSpeed),
    vibrate: typeof values.vibrate === "boolean" ? values.vibrate : DEFAULTS.vibrate,
    accent: ACCENTS.includes(values.accent) ? values.accent : DEFAULTS.accent,
    dark: typeof values.dark === "boolean" ? values.dark : DEFAULTS.dark,
  };
}

// アクセント色とダークモードを画面全体に反映する（style.css の data-accent と data-theme）
function applyLook() {
  const root = document.documentElement;
  root.dataset.accent = current.accent;
  root.dataset.theme = current.dark ? "dark" : "light";
}

function div(className, text = "") {
  const el = document.createElement("div");
  el.className = className;
  el.textContent = text;
  return el;
}

export function getSetting(name) {
  return current[name];
}

// 振動がオフのときは鳴らさない（キー、マウスボタン、ツールバーなど、すべての振動）
export function vibrate() {
  if (current.vibrate && navigator.vibrate) navigator.vibrate(VIBRATE_MS);
}

// save(values)：PCに保存する。unpair()：このブラウザの登録を解除する。openAppearance()：見た目の画面を開く
export function createSettingsPanel({ panelsEl, save, unpair, openAppearance }) {
  const settingsEl = div("panel settings");
  const lookEl = div("panel appearance");
  settingsEl.hidden = true;
  lookEl.hidden = true;
  let connected = false;

  const sliders = [
    createSlider("マウスの感度", "sensitivity", (v) => v.toFixed(1)),
    createSlider("スクロールの速さ", "scrollSpeed", (v) => `${v.toFixed(1)}倍`),
  ];
  const lookRow = createLookRow();
  const vibrateRow = createSwitchRow("振動", "vibrate");
  const unpairRow = createUnpairRow();
  settingsEl.append(...sliders.map((s) => s.row), lookRow.row, vibrateRow.row, unpairRow);

  const darkRow = createSwitchRow("ダークモード", "dark");
  const swatchGrid = createSwatchGrid();
  lookEl.append(darkRow.row, swatchGrid.box);
  panelsEl.append(settingsEl, lookEl);

  // 未接続のときに操作できないもの（登録の解除以外のすべて）
  const lockable = [...sliders.map((s) => s.row), lookRow.row, vibrateRow.row, darkRow.row, swatchGrid.box];
  render();

  function createRow(label) {
    const row = div("setting-row");
    row.append(div("setting-label", label));
    return row;
  }

  // 動かしている間はすぐに反映し、指を離したときにPCへ保存する（保存の回数を減らすため）
  function createSlider(label, name, format) {
    const row = createRow(label);
    const track = div("slider");
    const fill = div("slider-fill");
    const thumb = div("slider-thumb");
    const value = div("setting-value");
    track.append(fill, thumb);
    row.append(track, value);
    const [min, max] = RANGES[name];
    let pointerId = null;

    const update = (e) => {
      const rect = track.getBoundingClientRect();
      const ratio = Math.min(1, Math.max(0, (e.clientX - rect.left) / rect.width));
      change({ [name]: min + ratio * (max - min) });
    };
    track.addEventListener("pointerdown", (e) => {
      e.preventDefault();
      if (!connected || pointerId !== null) return;
      pointerId = e.pointerId;
      track.setPointerCapture(e.pointerId);
      update(e);
    });
    track.addEventListener("pointermove", (e) => {
      if (e.pointerId === pointerId) update(e);
    });
    const end = (e) => {
      if (e.pointerId !== pointerId) return;
      pointerId = null;
      if (connected) save(current);
    };
    track.addEventListener("pointerup", end);
    track.addEventListener("pointercancel", end);

    const renderSlider = () => {
      const percent = ((current[name] - min) / (max - min)) * 100;
      fill.style.width = `${percent}%`;
      thumb.style.left = `${percent}%`;
      value.textContent = format(current[name]);
    };
    return { row, render: renderSlider };
  }

  // 押すと外観の画面を開く。未接続のときは開けない（中の項目を変えられないため）
  function createLookRow() {
    const row = createRow("外観");
    row.append(div("chevron", "›"));
    row.addEventListener("pointerdown", (e) => {
      e.preventDefault();
      if (!connected) return;
      vibrate();
      openAppearance();
    });
    // 今の色とダーク／ライトは画面の色でわかるので、行には表示しない
    return { row, render: () => {} };
  }

  // オン／オフの行（振動、ダークモード）。行のどこを押しても切り替わる
  function createSwitchRow(label, name) {
    const row = createRow(label);
    const sw = div("switch");
    row.append(sw);
    row.addEventListener("pointerdown", (e) => {
      e.preventDefault();
      if (!connected) return;
      change({ [name]: !current[name] });
      // 振動をオンにしたときは、切り替えた後なので鳴る
      vibrate();
      save(current);
    });
    return { row, render: () => sw.classList.toggle("on", current[name]) };
  }

  // 色の一覧。選ぶとすぐに変わり、PCに保存する
  function createSwatchGrid() {
    const box = div("swatch-grid");
    const swatches = ACCENTS.map((id) => {
      const cell = div("swatch-cell");
      const sw = div("swatch");
      sw.dataset.accent = id;
      cell.append(sw);
      cell.addEventListener("pointerdown", (e) => {
        e.preventDefault();
        if (!connected) return;
        vibrate();
        change({ accent: id });
        save(current);
      });
      box.append(cell);
      return sw;
    });
    const renderSwatches = () => {
      for (const sw of swatches) sw.classList.toggle("selected", sw.dataset.accent === current.accent);
    };
    return { box, render: renderSwatches };
  }

  // 誤って押したときのため、3秒以内にもう一度押したときだけ解除する。未接続のときも使える
  function createUnpairRow() {
    const row = div("setting-row unpair", "このブラウザの登録を解除");
    let timer = 0;
    const disarm = () => {
      clearTimeout(timer);
      timer = 0;
      row.classList.remove("armed");
      row.textContent = "このブラウザの登録を解除";
    };
    row.addEventListener("pointerdown", (e) => {
      e.preventDefault();
      vibrate();
      if (!timer) {
        row.classList.add("armed");
        row.textContent = "もう一度押すと解除";
        timer = setTimeout(disarm, UNPAIR_CONFIRM_MS);
        return;
      }
      disarm();
      unpair();
    });
    return row;
  }

  // 画面の操作で変えたとき。保存はPCから値が届いたときに覚える
  function change(partial) {
    current = normalize({ ...current, ...partial });
    applyLook();
    render();
  }

  function render() {
    for (const s of sliders) s.render();
    lookRow.render();
    vibrateRow.render();
    darkRow.render();
    swatchGrid.render();
    for (const el of lockable) el.classList.toggle("disabled", !connected);
  }

  // view は SETTINGS、APPEARANCE、または null（どちらも閉じる）
  function setView(view) {
    settingsEl.hidden = view !== SETTINGS;
    lookEl.hidden = view !== APPEARANCE;
  }

  function getView() {
    if (!settingsEl.hidden) return SETTINGS;
    if (!lookEl.hidden) return APPEARANCE;
    return null;
  }

  function setConnected(on) {
    connected = on;
    render();
  }

  // PCから届いた設定（仕様6.3の settings）
  function applyFromPc(values) {
    current = normalize(values);
    localStorage.setItem(CACHE_KEY, JSON.stringify(current));
    applyLook();
    render();
  }

  return { setView, getView, setConnected, applyFromPc };
}