import { wireChrome } from './chrome.js';

const toc = document.getElementById('toc');
const tocToggle = document.getElementById('toc-toggle');
const tocLinks = Array.from(document.querySelectorAll('#toc-list a'));
const mobileQuery = window.matchMedia('(max-width: 860px)');
const copiedMilliseconds = 1600;

function setTocOpen(open) {
  toc.classList.toggle('open', open);
  tocToggle.setAttribute('aria-expanded', String(open));
}

function wireToc() {
  tocToggle.addEventListener('click', () => setTocOpen(!toc.classList.contains('open')));
  tocLinks.forEach((link) => {
    link.addEventListener('click', () => {
      if (mobileQuery.matches) {
        setTocOpen(false);
      }
    });
  });

  document.addEventListener('keydown', (event) => {
    if (event.key === 'Escape' && toc.classList.contains('open')) {
      setTocOpen(false);
      tocToggle.focus();
    }
  });

  mobileQuery.addEventListener('change', () => setTocOpen(false));
}

function wireActiveSection() {
  const targets = tocLinks
    .map((link) => ({ link, element: document.getElementById(link.getAttribute('href').slice(1)) }))
    .filter((item) => item.element);

  const update = () => {
    const offset = mobileQuery.matches ? 130 : 90;
    let active = targets[0];
    for (const item of targets) {
      if (item.element.getBoundingClientRect().top - offset <= 0) {
        active = item;
      }
    }

    tocLinks.forEach((link) => {
      if (active && link === active.link) {
        link.setAttribute('aria-current', 'true');
      } else {
        link.removeAttribute('aria-current');
      }
    });
  };

  let pending = false;
  window.addEventListener('scroll', () => {
    if (pending) {
      return;
    }

    pending = true;
    window.requestAnimationFrame(() => {
      pending = false;
      update();
    });
  }, { passive: true });

  window.addEventListener('resize', update);
  update();
}

async function copyText(text) {
  if (navigator.clipboard && window.isSecureContext) {
    await navigator.clipboard.writeText(text);
    return;
  }

  const area = document.createElement('textarea');
  area.value = text;
  area.setAttribute('readonly', '');
  area.style.position = 'fixed';
  area.style.opacity = '0';
  document.body.appendChild(area);
  area.select();
  const succeeded = document.execCommand('copy');
  area.remove();
  if (!succeeded) {
    throw new Error('copy failed');
  }
}

function wireCopyButtons() {
  document.querySelectorAll('.code-block').forEach((block) => {
    const code = block.querySelector('code');
    const button = document.createElement('button');
    button.type = 'button';
    button.className = 'copy-button';
    button.setAttribute('aria-label', 'Copy code');
    button.title = 'Copy code';
    button.innerHTML = '<svg class="icon icon-copy"><use href="#i-copy"/></svg><svg class="icon icon-check"><use href="#i-check"/></svg>';
    let timer = 0;
    button.addEventListener('click', async () => {
      try {
        await copyText(code.textContent);
      } catch (error) {
        button.setAttribute('aria-label', 'Copy failed');
        return;
      }

      button.classList.add('copied');
      button.setAttribute('aria-label', 'Copied');
      window.clearTimeout(timer);
      timer = window.setTimeout(() => {
        button.classList.remove('copied');
        button.setAttribute('aria-label', 'Copy code');
      }, copiedMilliseconds);
    });

    block.appendChild(button);
  });
}

wireChrome();
wireToc();
wireActiveSection();
wireCopyButtons();
