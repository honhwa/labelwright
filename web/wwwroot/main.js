import { dotnet } from './_framework/dotnet.js';
import { samples } from './samples.js';

const debounceMilliseconds = 220;
const lineHeight = 20;
const stagePadding = 72;
const maximumFitZoom = 2;
const zoomSteps = [0.1, 0.15, 0.25, 0.33, 0.5, 0.67, 0.75, 1, 1.5, 2, 3, 4, 6, 8];
const starEndpoint = 'https://api.github.com/repos/yigitbozyaka/labelwright';
const starCacheKey = 'stars';
const starCacheMilliseconds = 5 * 60 * 1000;
const presets = {
  '4x6in': { width: 4, height: 6, unit: 'in' },
  '4x4in': { width: 4, height: 4, unit: 'in' },
  '100x150mm': { width: 100, height: 150, unit: 'mm' },
};

const byId = (id) => document.getElementById(id);
const elements = {
  body: document.body,
  theme: byId('theme'),
  workspace: byId('workspace'),
  divider: byId('divider'),
  sample: byId('sample'),
  zpl: byId('zpl'),
  highlight: byId('highlight'),
  gutter: byId('gutter'),
  gutterInner: byId('gutter-inner'),
  editorMeta: byId('editor-meta'),
  density: byId('density'),
  size: byId('size'),
  customSize: byId('custom-size'),
  width: byId('width'),
  height: byId('height'),
  unit: byId('unit'),
  download: byId('download'),
  downloadMobile: byId('download-mobile'),
  print: byId('print'),
  printMobile: byId('print-mobile'),
  toast: byId('toast'),
  stage: byId('stage'),
  canvas: byId('canvas'),
  overlayLoading: byId('overlay-loading'),
  overlayEmpty: byId('overlay-empty'),
  overlayError: byId('overlay-error'),
  progress: byId('progress'),
  progressBar: byId('progress-bar'),
  progressNote: byId('progress-note'),
  loadSample: byId('load-sample'),
  errorTitle: byId('error-title'),
  errorNote: byId('error-note'),
  pager: byId('pager'),
  position: byId('position'),
  prev: byId('prev'),
  next: byId('next'),
  zoomOut: byId('zoom-out'),
  zoomIn: byId('zoom-in'),
  zoomFit: byId('zoom-fit'),
  zoomActual: byId('zoom-actual'),
  zoomValue: byId('zoom-value'),
  factLabels: byId('fact-labels'),
  factDots: byId('fact-dots'),
  factPhysical: byId('fact-physical'),
  factTime: byId('fact-time'),
  warningToggle: byId('warning-toggle'),
  warningSummary: byId('warning-summary'),
  warningPanel: byId('warning-panel'),
  warnings: byId('warnings'),
  starCount: byId('star-count'),
  starNumber: byId('star-number'),
  tabs: document.querySelectorAll('[role="tab"]'),
};

const state = {
  runtime: null,
  exports: null,
  dpmm: 8,
  unit: 'in',
  labelCount: 0,
  labelIndex: 0,
  png: null,
  zoomMode: 'fit',
  zoom: 1,
  natural: { width: 0, height: 0 },
  timer: 0,
  generation: 0,
  lineCount: 0,
  allowTab: false,
  toastTimer: 0,
  printing: false,
};

function systemPrefersDark() {
  return window.matchMedia('(prefers-color-scheme: dark)').matches;
}

function currentTheme() {
  const attribute = document.documentElement.getAttribute('data-theme');
  if (attribute === 'light' || attribute === 'dark') {
    return attribute;
  }

  return systemPrefersDark() ? 'dark' : 'light';
}

function refreshThemeButton() {
  const next = currentTheme() === 'dark' ? 'light' : 'dark';
  elements.theme.setAttribute('aria-label', 'Switch to ' + next + ' theme');
}

function toggleTheme() {
  const next = currentTheme() === 'dark' ? 'light' : 'dark';
  document.documentElement.setAttribute('data-theme', next);
  try {
    window.localStorage.setItem('theme', next);
  } catch (error) {
    refreshThemeButton();
  }

  refreshThemeButton();
}

