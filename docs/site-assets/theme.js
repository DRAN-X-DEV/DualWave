const button = document.querySelector('#theme');
const preference = matchMedia('(prefers-color-scheme: dark)');
let chosen;
try { chosen = localStorage.getItem('dualwave-theme'); } catch { /* Storage is optional. */ }

function refreshTheme() {
  const theme = chosen === 'light' || chosen === 'dark' ? chosen : preference.matches ? 'dark' : 'light';
  document.documentElement.dataset.theme = theme;
  button.textContent = theme === 'dark' ? 'Light' : 'Dark';
  button.setAttribute('aria-label', `Switch to ${button.textContent.toLowerCase()} theme`);
}

button.addEventListener('click', () => {
  chosen = document.documentElement.dataset.theme === 'dark' ? 'light' : 'dark';
  try { localStorage.setItem('dualwave-theme', chosen); } catch { /* Storage is optional. */ }
  refreshTheme();
});
preference.addEventListener('change', refreshTheme);
refreshTheme();
button.hidden = false;
