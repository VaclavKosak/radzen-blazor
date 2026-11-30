// Measures WCAG contrast of an element's text color against its effective background.
window.reproContrast = (selector) => {
  const el = document.querySelector(selector);
  if (!el) return null;
  const rgb = c => (c.match(/[\d.]+/g) || []).map(Number);
  const lum = ([r, g, b]) => [r, g, b].map(v => { v /= 255; return v <= 0.03928 ? v / 12.92 : Math.pow((v + 0.055) / 1.055, 2.4); })
    .reduce((s, v, i) => s + v * [0.2126, 0.7152, 0.0722][i], 0);
  let bg = null;
  for (let e = el; e && !bg; e = e.parentElement) { const c = rgb(getComputedStyle(e).backgroundColor); if (c.length >= 3 && (c.length < 4 || c[3] > 0)) bg = c; }
  bg = bg || [255, 255, 255];
  const fg = rgb(getComputedStyle(el).color);
  const [a, b] = [lum(fg), lum(bg)];
  const ratio = (Math.max(a, b) + 0.05) / (Math.min(a, b) + 0.05);
  const hex = c => '#' + c.slice(0, 3).map(v => Math.round(v).toString(16).padStart(2, '0')).join('');
  return `${hex(fg)} on ${hex(bg)} = ${ratio.toFixed(2)}:1`;
};
// Returns the outer HTML of the first element matching the selector (to show rendered attributes).
window.reproOuterHtml = (selector) => document.querySelector(selector)?.outerHTML.replace(/ _bl_[^=]*=""/g, '') ?? '';