function escapeHtml(text) {
  return text.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
}

function updateHighlight() {
  const html = escapeHtml(elements.zpl.value).replace(/([\^~][A-Za-z0-9@]{1,2})/g, '<span class="token">$1</span>');
  elements.highlight.innerHTML = html + '\n';
}

function updateGutter() {
  const count = elements.zpl.value.split('\n').length;
  if (count !== state.lineCount) {
    state.lineCount = count;
    let text = '';
    for (let line = 1; line <= count; line++) {
      text += line + '\n';
    }

    elements.gutterInner.textContent = text;
    elements.editorMeta.textContent = count + (count === 1 ? ' line' : ' lines') + ', ' + elements.zpl.value.length + ' characters';
  } else {
    elements.editorMeta.textContent = count + (count === 1 ? ' line' : ' lines') + ', ' + elements.zpl.value.length + ' characters';
  }
}

function syncScroll() {
  elements.highlight.scrollTop = elements.zpl.scrollTop;
  elements.highlight.scrollLeft = elements.zpl.scrollLeft;
  elements.gutterInner.style.transform = 'translateY(' + -elements.zpl.scrollTop + 'px)';
}

function editorChanged() {
  updateHighlight();
  updateGutter();
  syncScroll();
  scheduleRender();
}

function handleTab(event) {
  if (event.key === 'Escape') {
    state.allowTab = true;
    return;
  }

  if (event.key !== 'Tab' || event.shiftKey || state.allowTab) {
    state.allowTab = false;
    return;
  }

  event.preventDefault();
  elements.zpl.setRangeText('  ', elements.zpl.selectionStart, elements.zpl.selectionEnd, 'end');
  editorChanged();
}

function setView(view) {
  elements.body.dataset.view = view;
  for (const tab of elements.tabs) {
    tab.setAttribute('aria-selected', tab.dataset.view === view ? 'true' : 'false');
  }

  if (view === 'preview') {
    window.requestAnimationFrame(applyZoom);
  }
}

function setSegment(group, value) {
  for (const button of group.querySelectorAll('button')) {
    button.setAttribute('aria-checked', button.dataset.value === String(value) ? 'true' : 'false');
  }
}

function wireSegment(group, onChange) {
  const buttons = Array.from(group.querySelectorAll('button'));
  group.addEventListener('click', (event) => {
    const button = event.target.closest('button');
    if (button) {
      setSegment(group, button.dataset.value);
      onChange(button.dataset.value);
    }
  });

  group.addEventListener('keydown', (event) => {
    if (!['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown'].includes(event.key)) {
      return;
    }

    event.preventDefault();
    const current = buttons.findIndex((button) => button.getAttribute('aria-checked') === 'true');
    const step = event.key === 'ArrowLeft' || event.key === 'ArrowUp' ? -1 : 1;
    const target = buttons[(current + step + buttons.length) % buttons.length];
    target.focus();
    target.click();
  });
}

function applySizeInputs() {
  const custom = elements.size.value === 'custom';
  elements.customSize.hidden = !custom;
}

function currentSize() {
  if (elements.size.value !== 'custom') {
    return presets[elements.size.value];
  }

  return { width: Number(elements.width.value) || 0, height: Number(elements.height.value) || 0, unit: state.unit };
}

function setSize(width, height, unit) {
  const match = Object.entries(presets).find(([, preset]) => preset.width === width && preset.height === height && preset.unit === unit);
  if (match) {
    elements.size.value = match[0];
  } else {
    elements.size.value = 'custom';
    elements.width.value = width;
    elements.height.value = height;
    state.unit = unit;
    setSegment(elements.unit, unit);
  }

  applySizeInputs();
}

function loadSample(id) {
  const sample = samples.find((entry) => entry.id === id) || samples[0];
  elements.sample.value = sample.id;
  elements.zpl.value = sample.zpl;
  elements.zpl.scrollTop = 0;
  elements.zpl.scrollLeft = 0;
  setSize(sample.width, sample.height, sample.unit);
  state.labelIndex = 0;
  updateHighlight();
  updateGutter();
  syncScroll();
}

