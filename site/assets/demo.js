// The hero demo. Every picture of the menu here was drawn by RadialBar itself over this desktop:
// one picture for each thing the pointer can be on. This script only picks which one to show,
// using the same rules as the app (which slice, and when the outer ring takes over).
(function () {
  'use strict';
  var stage = document.getElementById('stage'), menu = document.getElementById('menu');
  var cap = document.getElementById('cap'), out = document.getElementById('out');
  if (!stage || !menu) return;
  var A = menu.querySelector('.rf'), B = menu.querySelector('.rf + .rf');
  // The example menu: each item's name and its outer options (name, width next to its neighbours).
  var ITEMS = [
    ['Browser', [['Mail', 1], ['Reopen tab', 1]]],
    ['Notes', [['New window', 1]]],
    ['Sound', [['Volume', 2], ['Mute', 1]]],
    ['Downloads', [['Desktop', 1], ['Documents', 1]]],
    ['Screenshot', [['Draw', 1], ['Area', 1], ['Circle', 1]]],
    ['Pause', [['Next', 1], ['Previous', 1]]],
    ['Signature', []],
    ['Windows', [['Show desktop', 1], ['Lock', 1]]]
  ];
  var R0 = 30, RI1 = 138, MINSUB = 25, N = ITEMS.length, STEP = 360 / N;   // the app's own measurements
  function url(n) { return 'assets/demo/' + n + '.webp'; }
  function units(i) { var u = 0; ITEMS[i][1].forEach(function (o) { u += o[1]; }); return u; }
  function fan(i) { return Math.min(360, Math.max(STEP, units(i) * MINSUB)); }
  function norm(a) { a = ((a + 180) % 360 + 360) % 360 - 180; return a; }
  function subIndex(rel, i) {
    var f = fan(i), u = units(i), at = -f / 2, o = ITEMS[i][1];
    for (var j = 0; j < o.length; j++) { at += f * o[j][1] / u; if (rel < at) return j; }
    return o.length - 1;
  }

  var hover = -1, sub = -1;
  function hit(dx, dy) {
    var dist = Math.sqrt(dx * dx + dy * dy);
    if (dist < R0) { hover = -1; sub = -1; return; }
    var ang = Math.atan2(dy, dx) * 180 / Math.PI, far = dist > RI1 + 4;
    // Out in the outer ring, the open fan keeps the pointer even where it overlaps its neighbours.
    if (far && hover >= 0 && ITEMS[hover][1].length) {
      var rel = norm(ang - (-90 + hover * STEP));
      if (Math.abs(rel) <= fan(hover) / 2) { sub = subIndex(rel, hover); return; }
    }
    var idx = Math.floor((((ang + 90 + STEP / 2) % 360) + 360) % 360 / STEP);
    if (idx >= N) idx = N - 1;
    hover = idx; sub = -1;
    if (far && ITEMS[idx][1].length) sub = subIndex(norm(ang - (-90 + idx * STEP)), idx);
  }
  function frameName() { return hover < 0 ? 'r' : sub < 0 ? 'h' + hover : 'h' + hover + 's' + sub; }

  // Two layers: the next picture fades in over the current one, then becomes the current one.
  var shown = 'r', want = 'r', busy = false;
  function ready(img) { return img.decode ? img.decode().catch(function () { }) : Promise.resolve(); }
  function step() {
    if (busy || shown === want) return;
    busy = true;
    var n = want;
    B.src = url(n);
    ready(B).then(function () {
      B.classList.add('on');
      setTimeout(function () {
        A.src = url(n);
        ready(A).then(function () {
          B.classList.add('cut'); B.classList.remove('on'); void B.offsetWidth; B.classList.remove('cut');
          shown = n; busy = false; step();
        });
      }, 90);
    });
  }
  function show(n) { want = n; step(); }

  // The other pictures are fetched once the page has settled, or the moment the pointer arrives.
  var kept = [], loaded = false;
  function preload() {
    if (loaded) return; loaded = true;
    var names = [];
    ITEMS.forEach(function (it, i) { names.push('h' + i); it[1].forEach(function (o, j) { names.push('h' + i + 's' + j); }); });
    names.forEach(function (n) { var im = new Image(); im.src = url(n); kept.push(im); });
  }
  if (document.readyState === 'complete') setTimeout(preload, 600); else window.addEventListener('load', function () { setTimeout(preload, 600); });
  stage.addEventListener('pointerenter', preload);

  // The pointer is measured from the middle of the menu, so the part that lights up is the part under it.
  var pid = null, holdTimer = 0, touchStart = null, touching = false, outTimer = 0;
  function point(x, y) {
    var r = menu.getBoundingClientRect(), k = r.width / 500;   // screen pixels for each of the app's own pixels
    var dx = (x - (r.left + r.width / 2)) / k, dy = (y - (r.top + r.height / 2)) / k;
    if (Math.sqrt(dx * dx + dy * dy) > 262) { hover = -1; sub = -1; } else hit(dx, dy);
    stage.classList.toggle('live', hover >= 0);
    show(frameName());
  }
  function rest() { hover = -1; sub = -1; stage.classList.remove('live'); show('r'); }
  function pick() {
    if (hover < 0) return;
    var name = sub >= 0 ? ITEMS[hover][1][sub][0] : ITEMS[hover][0];
    out.textContent = 'You picked ' + name + '. On your PC, that would run now.';
    out.classList.add('show'); stage.classList.add('told');
    clearTimeout(outTimer);
    outTimer = setTimeout(function () { out.classList.remove('show'); stage.classList.remove('told'); }, 2800);
  }
  function cancelHold() { clearTimeout(holdTimer); holdTimer = 0; touchStart = null; }

  stage.addEventListener('pointerdown', function (e) {
    if (e.button === 2) return;
    preload();
    pid = e.pointerId;
    if (e.pointerType === 'touch') {
      // A finger has to rest for a moment first, so scrolling past the picture still scrolls.
      touchStart = { x: e.clientX, y: e.clientY };
      holdTimer = setTimeout(function () { holdTimer = 0; if (touchStart) { touching = true; point(touchStart.x, touchStart.y); } }, 200);
    } else point(e.clientX, e.clientY);
  });
  stage.addEventListener('pointermove', function (e) {
    if (e.pointerType === 'touch') {
      if (holdTimer && touchStart && Math.hypot(e.clientX - touchStart.x, e.clientY - touchStart.y) > 8) cancelHold();
      if (touching && e.pointerId === pid) point(e.clientX, e.clientY);
    } else point(e.clientX, e.clientY);
  });
  function up(e) {
    if (e.pointerType === 'touch') {
      if (e.pointerId !== pid) return;
      cancelHold();
      if (touching) { touching = false; if (e.type === 'pointerup') pick(); rest(); }
    } else if (e.type === 'pointerup' && e.button !== 2) { pick(); }
    pid = null;
  }
  stage.addEventListener('pointerup', up);
  stage.addEventListener('pointercancel', up);
  stage.addEventListener('pointerleave', function (e) { if (e.pointerType !== 'touch') rest(); });
  stage.addEventListener('touchmove', function (e) { if (touching && e.cancelable) e.preventDefault(); }, { passive: false });
  stage.addEventListener('contextmenu', function (e) { e.preventDefault(); });
  stage.addEventListener('mousedown', function (e) { if (e.button === 1) e.preventDefault(); });
  stage.addEventListener('auxclick', function (e) { e.preventDefault(); });
  stage.addEventListener('selectstart', function (e) { e.preventDefault(); });
  stage.addEventListener('dragstart', function (e) { e.preventDefault(); });
  window.addEventListener('blur', rest);
})();

