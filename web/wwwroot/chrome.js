const starEndpoint = 'https://api.github.com/repos/yigitbozyaka/labelwright';
const starCacheKey = 'stars';
const starCacheMilliseconds = 5 * 60 * 1000;

const byId = (id) => document.getElementById(id);
const elements = {
  theme: byId('theme'),
  starCount: byId('star-count'),
  starNumber: byId('star-number'),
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

export function wireChrome() {
  elements.theme.addEventListener('click', toggleTheme);
  refreshThemeButton();
  window.matchMedia('(prefers-color-scheme: dark)').addEventListener('change', refreshThemeButton);
  wireStars();
}