function showOverlay(name, title, note) {
  elements.overlayLoading.hidden = name !== 'loading';
  elements.overlayEmpty.hidden = name !== 'empty';
  elements.overlayError.hidden = name !== 'error';
  if (name === 'error') {
    elements.errorTitle.textContent = title;
    elements.errorNote.textContent = note;
  }

  if (name === 'empty') {
    elements.overlayEmpty.querySelector('.overlay-title').textContent = title;
    elements.overlayEmpty.querySelector('.overlay-note').textContent = note;
  }
}

function updateFacts(elapsed) {
  elements.factLabels.textContent = String(state.labelCount);
  if (state.png) {
    const widthMm = state.natural.width / state.dpmm;
    const heightMm = state.natural.height / state.dpmm;
    elements.factDots.textContent = state.natural.width + ' x ' + state.natural.height + ' dots';
    elements.factPhysical.textContent = widthMm.toFixed(1) + ' x ' + heightMm.toFixed(1) + ' mm (' + (widthMm / 25.4).toFixed(2) + ' x ' + (heightMm / 25.4).toFixed(2) + ' in)';
  } else {
    elements.factDots.textContent = '-';
    elements.factPhysical.textContent = '-';
  }

  elements.factTime.textContent = elapsed === null ? '-' : elapsed + ' ms';
}

function showWarnings(text) {
  const lines = text.split('\n').filter((line) => line.length > 0);
  elements.warnings.replaceChildren();
  for (const line of lines) {
    const [kind, command, position, message] = line.split('\t');
    const item = document.createElement('li');
    const button = document.createElement('button');
    button.type = 'button';
    button.className = 'warning-item';
    button.dataset.position = position;
    button.dataset.length = String(command ? command.length : 1);
    const kindElement = document.createElement('span');
    kindElement.className = 'warning-kind';
    kindElement.textContent = kind;
    const where = document.createElement('span');
    where.className = 'warning-where';
    where.textContent = command ? command + ' at ' + position : 'whole input';
    const reason = document.createElement('span');
    reason.className = 'warning-message';
    reason.textContent = message;
    button.append(kindElement, where, reason);
    item.append(button);
    elements.warnings.append(item);
  }

  const count = lines.length;
  elements.warningSummary.textContent = count === 0 ? 'No warnings' : count + (count === 1 ? ' warning' : ' warnings');
  elements.warningToggle.classList.toggle('has-warnings', count > 0);
  elements.warningToggle.disabled = count === 0;
  if (count === 0) {
    setWarningPanel(false);
  }

  return lines;
}

function setWarningPanel(open) {
  elements.warningPanel.hidden = !open;
  elements.warningToggle.setAttribute('aria-expanded', open ? 'true' : 'false');
}

function selectWarning(button) {
  const position = Number(button.dataset.position) || 0;
  const length = Number(button.dataset.length) || 1;
  if (window.matchMedia('(max-width: 760px)').matches) {
    setView('editor');
  }

  const field = elements.zpl;
  field.focus();
  field.setSelectionRange(position, Math.min(field.value.length, position + length));
  const line = field.value.slice(0, position).split('\n').length - 1;
  field.scrollTop = Math.max(0, line * lineHeight - field.clientHeight / 2);
  syncScroll();
}

function effectiveFit() {
  const width = elements.stage.clientWidth - stagePadding;
  const height = elements.stage.clientHeight - stagePadding;
  if (state.natural.width === 0 || width <= 0 || height <= 0) {
    return 1;
  }

  return Math.min(width / state.natural.width, height / state.natural.height, maximumFitZoom);
}

function applyZoom() {
  if (!state.png) {
    return;
  }

  state.zoom = state.zoomMode === 'fit' ? effectiveFit() : state.zoomMode;
  const width = Math.max(1, Math.round(state.natural.width * state.zoom));
  const height = Math.max(1, Math.round(state.natural.height * state.zoom));
  elements.canvas.style.width = width + 'px';
  elements.canvas.style.height = height + 'px';
  elements.canvas.classList.toggle('pixelated', state.zoom > 1);
  elements.zoomValue.textContent = Math.round(state.zoom * 100) + '%';
  elements.zoomFit.setAttribute('aria-pressed', state.zoomMode === 'fit' ? 'true' : 'false');
}

