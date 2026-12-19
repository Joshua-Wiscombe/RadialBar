(function () {
  'use strict';
  var stage = document.getElementById('stage');
  var menu = document.getElementById('menu');
  var out = document.getElementById('out');
  if (!stage || !menu) return;

  var reduce = window.matchMedia('(prefers-reduced-motion: reduce)');
  var NS = 'http://www.w3.org/2000/svg';

  // --- geometry (logical px, before scaling) ---
  var R0 = 53, R1 = 145;        // main ring
  var O0 = 152, O1 = 225;       // outer ring
  var HUB = 56;                 // below this distance: cancel zone
  var REVEAL = 118, PICK = 150; // outward distance that shows / picks outer options
  var SPAN = 66, GAP = 3;       // outer options: total span and gap in degrees

  var ICON = {
    globe: '<circle cx="12" cy="12" r="9"/><path d="M3 12h18M12 3c3.2 3 3.2 15 0 18M12 3c-3.2 3-3.2 15 0 18"/>',
    notes: '<rect x="5" y="3.5" width="14" height="17" rx="2"/><path d="M9 8h6M9 12h6M9 16h3.5"/>',
    sound: '<path d="M4 9.5v5h4l5 4v-13l-5 4z"/><path d="M16.5 9a4.2 4.2 0 0 1 0 6M19 6.5a8 8 0 0 1 0 11"/>',
    mute: '<path d="M4 9.5v5h4l5 4v-13l-5 4z"/><path d="M17 9.5l5 5M22 9.5l-5 5"/>',
    folder: '<path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/><path d="M12 10v5M9.6 13l2.4 2.4 2.4-2.4"/>',
    camera: '<path d="M4 8.5h3l1.5-2.5h7L17 8.5h3V19H4z"/><circle cx="12" cy="13.5" r="3.2"/>',
    pause: '<path d="M8.5 5v14M15.5 5v14"/>',
    play: '<path d="M8 5.5l11 6.5-11 6.5z"/>',
    keys: '<rect x="3" y="6.5" width="18" height="11" rx="2"/><path d="M7 10.5h.01M11 10.5h.01M15 10.5h.01M18 10.5h.01M8 14h8"/>',
    windows: '<rect x="3.5" y="8.5" width="12" height="10" rx="1.5"/><path d="M8.5 8.5V6.5a1.5 1.5 0 0 1 1.5-1.5h8.5a1.5 1.5 0 0 1 1.5 1.5V14a1.5 1.5 0 0 1-1.5 1.5h-3"/>',
    mail: '<rect x="3" y="5.5" width="18" height="13" rx="2"/><path d="M3.5 7.5l8.5 6 8.5-6"/>',
    redo: '<path d="M20 12a8 8 0 1 1-2.6-5.9M20 4v4.2h-4.2"/>',
    prev: '<path d="M19 5.5v13l-9-6.5zM6 5.5v13"/>',
    next: '<path d="M5 5.5v13l9-6.5zM18 5.5v13"/>',
    circle: '<circle cx="12" cy="12" r="8" stroke-dasharray="3.2 3"/>',
    area: '<rect x="4" y="5" width="16" height="14" rx="1.5" stroke-dasharray="3.2 3"/>',
    draw: '<path d="M4 19c3-1 3-6 6-6s3.5 4 6 .5 3-6.5 4-8"/>',
    plus: '<path d="M12 5v14M5 12h14"/>',
    clock: '<circle cx="12" cy="12" r="8.5"/><path d="M12 7.5V12l3 2"/>',
    desk: '<rect x="3" y="5" width="18" height="11" rx="1.5"/><path d="M9 20h6M12 16v4"/>',
    task: '<rect x="3.5" y="5" width="7.5" height="6.5" rx="1"/><rect x="13" y="5" width="7.5" height="6.5" rx="1"/><rect x="3.5" y="13" width="17" height="6" rx="1"/>'
  };

  var state = { playing: true, muted: false, volume: 45 };

  // Items run clockwise from the top, like the real menu.
  var ITEMS = [
    { id: 'browser', label: 'Browser', icon: 'globe', say: function () { return 'Opened Browser'; },
      outer: [{ label: 'Mail', icon: 'mail', say: function () { return 'Opened Mail'; } },
              { label: 'Reopen tab', icon: 'redo', say: function () { return 'Pressed Ctrl+Shift+T'; } }] },
    { id: 'notes', label: 'Notes', icon: 'notes', say: function () { return 'Opened Notes'; },
      outer: [{ label: 'New note', icon: 'plus', say: function () { return 'Started a new note'; } },
              { label: 'Recent', icon: 'clock', say: function () { return 'Opened recent notes'; } }] },
    { id: 'sound', label: 'Sound', icon: 'sound', say: function () { return 'Switched sound output'; },
      outer: [{ id: 'vol', label: function () { return state.volume + '%'; }, icon: 'sound', slider: true,
                say: function () { return 'Volume set to ' + state.volume + '%'; } },
              { id: 'mute', label: function () { return state.muted ? 'Unmute' : 'Mute'; },
                icon: function () { return state.muted ? 'sound' : 'mute'; },
                say: function () { state.muted = !state.muted; return state.muted ? 'Muted' : 'Unmuted'; } }] },
    { id: 'downloads', label: 'Downloads', icon: 'folder', say: function () { return 'Opened Downloads'; } },
    { id: 'shot', label: 'Screenshot', icon: 'camera', say: function () { return 'Took a full-screen screenshot'; },
      outer: [{ label: 'Circle', icon: 'circle', say: function () { return 'Screenshot of a circle, copied'; } },
              { label: 'Area', icon: 'area', say: function () { return 'Screenshot of an area, copied'; } },
              { label: 'Draw', icon: 'draw', say: function () { return 'Screenshot of a freehand shape, copied'; } }] },
    { id: 'play', label: function () { return state.playing ? 'Pause' : 'Play'; },
      icon: function () { return state.playing ? 'pause' : 'play'; },
      say: function () { state.playing = !state.playing; return state.playing ? 'Playing' : 'Paused'; },
      outer: [{ label: 'Previous', icon: 'prev', say: function () { return 'Previous track'; } },
              { label: 'Next', icon: 'next', say: function () { return 'Next track'; } }] },
    { id: 'sig', label: 'Signature', icon: 'keys', say: function () { return 'Typed your signature'; } },
    { id: 'win', label: 'Windows', icon: 'windows', say: function () { return 'Showed all windows'; },
      outer: [{ label: 'Task view', icon: 'task', say: function () { return 'Opened Task view'; } },
              { label: 'Desktop', icon: 'desk', say: function () { return 'Showed the desktop'; } }] }
  ];

  function val(v) { return typeof v === 'function' ? v() : v; }
  function rad(d) { return d * Math.PI / 180; }
  function pt(r, a) { return [r * Math.sin(rad(a)), -r * Math.cos(rad(a))]; }

  // clip-path polygon for an annular sector inside a box of half-size H
  function sectorPath(r0, r1, a0, a1, H) {
    var pts = [], n = Math.max(3, Math.ceil((a1 - a0) / 4)), i, p;
    for (i = 0; i <= n; i++) { p = pt(r1, a0 + (a1 - a0) * i / n); pts.push((H + p[0]).toFixed(1) + 'px ' + (H + p[1]).toFixed(1) + 'px'); }
    for (i = n; i >= 0; i--) { p = pt(r0, a0 + (a1 - a0) * i / n); pts.push((H + p[0]).toFixed(1) + 'px ' + (H + p[1]).toFixed(1) + 'px'); }
    return 'polygon(' + pts.join(',') + ')';
  }

  function el(tag, cls, parent) { var e = document.createElement(tag); if (cls) e.className = cls; if (parent) parent.appendChild(e); return e; }
  function svgIcon(name) {
    var s = document.createElementNS(NS, 'svg');
    s.setAttribute('viewBox', '0 0 24 24'); s.setAttribute('aria-hidden', 'true');
    s.innerHTML = ICON[name];
    return s;
  }
  function setLab(lab, label, icon) {
    lab.textContent = '';
    lab.appendChild(svgIcon(icon));
    var t = el('span', null, lab); t.textContent = label;
  }

  // --- build the menu once ---
  var ring = el('div', 'g ring', menu);
  el('div', 'rim', menu);
  var hub = el('div', 'hub', menu);
  var bead = el('div', 'bead', hub);
  var H = R1 + 1, HO = O1 + 1;

  ITEMS.forEach(function (it, i) {
    var a = i * 45;
    it.angle = a;
    it.sector = el('div', 'sector', menu);
    it.sector.style.cssText = 'left:' + (-H) + 'px;top:' + (-H) + 'px;width:' + (2 * H) + 'px;height:' + (2 * H) + 'px;clip-path:' + sectorPath(R0 + 2, R1 - 2, a - 22, a + 22, H);
    var p = pt(99, a);
    it.lab = el('div', 'lab', menu);
    it.lab.style.left = p[0] + 'px'; it.lab.style.top = p[1] + 'px';
    setLab(it.lab, val(it.label), val(it.icon));
    if (it.outer) {
      var n = it.outer.length, w = (SPAN - GAP * (n - 1)) / n;
      it.box = el('div', 'outer', menu);
      it.outer.forEach(function (o, k) {
        var a0 = a - SPAN / 2 + k * (w + GAP), a1 = a0 + w;
        o.a0 = a0 - a; o.a1 = a1 - a;
        o.sector = el('div', 'sector g', it.box);
        o.sector.style.cssText = 'left:' + (-HO) + 'px;top:' + (-HO) + 'px;width:' + (2 * HO) + 'px;height:' + (2 * HO) + 'px;clip-path:' + sectorPath(O0, O1, a0, a1, HO);
        var q = pt((O0 + O1) / 2 + 1, (a0 + a1) / 2);
        o.lab = el('div', 'lab', it.box);
        o.lab.style.left = q[0] + 'px'; o.lab.style.top = q[1] + 'px';
        setLab(o.lab, val(o.label), val(o.icon));
      });
    }
  });

  function refreshLabels() {
    ITEMS.forEach(function (it) {
      setLab(it.lab, val(it.label), val(it.icon));
      if (it.outer) it.outer.forEach(function (o) { setLab(o.lab, val(o.label), val(o.icon)); });
    });
  }

  // --- interaction ---
  var open = false, cx = 0, cy = 0, s = 1, sel = -1, opt = -1, pid = null, holdTimer = null, touchStart = null, outTimer = null, restTimer = null;

  // Scale to the shorter side, so the outer options always fit inside the stage.
  function scaleFor(rect) { return Math.max(.5, Math.min(1.2, Math.min(rect.width, rect.height) / 470)); }

  function place() {
    menu.style.setProperty('--cx', cx + 'px'); menu.style.setProperty('--cy', cy + 'px'); menu.style.setProperty('--s', s);
  }

  // Pop the menu open at the current place: hide it at once, then let it scale in (no sliding).
  function pop(animate) {
    menu.classList.add('instant');
    menu.classList.remove('open');
    place();
    void menu.offsetWidth;
    if (animate && !reduce.matches) { menu.classList.remove('instant'); void menu.offsetWidth; }
    menu.classList.add('open');
    if (!animate || reduce.matches) { void menu.offsetWidth; menu.classList.toggle('instant', reduce.matches); }
  }

  // Resting state: the menu sits open in the middle of the stage, so the product is visible
  // before anyone touches it. Pressing anywhere moves it to the pointer, like the real app.
  function rest(animate) {
    var rect = stage.getBoundingClientRect();
    s = scaleFor(rect);
    cx = rect.width / 2; cy = rect.height / 2;
    sel = -1; opt = -1;
    refreshLabels();
    paint(0, 0, 0);
    pop(animate);
  }

  function show(x, y, rect) {
    s = scaleFor(rect);
    var m = (O1 * s) + 6;
    cx = rect.width > 2 * m ? Math.max(m, Math.min(rect.width - m, x)) : rect.width / 2;
    cy = rect.height > 2 * m ? Math.max(m, Math.min(rect.height - m, y)) : rect.height / 2;
    clearTimeout(restTimer); restTimer = null;
    refreshLabels();
    clearTimeout(outTimer); out.classList.remove('show'); stage.classList.remove('told');
    stage.classList.add('live');
    open = true; sel = -1; opt = -1;
    paint(0, 0, 0);
    pop(true);
  }

  function paint(dx, dy, d) {
    var bx = 0, by = 0;
    if (d > 0) { var k = Math.min(d, 18) / 18 * 6; bx = dx / d * k; by = dy / d * k; }
    bead.style.transform = 'translate(' + bx + 'px,' + by + 'px)';
    ITEMS.forEach(function (it, i) {
      var on = i === sel;
      it.sector.classList.toggle('sel', on);
      if (on) { var p = pt(5, it.angle); it.sector.style.transform = 'translate(' + p[0] + 'px,' + p[1] + 'px) scale(1.035)'; }
      else it.sector.style.transform = '';
      if (it.box) {
        var show = on && d > REVEAL;
        it.box.classList.toggle('on', show);
        it.outer.forEach(function (o, k) { o.sector.classList.toggle('sel', show && k === opt); });
      }
    });
  }

  function update(px, py) {
    var rect = stage.getBoundingClientRect();
    var dx = (px - rect.left - cx) / s, dy = (py - rect.top - cy) / s;
    var d = Math.hypot(dx, dy);
    var th = (Math.atan2(dx, -dy) * 180 / Math.PI + 360) % 360;
    var prev = sel, prevOpt = opt;
    if (d < HUB) { sel = -1; opt = -1; paint(dx, dy, d); return; }
    var cand = Math.floor(((th + 22.5) % 360) / 45);
    // keep the item while reaching out to its wider outer options
    if (prev >= 0 && d > REVEAL && ITEMS[prev].outer) {
      var dl = ((th - ITEMS[prev].angle + 540) % 360) - 180;
      if (Math.abs(dl) <= SPAN / 2) cand = prev;
    }
    sel = cand;
    opt = -1;
    var it = ITEMS[sel];
    if (it.outer && d > PICK) {
      var dd = ((th - it.angle + 540) % 360) - 180;
      it.outer.forEach(function (o, k) { if (dd >= o.a0 && dd <= o.a1) opt = k; });
      if (opt >= 0 && it.outer[opt].slider) {
        var o = it.outer[opt];
        state.volume = Math.round(Math.max(0, Math.min(100, (dd - o.a0) / (o.a1 - o.a0) * 100)) / 5) * 5;
        setLab(o.lab, val(o.label), val(o.icon));
      }
    }
    paint(dx, dy, d);
  }

  function say(msg) {
    out.textContent = msg + ' (demo)';
    out.classList.add('show');
    stage.classList.add('told');
    clearTimeout(outTimer);
    outTimer = setTimeout(function () { out.classList.remove('show'); stage.classList.remove('told'); }, 2600);
  }

  function close(run) {
    if (!open) return;
    var msg;
    if (run && sel >= 0) {
      var it = ITEMS[sel];
      msg = (opt >= 0 && it.outer) ? it.outer[opt].say() : it.say();
    } else msg = 'Cancelled';
    open = false;
    menu.classList.remove('instant');
    menu.classList.remove('open');
    stage.classList.remove('live');
    say(msg);
    clearTimeout(restTimer);
    restTimer = setTimeout(function () { restTimer = null; if (!open) rest(true); }, 1100);
  }

  function cancelHold() { clearTimeout(holdTimer); holdTimer = null; touchStart = null; }

  stage.addEventListener('pointerdown', function (e) {
    if (e.pointerType === 'mouse' && e.button === 2) { if (open) close(false); return; }
    if (e.pointerType === 'mouse' && e.button > 1) return;
    if (open) return;
    var rect = stage.getBoundingClientRect();
    var x = e.clientX - rect.left, y = e.clientY - rect.top;
    pid = e.pointerId;
    if (e.pointerType === 'mouse') {
      e.preventDefault();
      try { stage.setPointerCapture(pid); } catch (_) {}
      show(x, y, rect);
    } else {
      // touch: short hold, so the page can still scroll when you swipe past the demo
      touchStart = { x: e.clientX, y: e.clientY };
      holdTimer = setTimeout(function () {
        holdTimer = null;
        try { stage.setPointerCapture(pid); } catch (_) {}
        show(x, y, rect);
        update(touchStart.x, touchStart.y);
      }, 200);
    }
  });

  stage.addEventListener('pointermove', function (e) {
    if (holdTimer && touchStart && Math.hypot(e.clientX - touchStart.x, e.clientY - touchStart.y) > 8) cancelHold();
    if (open && e.pointerId === pid) update(e.clientX, e.clientY);
  });

  function up(e) {
    if (e.pointerId !== pid) return;
    cancelHold();
    if (open) close(e.type === 'pointerup');
    pid = null;
  }
  stage.addEventListener('pointerup', up);
  stage.addEventListener('pointercancel', up);
  stage.addEventListener('lostpointercapture', function (e) { if (open && e.pointerId === pid) { close(false); pid = null; } });

  stage.addEventListener('touchmove', function (e) { if (open && e.cancelable) e.preventDefault(); }, { passive: false });
  stage.addEventListener('contextmenu', function (e) { e.preventDefault(); if (open) close(false); });
  stage.addEventListener('mousedown', function (e) { if (e.button === 1) e.preventDefault(); });
  stage.addEventListener('auxclick', function (e) { e.preventDefault(); });
  stage.addEventListener('selectstart', function (e) { e.preventDefault(); });
  stage.addEventListener('dragstart', function (e) { e.preventDefault(); });
  window.addEventListener('blur', function () { if (open) { close(false); pid = null; } });
  document.addEventListener('keydown', function (e) { if (e.key === 'Escape' && open) { close(false); } });

  // keep the resting menu centred when the stage changes size
  var sizeFrame = 0;
  window.addEventListener('resize', function () {
    cancelAnimationFrame(sizeFrame);
    sizeFrame = requestAnimationFrame(function () { if (!open && !restTimer) rest(false); });
  });

  rest(true);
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
