/* Deterministic crop and UI-state composition. Does not redraw the supplied artwork. */
const fs = require('fs');
const path = require('path');
const sharp = require('C:/Users/hecai65647/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/sharp');

const source = 'C:/Users/HECAI6~1/AppData/Local/Temp/codex-clipboard-ba5dd8f3-20f0-424e-94a9-7dc195746cc4.png';
const out = __dirname;
const items = [
  { id: 'vision', name: '视觉', sourcePosition: '上排左', left: 113, top: 118 },
  { id: 'hearing', name: '听觉', sourcePosition: '上排中', left: 640, top: 129 },
  { id: 'smell', name: '嗅觉', sourcePosition: '上排右', left: 1138, top: 139 },
  { id: 'touch', name: '触觉', sourcePosition: '下排右 · 双手', left: 636, top: 645 },
  { id: 'spirit', name: '精神', sourcePosition: '下排左 · 几何', left: 109, top: 634 },
];
const states = [
  { id: 'off', name: '关闭', detail: '灰线＋斜杠' },
  { id: 'on', name: '开启', detail: '选中外环＋勾' },
  { id: 'pressed', name: '按下', detail: '缩入＋高亮' },
  { id: 'focused', name: '焦点', detail: '虚线焦点环' },
  { id: 'locked', name: '未解锁', detail: '灰线＋锁角标' },
  { id: 'unavailable', name: '暂不可用', detail: '禁止角标' },
];
const gold = '#ffe79a';
const gray = '#a5adb9';
const svg = (body, width = 512, height = 512) => Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" width="${width}" height="${height}" viewBox="0 0 ${width} ${height}">${body}</svg>`);
const badge = (body, stroke = gold, shape = 'circle') =>
  (shape === 'square'
    ? `<rect x="367" y="367" width="106" height="106" rx="22" fill="#0b1018" stroke="${stroke}" stroke-width="7"/>`
    : `<circle cx="420" cy="420" r="54" fill="#0b1018" stroke="${stroke}" stroke-width="7"/>`) + body;
function overlay(state) {
  if (state === 'on') return `<circle cx="256" cy="256" r="237" fill="none" stroke="${gold}" stroke-width="8"/>` + badge(`<path d="M 392 420 L 411 439 L 449 398" fill="none" stroke="${gold}" stroke-width="12" stroke-linecap="round" stroke-linejoin="round"/>`);
  if (state === 'off') return badge(`<path d="M 397 397 L 443 443" stroke="${gray}" stroke-width="12" stroke-linecap="round"/>`, gray, 'square');
  if (state === 'pressed') return `<circle cx="256" cy="256" r="229" fill="none" stroke="#fff6cc" stroke-width="15"/><circle cx="256" cy="256" r="242" fill="none" stroke="${gold}" stroke-opacity=".65" stroke-width="3"/>` + badge(`<path d="M 397 409 L 420 434 L 443 409" fill="none" stroke="#fff6cc" stroke-width="11" stroke-linecap="round" stroke-linejoin="round"/>`);
  if (state === 'focused') return `<circle cx="256" cy="256" r="242" fill="none" stroke="#f6f7fc" stroke-width="8" stroke-dasharray="14 13"/>`;
  if (state === 'locked') return badge(`<path d="M 401 413 V 399 C 401 373 439 373 439 399 V 413" fill="none" stroke="${gray}" stroke-width="9" stroke-linecap="round"/><rect x="393" y="410" width="54" height="42" rx="6" fill="${gray}"/><circle cx="420" cy="427" r="6" fill="#0b1018"/><path d="M 420 428 V 439" stroke="#0b1018" stroke-width="6"/>`, gray);
  if (state === 'unavailable') return badge(`<circle cx="420" cy="420" r="30" fill="none" stroke="#f4af9d" stroke-width="9"/><path d="M 391 420 H 449" stroke="#f4af9d" stroke-width="9"/>`, '#f4af9d');
  throw new Error(state);
}