function stepZoom(direction) {
  const current = state.zoom;
  let target = current;
  if (direction > 0) {
    target = zoomSteps.find((step) => step > current + 0.001) || zoomSteps[zoomSteps.length - 1];
  } else {
    target = [...zoomSteps].reverse().find((step) => step < current - 0.001) || zoomSteps[0];
  }

  state.zoomMode = target;
  applyZoom();
}

function updatePager() {
  elements.pager.hidden = state.labelCount < 2;
  elements.position.textContent = state.labelIndex + 1 + ' / ' + state.labelCount;
  elements.prev.disabled = state.labelIndex === 0;
  elements.next.disabled = state.labelIndex >= state.labelCount - 1;
}

async function draw() {
  const png = state.exports.Demo.Interop.GetPng(state.labelIndex);
  if (!png || png.length === 0) {
    state.png = null;
    return false;
  }

  state.png = new Uint8Array(png);
  const bitmap = await createImageBitmap(new Blob([state.png], { type: 'image/png' }));
  state.natural = { width: bitmap.width, height: bitmap.height };
  elements.canvas.width = bitmap.width;
  elements.canvas.height = bitmap.height;
  elements.canvas.getContext('2d').drawImage(bitmap, 0, 0);
  bitmap.close();
  elements.canvas.classList.remove('is-blank');
  applyZoom();
  return true;
}

function setDownloadEnabled(enabled) {
  elements.download.disabled = !enabled;
  elements.downloadMobile.disabled = !enabled;
  elements.print.disabled = !enabled;
  elements.printMobile.disabled = !enabled;
}

async function render() {
  if (!state.exports) {
    return;
  }

  const token = ++state.generation;
  const source = elements.zpl.value;
  if (source.trim().length === 0) {
    state.labelCount = 0;
    state.png = null;
    setDownloadEnabled(false);
    elements.canvas.classList.add('is-blank');
    showWarnings('');
    updatePager();
    updateFacts(null);
    showOverlay('empty', 'No label yet', 'Paste ZPL into the editor. A label starts with ^XA and ends with ^XZ.');
    elements.loadSample.hidden = false;
    return;
  }

  const size = currentSize();
  try {
    const started = performance.now();
    state.labelCount = state.exports.Demo.Interop.Render(source, state.dpmm, size.width, size.height, size.unit);
    const elapsed = Math.round(performance.now() - started);
    if (token !== state.generation) {
      return;
    }

    state.labelIndex = Math.min(state.labelIndex, Math.max(0, state.labelCount - 1));
    const lines = showWarnings(state.exports.Demo.Interop.GetWarnings());
    updatePager();
    const drawn = state.labelCount > 0 && (await draw());
    if (token !== state.generation) {
      return;
    }

    setDownloadEnabled(Boolean(drawn));
    updateFacts(elapsed);
    if (drawn) {
      showOverlay('none');
      return;
    }

    state.png = null;
    elements.canvas.classList.add('is-blank');
    const limit = lines.find((line) => line.startsWith('LimitedOutput'));
    if (limit) {
      showOverlay('error', 'Render limit reached', limit.split('\t')[3]);
    } else {
      showOverlay('empty', 'Nothing to draw', 'The ZPL produced no label. Check that it starts with ^XA and ends with ^XZ, and read the warnings below.');
      elements.loadSample.hidden = true;
    }
  } catch (error) {
    setDownloadEnabled(false);
    showOverlay('error', 'Rendering failed', error && error.message ? error.message : String(error));
  }
}

function scheduleRender() {
  window.clearTimeout(state.timer);
  state.timer = window.setTimeout(() => {
    state.timer = 0;
    render();
  }, debounceMilliseconds);
}

function download() {
  if (!state.png) {
    return;
  }

  const url = URL.createObjectURL(new Blob([state.png], { type: 'image/png' }));
  const link = document.createElement('a');
  link.href = url;
  link.download = 'label-' + (state.labelIndex + 1) + '.png';
  document.body.append(link);
  link.click();
  link.remove();
  window.setTimeout(() => URL.revokeObjectURL(url), 1000);
}

