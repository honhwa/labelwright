import { dotnet } from './_framework/dotnet.js';
import { samples } from './samples.js';
import { wireChrome } from './chrome.js';

const debounceMilliseconds = 220;
const lineHeight = 20;
const stagePadding = 72;
const maximumFitZoom = 2;
const maxInputCharacters = 262144;
const zoomSteps = [0.1, 0.15, 0.25, 0.33, 0.5, 0.67, 0.75, 1, 1.5, 2, 3, 4, 6, 8];
const presets = {
  '4x6in': { width: 4, height: 6, unit: 'in' },
  '4x4in': { width: 4, height: 4, unit: 'in' },
  '100x150mm': { width: 100, height: 150, unit: 'mm' },
};

const byId = (id) => document.getElementById(id);
const elements = {
  body: document.body,
  workspace: byId('workspace'),
  editorPane: byId('pane-editor'),
  divider: byId('divider'),
  sample: byId('sample'),
  openFile: byId('open-file'),
  fileInput: byId('file-input'),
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
  rotate: byId('rotate'),
  rotateLabel: byId('rotate-label'),
  copyPng: byId('copy-png'),
  download: byId('download'),
  downloadMobile: byId('download-mobile'),
  downloadPdf: byId('download-pdf'),
  downloadPdfMobile: byId('download-pdf-mobile'),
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
  tabs: document.querySelectorAll('[role="tab"]'),
};

const state = {
  runtime: null,
  exports: null,
  dpmm: 8,
  unit: 'in',
  rotation: 0,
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
  }

  elements.editorMeta.textContent = count + (count === 1 ? ' line' : ' lines') + ', ' + elements.zpl.value.length + ' chars';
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

  if (elapsed !== null) {
    elements.factTime.textContent = elapsed + ' ms';
  } else if (!state.png) {
    elements.factTime.textContent = '-';
  }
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

function drawRotatedToCanvas(canvas, bitmap, rotation) {
  const quarterTurn = rotation === 90 || rotation === 270;
  const targetWidth = quarterTurn ? bitmap.height : bitmap.width;
  const targetHeight = quarterTurn ? bitmap.width : bitmap.height;
  canvas.width = targetWidth;
  canvas.height = targetHeight;
  const context = canvas.getContext('2d');
  context.save();
  if (rotation === 90) {
    context.translate(targetWidth, 0);
    context.rotate(Math.PI / 2);
  } else if (rotation === 180) {
    context.translate(targetWidth, targetHeight);
    context.rotate(Math.PI);
  } else if (rotation === 270) {
    context.translate(0, targetHeight);
    context.rotate(-Math.PI / 2);
  }

  context.drawImage(bitmap, 0, 0);
  context.restore();
  return { width: targetWidth, height: targetHeight };
}

async function getRotatedPngBlob(pngBytes, rotation) {
  const blob = new Blob([pngBytes], { type: 'image/png' });
  if (rotation === 0) {
    return blob;
  }

  const bitmap = await createImageBitmap(blob);
  try {
    const offscreen = document.createElement('canvas');
    drawRotatedToCanvas(offscreen, bitmap, rotation);
    return await new Promise((resolve, reject) => {
      offscreen.toBlob((result) => {
        if (result) {
          resolve(result);
        } else {
          reject(new Error('PNG encoding failed.'));
        }
      }, 'image/png');
    });
  } finally {
    bitmap.close();
  }
}

async function draw() {
  const png = state.exports.Demo.Interop.GetPng(state.labelIndex);
  if (!png || png.length === 0) {
    state.png = null;
    return false;
  }

  state.png = new Uint8Array(png);
  const bitmap = await createImageBitmap(new Blob([state.png], { type: 'image/png' }));
  try {
    state.natural = drawRotatedToCanvas(elements.canvas, bitmap, state.rotation);
  } finally {
    bitmap.close();
  }

  elements.canvas.classList.remove('is-blank');
  applyZoom();
  return true;
}

