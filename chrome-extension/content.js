// LayarKiri for Chrome: when a page goes fullscreen (YouTube, other video players), draw a black border on the
// fullscreen element as wide as LayarKiri's strips. The border shrinks the element's content box, so the video
// fits in the safe part of the screen instead of running under the damaged lines.
(function () {
  var DEF = { on: true, left: 0, right: 0, top: 0, bottom: 0 };
  var cfg = DEF;
  var style = document.createElement('style');
  style.id = 'layarkiri-fullscreen';

  function css() {
    if (!cfg.on) return '';
    // LayarKiri's sizes are screen pixels; CSS pixels are larger on scaled displays.
    var r = window.devicePixelRatio || 1;
    var w = [cfg.top, cfg.right, cfg.bottom, cfg.left].map(function (v) { return Math.max(0, Number(v) || 0) / r; });
    if (!w.some(function (v) { return v > 0; })) return '';
    var widths = w.map(function (v) { return v + 'px'; }).join(' ');
    return ':not(:root):fullscreen { border-style: solid !important; border-color: #000 !important; border-width: ' + widths + ' !important; }';
  }

  function apply() {
    style.textContent = css();
    var root = document.documentElement;
    if (root && !style.isConnected) root.appendChild(style);
  }

  function nudge() {
    // Players such as YouTube measure their size on resize; tell them the box changed.
    setTimeout(function () { window.dispatchEvent(new Event('resize')); }, 60);
    setTimeout(function () { window.dispatchEvent(new Event('resize')); }, 400);
  }

  chrome.storage.sync.get(DEF, function (v) { cfg = v; apply(); });
  chrome.storage.onChanged.addListener(function () {
    chrome.storage.sync.get(DEF, function (v) { cfg = v; apply(); if (document.fullscreenElement) nudge(); });
  });
  document.addEventListener('fullscreenchange', function () { apply(); nudge(); }, true);
  document.addEventListener('DOMContentLoaded', apply);
})();