function showToast(message, isError) {
  window.clearTimeout(state.toastTimer);
  elements.toast.textContent = message;
  elements.toast.classList.toggle('error', Boolean(isError));
  elements.toast.hidden = false;
  state.toastTimer = window.setTimeout(() => {
    elements.toast.hidden = true;
  }, 4000);
}

async function flushRender() {
  if (state.timer) {
    window.clearTimeout(state.timer);
    state.timer = 0;
    await render();
  }
}

function decodeDimensions(bytes) {
  return createImageBitmap(new Blob([bytes], { type: 'image/png' })).then((bitmap) => {
    const size = { width: bitmap.width, height: bitmap.height };
    bitmap.close();
    return size;
  });
}

function formatMillimetres(value) {
  return String(Math.round(value * 100) / 100);
}

async function collectPages() {
  const pages = [];
  for (let index = 0; index < state.labelCount; index++) {
    const bytes = new Uint8Array(state.exports.Demo.Interop.GetPng(index));
    if (bytes.length === 0) {
      continue;
    }

    const size = await decodeDimensions(bytes);
    pages.push({
      bytes,
      widthMm: formatMillimetres(size.width / state.dpmm),
      heightMm: formatMillimetres(size.height / state.dpmm),
    });
  }

  return pages;
}

function buildPrintDocument(pages, urls) {
  const rules = pages.map((page, index) => '@page p' + index + '{size:' + page.widthMm + 'mm ' + page.heightMm + 'mm;margin:0}');
  const first = pages[0];
  const sheets = pages.map((page, index) => '<div class="sheet p' + index + '"><img alt="" src="' + urls[index] + '"></div>');
  const placement = pages.map((page, index) => '.p' + index + '{page:p' + index + ';width:' + page.widthMm + 'mm;height:' + page.heightMm + 'mm}');
  return '<!doctype html><html><head><meta charset="utf-8"><title>Labels</title><style>'
    + '@page{size:' + first.widthMm + 'mm ' + first.heightMm + 'mm;margin:0}'
    + rules.join('')
    + 'html,body{margin:0;padding:0;background:#fff}'
    + '.sheet{overflow:hidden;break-after:page;page-break-after:always}'
    + '.sheet:last-child{break-after:auto;page-break-after:auto}'
    + 'img{display:block;width:100%;height:100%;image-rendering:pixelated;image-rendering:crisp-edges}'
    + placement.join('')
    + '</style></head><body>' + sheets.join('') + '</body></html>';
}

function waitForImages(frameDocument) {
  return Promise.all(Array.from(frameDocument.images).map((image) => image.decode().catch(() => undefined)));
}

async function printLabels() {
  if (state.printing || !state.exports) {
    return;
  }

  state.printing = true;
  let frame = null;
  let urls = [];
  const cleanup = () => {
    if (frame) {
      frame.remove();
      frame = null;
    }

    for (const url of urls) {
      URL.revokeObjectURL(url);
    }

    urls = [];
    state.printing = false;
  };

  try {
    await flushRender();
    if (!state.png || state.labelCount === 0) {
      showToast('Nothing to print yet. Render a label first.', true);
      state.printing = false;
      return;
    }

    const pages = await collectPages();
    if (pages.length === 0) {
      showToast('Nothing to print yet. Render a label first.', true);
      state.printing = false;
      return;
    }

    urls = pages.map((page) => URL.createObjectURL(new Blob([page.bytes], { type: 'image/png' })));
    frame = document.createElement('iframe');
    frame.className = 'print-frame';
    frame.setAttribute('aria-hidden', 'true');
    frame.tabIndex = -1;
    const loaded = new Promise((resolve) => frame.addEventListener('load', resolve, { once: true }));
    frame.srcdoc = buildPrintDocument(pages, urls);
    document.body.append(frame);
    await loaded;
    await waitForImages(frame.contentDocument);
    frame.contentWindow.addEventListener('afterprint', () => window.setTimeout(cleanup, 0), { once: true });
    window.setTimeout(cleanup, 120000);
    frame.contentWindow.focus();
    frame.contentWindow.print();
  } catch (error) {
    cleanup();
    showToast('Printing failed: ' + (error && error.message ? error.message : String(error)), true);
  }
}

