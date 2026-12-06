// Light, dark or as the system. All colours follow `color-scheme` (src/index.css), so one attribute switches everything.
// A file of its own, because it runs before the first paint and the server allows no inline scripts.
window.applyTheme = function () {
  var saved = localStorage.getItem('theme')
  var dark = saved === 'dark' || (saved !== 'light' && matchMedia('(prefers-color-scheme: dark)').matches)
  if (saved === 'dark' || saved === 'light') document.documentElement.dataset.theme = saved
  else delete document.documentElement.dataset.theme
  // The colour of the header.
  document.querySelector('meta[name="theme-color"]').content = dark ? '#2a1628' : '#4a1d44'
}
applyTheme()
matchMedia('(prefers-color-scheme: dark)').addEventListener('change', applyTheme)