async function main() {
  for (const dir of ['originals', 'icons', 'states']) fs.mkdirSync(path.join(out, dir), { recursive: true });
  fs.copyFileSync(source, path.join(out, 'source-icons.png'));
  const sourceMetadata = await sharp(source).metadata();
  const manifestItems = [];
  for (const item of items) {
    const rect = { left: item.left, top: item.top, width: 401, height: 401 };
    const crop = await sharp(source).extract(rect).png().toBuffer();
    await sharp(crop).flatten({ background: '#000000' }).png().toFile(path.join(out, 'originals', `${item.id}-black.png`));
    await sharp(crop).png().toFile(path.join(out, 'originals', `${item.id}-transparent.png`));
    const artwork = await sharp(crop).resize(460, 460, { kernel: 'lanczos3' }).png().toBuffer();
    await sharp({ create: { width: 512, height: 512, channels: 4, background: '#00000000' } })
      .composite([{ input: artwork, left: 26, top: 26 }]).png().toFile(path.join(out, 'icons', `${item.id}.png`));
    const raw = await sharp(artwork).ensureAlpha().raw().toBuffer();
    for (const state of states) {
      let stateArtwork = artwork;
      let size = 460;
      if (['off', 'locked', 'unavailable'].includes(state.id)) {
        const adjusted = Buffer.from(raw);
        for (let p = 0; p < adjusted.length; p += 4) {
          adjusted[p] = 165; adjusted[p + 1] = 173; adjusted[p + 2] = 185;
          adjusted[p + 3] = Math.round(adjusted[p + 3] * (state.id === 'off' ? .72 : .56));
        }
        stateArtwork = await sharp(adjusted, { raw: { width: 460, height: 460, channels: 4 } }).png().toBuffer();
      }
      if (state.id === 'pressed') {
        size = 420;
        stateArtwork = await sharp(artwork).modulate({ brightness: 1.09 }).resize(size, size, { kernel: 'lanczos3' }).png().toBuffer();
      }
      await sharp({ create: { width: 512, height: 512, channels: 4, background: '#00000000' } })
        .composite([{ input: stateArtwork, left: (512 - size) / 2, top: (512 - size) / 2 }, { input: svg(overlay(state.id)), left: 0, top: 0 }])
        .png().toFile(path.join(out, 'states', `${item.id}_${state.id}.png`));
    }
    manifestItems.push({
      id: item.id, label: item.name, mapping: item.sourcePosition, sourceCrop: rect,
      originals: { black: `originals/${item.id}-black.png`, transparent: `originals/${item.id}-transparent.png` },
      normalized: `icons/${item.id}.png`, normalizedSize: [512, 512], artworkSize: [460, 460], artworkOffset: [26, 26],
      states: Object.fromEntries(states.map(s => [s.id, `states/${item.id}_${s.id}.png`]))
    });
  }
  const W = 1830, H = 1610;
  const colW = 260, startX = 228, startY = 249, rowH = 230;
  let board = `<rect width="${W}" height="${H}" fill="#0b1018"/>
  <rect x="0" y="0" width="${W}" height="7" fill="${gold}"/>
  <g font-family="Microsoft YaHei, Noto Sans CJK SC, sans-serif">
  <text x="54" y="65" fill="#8590a3" font-size="21" letter-spacing="3">涌现 · 双端 HUD / 五感图标规范</text>
  <text x="54" y="119" fill="#f0f3f9" font-size="40" font-weight="700">五感 · 六种界面状态</text>
  <text x="54" y="158" fill="#aeb7c7" font-size="23">保留原图线条与透明边缘；开关与可用性用外围形状、角标同时提示。</text>`;
  for (let c = 0; c < states.length; c++) {
    const x = startX + c * colW;
    board += `<text x="${x + colW / 2}" y="211" text-anchor="middle" fill="#f0f3f9" font-size="27" font-weight="700">${states[c].name}</text><text x="${x + colW / 2}" y="242" text-anchor="middle" fill="#a0aabc" font-size="19">${states[c].detail}</text>`;
  }
  for (let r = 0; r < items.length; r++) {
    const y = startY + r * rowH;
    board += `<text x="59" y="${y + 108}" fill="#f0f3f9" font-size="30" font-weight="700">${items[r].name}</text><text x="59" y="${y + 143}" fill="#8590a3" font-size="18">${items[r].id.toUpperCase()}</text>`;
    for (let c = 0; c < states.length; c++) {
      const x = startX + c * colW;
      board += `<rect x="${x + 8}" y="${y + 20}" width="244" height="196" rx="18" fill="${r % 2 ? '#111824' : '#0f1621'}" stroke="#232d3d"/>`;
    }
  }
  board += `<path d="M 54 1420 H 1776" stroke="#303d52"/><text x="54" y="1467" fill="#f0f3f9" font-size="24" font-weight="700">交互语义</text>
  <text x="54" y="1507" fill="#aeb7c7" font-size="22">关闭 / 开启是持久开关；按下是即时反馈；焦点覆盖实际开关状态，不会改变开关。</text>
  <text x="54" y="1543" fill="#aeb7c7" font-size="22">未解锁与暂不可用均不响应切换，需展示原因；此资产仅定义 UI，不添加消耗、能量或冷却机制。</text>
  <text x="54" y="1581" fill="#738099" font-size="18">源图映射已确认：上左视觉 / 上中听觉 / 上右嗅觉 / 下右双手触觉 / 下左几何精神。导出 PNG 为 512 × 512。</text></g>`;
  const composite = [];
  for (let r = 0; r < items.length; r++) for (let c = 0; c < states.length; c++) {
    const buf = await sharp(path.join(out, 'states', `${items[r].id}_${states[c].id}.png`)).resize(180, 180).png().toBuffer();
    composite.push({ input: buf, left: startX + c * colW + 40, top: startY + r * rowH + 28 });
  }
  await sharp(svg(board, W, H)).composite(composite).png().toFile(path.join(out, 'icon-states.png'));
  const manifest = {
    version: '1.0.0', createdAt: '2026-10-06', source: { file: source, localCopy: 'source-icons.png', width: sourceMetadata.width, height: sourceMetadata.height, hasAlpha: sourceMetadata.hasAlpha },
    process: {
      crop: 'Each circle has the same 363 × 363 visible bounds. A symmetric 19 px margin gives a 401 × 401 source crop. No redrawing, rotation, or generative fill.',
      alpha: 'Source is already transparent: pure background pixels are RGBA(0,0,0,0). Keep original alpha and RGB unchanged in transparent source crops. Black originals flatten the same crops onto #000. Normalized icons use Lanczos3 resampling only; no black-color keying or edge thresholding.',
      normalization: '401 × 401 crops -> 460 × 460 artwork centered at offset (26,26) on 512 × 512 transparent canvas. All circles have equal diameter and center.',
      stateGraphics: 'Deterministic SVG outer rings and badges over the source artwork; non-color cues separate all states. Grayscale tint uses original alpha. No gameplay resources or timers added.'
    },
    mappingConfirmedByUser: true, slotOrder: items.map(i => i.id), items: manifestItems,
    uiStates: states.map(s => ({ ...s, persistent: ['off', 'on'].includes(s.id), role: s.id === 'focused' ? 'Transient focus overlay; does not imply enabled' : s.id === 'pressed' ? 'Transient press feedback' : ['locked', 'unavailable'].includes(s.id) ? 'Non-interactable condition' : 'Sense toggle' })),
    focusComposition: 'focused PNG is an illustrative enabled-color focus example. Runtime should render the dashed ring over the currently active off/on visual; keyboard focus never changes toggle value.',
    preview: 'icon-states.png', generator: 'generate-assets.cjs'
  };
  fs.writeFileSync(path.join(out, 'manifest.json'), JSON.stringify(manifest, null, 2));
  console.log(JSON.stringify({ status: 'ok', output: out, sourceCrops: 10, normalizedIcons: 5, stateIcons: 30, preview: 'icon-states.png' }, null, 2));
}
main().catch(err => { console.error(err); process.exit(1); });