function handlePrintShortcut(event) {
  if ((event.ctrlKey || event.metaKey) && !event.altKey && !event.shiftKey && event.key.toLowerCase() === 'p' && state.png) {
    event.preventDefault();
    printLabels();
  }
}

function formatStars(count) {
  if (count < 1000) {
    return String(count);
  }

  const thousands = count / 1000;
  const text = thousands < 10 ? (Math.floor(thousands * 10) / 10).toFixed(1).replace(/\.0$/, '') : String(Math.floor(thousands));
  return text + 'k';
}

function showStars(count) {
  if (!Number.isFinite(count) || count < 0) {
    elements.starCount.hidden = true;
    return;
  }

  elements.starNumber.textContent = formatStars(count);
  elements.starCount.hidden = false;
  elements.starCount.parentElement.setAttribute('aria-label', 'Star on GitHub, ' + count + (count === 1 ? ' star' : ' stars'));
}

function readStarCache() {
  try {
    const cached = JSON.parse(window.localStorage.getItem(starCacheKey));
    if (cached && Number.isFinite(cached.count) && Number.isFinite(cached.time)) {
      return cached;
    }
  } catch (error) {
    return null;
  }

  return null;
}

function writeStarCache(count) {
  try {
    window.localStorage.setItem(starCacheKey, JSON.stringify({ count, time: Date.now() }));
  } catch (error) {
    return;
  }
}

async function refreshStars() {
  const cached = readStarCache();
  if (cached && Date.now() - cached.time < starCacheMilliseconds) {
    showStars(cached.count);
    return;
  }

  try {
    const response = await fetch(starEndpoint, { headers: { Accept: 'application/vnd.github+json' } });
    if (!response.ok) {
      showStars(NaN);
      return;
    }

    const data = await response.json();
    const count = Number(data.stargazers_count);
    if (Number.isFinite(count)) {
      writeStarCache(count);
    }

    showStars(count);
  } catch (error) {
    showStars(NaN);
  }
}

function wireStars() {
  refreshStars();
  document.addEventListener('visibilitychange', () => {
    if (document.visibilityState === 'visible') {
      refreshStars();
    }
  });

  window.setInterval(() => {
    if (document.visibilityState === 'visible') {
      refreshStars();
    }
  }, starCacheMilliseconds);
}

function wireDivider() {
  const minimum = 300;
  const setSplit = (pixels) => {
    const total = elements.workspace.clientWidth;
    const clamped = Math.max(minimum, Math.min(total - 420, pixels));
    elements.workspace.style.setProperty('--split', clamped + 'px');
    window.requestAnimationFrame(applyZoom);
  };

  elements.divider.addEventListener('pointerdown', (event) => {
    elements.divider.setPointerCapture(event.pointerId);
    elements.divider.classList.add('dragging');
    document.body.style.userSelect = 'none';
  });

  elements.divider.addEventListener('pointermove', (event) => {
    if (elements.divider.hasPointerCapture(event.pointerId)) {
      setSplit(event.clientX - elements.workspace.getBoundingClientRect().left);
    }
  });

  const finish = (event) => {
    if (elements.divider.hasPointerCapture(event.pointerId)) {
      elements.divider.releasePointerCapture(event.pointerId);
    }

    elements.divider.classList.remove('dragging');
    document.body.style.userSelect = '';
  };

  elements.divider.addEventListener('pointerup', finish);
  elements.divider.addEventListener('pointercancel', finish);
  elements.divider.addEventListener('keydown', (event) => {
    if (event.key !== 'ArrowLeft' && event.key !== 'ArrowRight') {
      return;
    }

    event.preventDefault();
    const current = elements.zpl.closest('.pane').getBoundingClientRect().width;
    setSplit(current + (event.key === 'ArrowLeft' ? -40 : 40));
  });
}

