// File: src/RemoteKeys/wwwroot/js/settings.js
// 設定画面の設定（仕様8.9）。正本はPC側の settings.json。
// PCから届いた値をこのブラウザにも覚えておき、ページを開いてからつながるまでの間もその設定で表示する
const CACHE_KEY = "remotekeys.settings";
const VIBRATE_MS = 10;
const UNPAIR_CONFIRM_MS = 3000;

// 範囲はPC側の PhoneSettings と合わせる
const ACCENTS = ["mono", "sage", "terracotta", "amber", "indigo"];
const DEFAULTS = { sensitivity: 2.0, scrollSpeed: 1.0, vibrate: true, accent: "sage" };
const RANGES = { sensitivity: [1.0, 4.0], scrollSpeed: [0.5, 2.0] };

let current = normalize(loadCache());
applyAccent();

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
  };
}

function applyAccent() {
  document.documentElement.dataset.accent = current.accent;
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

// save(values)：PCに保存する。unpair()：このブラウザの登録を解除する
export function createSettingsPanel({ panelsEl, save, unpair }) {
  const el = div("panel settings");
  el.hidden = true;
  let connected = false;

  const sliders = [
    createSlider("マウスの感度", "sensitivity", (v) => v.toFixed(1)),
    createSlider("スクロールの速さ", "scrollSpeed", (v) => `${v.toFixed(1)}倍`),
  ];
  const accentRow = createAccentRow();
  const vibrateRow = createVibrateRow();
  const unpairRow = createUnpairRow();
  el.append(...sliders.map((s) => s.row), accentRow.row, vibrateRow.row, unpairRow);
  panelsEl.append(el);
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

  function createAccentRow() {
    const row = createRow("アクセント色");
    const box = div("swatches");
    const swatches = ACCENTS.map((id) => {
      const sw = div("swatch");
      sw.dataset.accent = id;
      sw.addEventListener("pointerdown", (e) => {
        e.preventDefault();
        if (!connected) return;
        vibrate();
        change({ accent: id });
        save(current);
      });
      box.append(sw);
      return sw;
    });
    row.append(box);
    const renderAccent = () => {
      for (const sw of swatches) sw.classList.toggle("selected", sw.dataset.accent === current.accent);
    };
    return { row, render: renderAccent };
  }

  function createVibrateRow() {
    const row = createRow("振動");
    const sw = div("switch");
    row.append(sw);
    row.addEventListener("pointerdown", (e) => {
      e.preventDefault();
      if (!connected) return;
      change({ vibrate: !current.vibrate });
      vibrate();
      save(current);
    });
    return { row, render: () => sw.classList.toggle("on", current.vibrate) };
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
    applyAccent();
    render();
  }

  function render() {
    for (const s of sliders) s.render();
    accentRow.render();
    vibrateRow.render();
    for (const row of [...sliders.map((s) => s.row), accentRow.row, vibrateRow.row]) {
      row.classList.toggle("disabled", !connected);
    }
  }

  function setConnected(on) {
    connected = on;
    render();
  }

  // PCから届いた設定（仕様6.3の settings）
  function applyFromPc(values) {
    current = normalize(values);
    localStorage.setItem(CACHE_KEY, JSON.stringify(current));
    applyAccent();
    render();
  }

  return { el, isOpen: () => !el.hidden, setConnected, applyFromPc };
}