function setDownloadEnabled(enabled) {
  elements.copyPng.disabled = !enabled;
  elements.download.disabled = !enabled;
  elements.downloadMobile.disabled = !enabled;
  elements.downloadPdf.disabled = !enabled;
  elements.downloadPdfMobile.disabled = !enabled;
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
    showOverlay('empty', 'No label yet', 'Paste ZPL into the editor or drop a .zpl file. A label starts with ^XA and ends with ^XZ.');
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

function triggerBlobDownload(blob, filename) {
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = filename;
  document.body.append(link);
  link.click();
  link.remove();
  window.setTimeout(() => URL.revokeObjectURL(url), 1000);
}

async function downloadPng() {
  if (!state.png) {
    return;
  }

  try {
    const blob = await getRotatedPngBlob(state.png, state.rotation);
    triggerBlobDownload(blob, 'label-' + (state.labelIndex + 1) + '.png');
  } catch (error) {
    showToast('PNG download failed: ' + (error && error.message ? error.message : String(error)), true);
  }
}

async function copyPng() {
  if (!state.png) {
    return;
  }

  if (!navigator.clipboard || !window.ClipboardItem || !window.isSecureContext) {
    showToast('Clipboard image copy is not supported in this browser.', true);
    return;
  }

  try {
    const blob = await getRotatedPngBlob(state.png, state.rotation);
    await navigator.clipboard.write([new window.ClipboardItem({ 'image/png': blob })]);
    showToast('Label PNG copied to clipboard.', false);
  } catch (error) {
    showToast('Could not copy PNG: ' + (error && error.message ? error.message : String(error)), true);
  }
}

async function downloadPdf() {
  if (!state.exports) {
    return;
  }

  try {
    await flushRender();
    const pdfBytes = state.exports.Demo.Interop.GetPdf(state.rotation);
    if (!pdfBytes || pdfBytes.length === 0) {
      showToast('Nothing to export yet. Render a label first.', true);
      return;
    }

    const blob = new Blob([new Uint8Array(pdfBytes)], { type: 'application/pdf' });
    triggerBlobDownload(blob, 'labels.pdf');
  } catch (error) {
    showToast('PDF export failed: ' + (error && error.message ? error.message : String(error)), true);
  }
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
    const rawBytes = new Uint8Array(state.exports.Demo.Interop.GetPng(index));
    if (rawBytes.length === 0) {
      continue;
    }

    const blob = await getRotatedPngBlob(rawBytes, state.rotation);
    const bytes = new Uint8Array(await blob.arrayBuffer());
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

function rotatePreview() {
  state.rotation = (state.rotation + 90) % 360;
  elements.rotateLabel.textContent = state.rotation + '°';
  elements.rotate.setAttribute('aria-label', 'Rotate preview 90 degrees, current ' + state.rotation + ' degrees');
  if (state.png && state.exports) {
    draw().then(() => updateFacts(null));
  }
}

async function loadZplFile(file) {
  if (!file) {
    return;
  }

  try {
    let text = await file.text();
    let truncated = false;
    if (text.length > maxInputCharacters) {
      text = text.slice(0, maxInputCharacters);
      truncated = true;
    }

    elements.sample.value = '__custom__';
    elements.zpl.value = text;
    elements.zpl.scrollTop = 0;
    elements.zpl.scrollLeft = 0;
    state.labelIndex = 0;
    updateHighlight();
    updateGutter();
    syncScroll();
    await render();
    showToast(
      truncated
        ? 'Loaded ' + file.name + ' (truncated to ' + maxInputCharacters + ' characters).'
        : 'Loaded ' + file.name + '.',
      truncated,
    );
  } catch (error) {
    showToast('Could not read file: ' + (error && error.message ? error.message : String(error)), true);
  }
}

function wireFileDrop() {
  elements.openFile.addEventListener('click', () => elements.fileInput.click());
  elements.fileInput.addEventListener('change', () => {
    const file = elements.fileInput.files && elements.fileInput.files[0];
    elements.fileInput.value = '';
    loadZplFile(file);
  });

  let dragDepth = 0;
  window.addEventListener('dragover', (event) => {
    event.preventDefault();
  });

  window.addEventListener('drop', (event) => {
    if (!elements.editorPane.contains(event.target)) {
      event.preventDefault();
    }
  });

  elements.editorPane.addEventListener('dragenter', (event) => {
    if (event.dataTransfer && Array.from(event.dataTransfer.types).includes('Files')) {
      dragDepth += 1;
      elements.editorPane.classList.add('drag-over');
    }
  });

  elements.editorPane.addEventListener('dragover', (event) => {
    if (event.dataTransfer && Array.from(event.dataTransfer.types).includes('Files')) {
      event.preventDefault();
      event.dataTransfer.dropEffect = 'copy';
    }
  });

  elements.editorPane.addEventListener('dragleave', () => {
    dragDepth = Math.max(0, dragDepth - 1);
    if (dragDepth === 0) {
      elements.editorPane.classList.remove('drag-over');
    }
  });

  elements.editorPane.addEventListener('drop', (event) => {
    event.preventDefault();
    dragDepth = 0;
    elements.editorPane.classList.remove('drag-over');
    const file = event.dataTransfer && event.dataTransfer.files && event.dataTransfer.files[0];
    loadZplFile(file);
  });
}

function applyUrlParams() {
  const params = new URLSearchParams(window.location.search);
  const sampleId = params.get('sample');
  if (sampleId && samples.some((entry) => entry.id === sampleId)) {
    loadSample(sampleId);
  } else {
    loadSample(samples[0].id);
  }

  const dpmm = Number(params.get('dpmm'));
  if ([6, 8, 12, 24].includes(dpmm)) {
    state.dpmm = dpmm;
    setSegment(elements.density, dpmm);
  }

  const sizeParam = params.get('size');
  if (sizeParam && Object.prototype.hasOwnProperty.call(presets, sizeParam)) {
    const preset = presets[sizeParam];
    setSize(preset.width, preset.height, preset.unit);
  }

  if (window.location.hash.startsWith('#zpl=')) {
    try {
      let decoded = decodeURIComponent(window.location.hash.slice(5));
      if (decoded.length > maxInputCharacters) {
        decoded = decoded.slice(0, maxInputCharacters);
      }

      if (decoded.trim().length > 0) {
        elements.sample.value = '__custom__';
        elements.zpl.value = decoded;
        elements.zpl.scrollTop = 0;
        elements.zpl.scrollLeft = 0;
        updateHighlight();
        updateGutter();
        syncScroll();
      }
    } catch (error) {
      // Ignore malformed hash payloads and keep the loaded sample.
    }
  }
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

const customOption = document.createElement('option');
customOption.value = '__custom__';
customOption.textContent = 'Custom ZPL';
customOption.hidden = true;
customOption.disabled = true;
elements.sample.append(customOption);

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
elements.rotate.addEventListener('click', rotatePreview);
elements.copyPng.addEventListener('click', copyPng);
elements.download.addEventListener('click', downloadPng);
elements.downloadMobile.addEventListener('click', downloadPng);
elements.downloadPdf.addEventListener('click', downloadPdf);
elements.downloadPdfMobile.addEventListener('click', downloadPdf);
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
wireFileDrop();
wireChrome();
applyUrlParams();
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
  }

  await runtime.runMain();
  elements.body.dataset.state = 'ready';
  await render();
} catch (error) {
  showOverlay('error', 'The renderer could not start', (error && error.message ? error.message : String(error)) + ' Reload the page to try again. A current browser with WebAssembly support is required.');
}