for (const sample of samples) {
  const option = document.createElement('option');
  option.value = sample.id;
  option.textContent = sample.name;
  elements.sample.append(option);
}

elements.theme.addEventListener('click', toggleTheme);
refreshThemeButton();
window.matchMedia('(prefers-color-scheme: dark)').addEventListener('change', refreshThemeButton);

elements.zpl.addEventListener('input', editorChanged);
elements.zpl.addEventListener('scroll', syncScroll);
elements.zpl.addEventListener('keydown', handleTab);
elements.zpl.addEventListener('blur', () => {
  state.allowTab = false;
});

elements.sample.addEventListener('change', () => {
  loadSample(elements.sample.value);
  scheduleRender();
});

elements.loadSample.addEventListener('click', () => {
  loadSample(samples[0].id);
  scheduleRender();
});

wireSegment(elements.density, (value) => {
  state.dpmm = Number(value);
  scheduleRender();
});

wireSegment(elements.unit, (value) => {
  state.unit = value;
  scheduleRender();
});

elements.size.addEventListener('change', () => {
  applySizeInputs();
  scheduleRender();
});

elements.width.addEventListener('input', scheduleRender);
elements.height.addEventListener('input', scheduleRender);
elements.download.addEventListener('click', download);
elements.downloadMobile.addEventListener('click', download);
elements.print.addEventListener('click', printLabels);
elements.printMobile.addEventListener('click', printLabels);
document.addEventListener('keydown', handlePrintShortcut);

elements.prev.addEventListener('click', () => {
  state.labelIndex = Math.max(0, state.labelIndex - 1);
  updatePager();
  draw().then(() => updateFacts(null));
});

elements.next.addEventListener('click', () => {
  state.labelIndex = Math.min(state.labelCount - 1, state.labelIndex + 1);
  updatePager();
  draw().then(() => updateFacts(null));
});

elements.zoomIn.addEventListener('click', () => stepZoom(1));
elements.zoomOut.addEventListener('click', () => stepZoom(-1));
elements.zoomFit.addEventListener('click', () => {
  state.zoomMode = 'fit';
  applyZoom();
});

elements.zoomActual.addEventListener('click', () => {
  state.zoomMode = 1;
  applyZoom();
});

elements.warningToggle.addEventListener('click', () => setWarningPanel(elements.warningPanel.hidden));
elements.warnings.addEventListener('click', (event) => {
  const button = event.target.closest('.warning-item');
  if (button) {
    selectWarning(button);
  }
});

for (const tab of elements.tabs) {
  tab.addEventListener('click', () => setView(tab.dataset.view));
}

new ResizeObserver(() => {
  if (state.zoomMode === 'fit') {
    applyZoom();
  }
}).observe(elements.stage);

wireDivider();
wireStars();
loadSample(samples[0].id);
showOverlay('loading');
setDownloadEnabled(false);
elements.progress.classList.add('indeterminate');

try {
  const runtime = await dotnet
    .withDiagnosticTracing(false)
    .withModuleConfig({
      onDownloadResourceProgress: (loaded, total) => {
        if (total > 0) {
          elements.progress.classList.remove('indeterminate');
          const percent = Math.min(100, Math.round((loaded / total) * 100));
          elements.progressBar.style.width = percent + '%';
          elements.progress.setAttribute('aria-valuenow', String(percent));
          elements.progressNote.textContent = 'Downloading the WebAssembly runtime, ' + percent + '%.';
        }
      },
    })
    .create();
  const config = runtime.getConfig();
  state.runtime = runtime;
  state.exports = await runtime.getAssemblyExports(config.mainAssemblyName);
  const product = state.exports.Demo.Interop.ProductName();
  if (product) {
    for (const node of document.querySelectorAll('[data-product]')) {
      node.textContent = product;
    }

    document.title = product + ' ZPL label renderer';
  }

  await runtime.runMain();
  elements.body.dataset.state = 'ready';
  await render();
} catch (error) {
  showOverlay('error', 'The renderer could not start', (error && error.message ? error.message : String(error)) + ' Reload the page to try again. A current browser with WebAssembly support is required.');
}