// Settings: switch the screenshot between the Look and Buttons pages.
(function () {
  'use strict';
  var tabs = document.querySelectorAll('.seg-ctl [role="tab"]');
  if (!tabs.length) return;
  function select(tab, focus) {
    Array.prototype.forEach.call(tabs, function (t) {
      var on = t === tab;
      t.setAttribute('aria-selected', on ? 'true' : 'false');
      t.tabIndex = on ? 0 : -1;
      var panel = document.getElementById(t.getAttribute('aria-controls'));
      if (panel) panel.hidden = !on;
    });
    if (focus) tab.focus();
  }
  Array.prototype.forEach.call(tabs, function (t, i) {
    t.addEventListener('click', function () { select(t, false); });
    t.addEventListener('keydown', function (e) {
      var n = tabs.length, k = -1;
      if (e.key === 'ArrowRight') k = (i + 1) % n;
      else if (e.key === 'ArrowLeft') k = (i + n - 1) % n;
      else if (e.key === 'Home') k = 0;
      else if (e.key === 'End') k = n - 1;
      if (k >= 0) { e.preventDefault(); select(tabs[k], true); }
    });
  });
  select(tabs[0], false);
})();

// How it works: the three frames light up in order the first time they scroll into view.
(function () {
  'use strict';
  var strip = document.querySelector('.gesture');
  if (!strip) return;
  if (!('IntersectionObserver' in window)) { strip.classList.add('seen'); return; }
  var io = new IntersectionObserver(function (entries) {
    entries.forEach(function (en) {
      if (en.isIntersecting) { strip.classList.add('seen'); io.disconnect(); }
    });
  }, { threshold: 0.35 });
  io.observe(strip);
})();
