var id = (navigator.language || '').toLowerCase().indexOf('id') === 0;
function t(en, ind) { return id ? ind : en; }
var text = {
  intro: t('Use the same numbers as in LayarKiri\'s settings. Fullscreen videos will fit beside the black strips.',
           'Isi angka yang sama dengan pengaturan LayarKiri. Video fullscreen akan pas di samping strip hitam.'),
  lLeft: t('Left (px)', 'Kiri (px)'), lRight: t('Right (px)', 'Kanan (px)'),
  lTop: t('Top (px)', 'Atas (px)'), lBottom: t('Bottom (px)', 'Bawah (px)'),
  lOn: t('Keep fullscreen inside the safe area', 'Jaga fullscreen di area aman')
};
Object.keys(text).forEach(function (k) { document.getElementById(k).textContent = text[k]; });

var DEF = { on: true, left: 0, right: 0, top: 0, bottom: 0 };
var keys = ['left', 'right', 'top', 'bottom'];
chrome.storage.sync.get(DEF, function (v) {
  keys.forEach(function (k) { document.getElementById(k).value = v[k]; });
  document.getElementById('on').checked = v.on;
});
var timer;
function save() {
  var v = { on: document.getElementById('on').checked };
  keys.forEach(function (k) { v[k] = Math.max(0, parseInt(document.getElementById(k).value, 10) || 0); });
  chrome.storage.sync.set(v, function () {
    var s = document.getElementById('saved');
    s.textContent = t('Saved', 'Tersimpan');
    clearTimeout(timer); timer = setTimeout(function () { s.textContent = ''; }, 1200);
  });
}
keys.concat(['on']).forEach(function (k) { document.getElementById(k).addEventListener('input', save); });
