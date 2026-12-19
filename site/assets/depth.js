// Depth: the hero scene leans with the pointer and with scrolling, the picture cards tilt,
// and the ring at the end of the page is a real 3D object drawn with WebGL. No libraries.
(function () {
  'use strict';
  var reduce = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  var fine = window.matchMedia('(hover: hover) and (pointer: fine)').matches;
  function clamp(v, a, b) { return v < a ? a : v > b ? b : v; }

  // ---- hero: the desktop scene leans toward the pointer, and its windows shift by depth
  var stage = document.getElementById('stage');
  if (stage && !reduce) {
    var box = stage.parentNode;
    var cur = { rx: 0, ry: 0, px: 0, py: 0 }, tgt = { rx: 0, ry: 0, px: 0, py: 0 };
    var held = false, raf = 0, mx = null, my = null;
    var apply = function () {
      stage.style.setProperty('--rx', cur.rx.toFixed(3) + 'deg');
      stage.style.setProperty('--ry', cur.ry.toFixed(3) + 'deg');
      stage.style.setProperty('--px', cur.px.toFixed(4));
      stage.style.setProperty('--py', cur.py.toFixed(4));
    };
    var frame = function () {
      raf = 0;
      var k = held ? 1 : 0.11, moving = false;
      for (var key in cur) {
        var d = tgt[key] - cur[key];
        if (Math.abs(d) > 0.002) { cur[key] += d * k; moving = true; } else cur[key] = tgt[key];
      }
      apply();
      if (moving) raf = requestAnimationFrame(frame);
    };
    var aim = function () {
      var r = box.getBoundingClientRect(), vh = window.innerHeight || 1;
      // Lower on the screen it leans back; it lies flat once it reaches the middle.
      var lean = clamp(((r.top + r.height / 2) / vh - 0.56) / 0.5, 0, 1) * 11;
      var nx = 0, ny = 0;
      if (fine && mx !== null) {
        nx = clamp((mx - (r.left + r.width / 2)) / (r.width * 0.6), -1, 1);
        ny = clamp((my - (r.top + r.height / 2)) / (r.height * 0.8), -1, 1);
      }
      if (held) { tgt.rx = 0; tgt.ry = 0; } else { tgt.rx = lean - ny * 3.5; tgt.ry = nx * 4.5; }
      tgt.px = nx; tgt.py = ny;
      if (!raf) raf = requestAnimationFrame(frame);
    };
    window.addEventListener('pointermove', function (e) { if (e.pointerType !== 'touch') { mx = e.clientX; my = e.clientY; aim(); } }, { passive: true });
    window.addEventListener('scroll', aim, { passive: true });
    window.addEventListener('resize', aim);
    // A press lays the scene flat at once, so the menu opens exactly under the pointer.
    document.addEventListener('pointerdown', function (e) {
      if (!stage.contains(e.target)) return;
      held = true; cur.rx = 0; cur.ry = 0; tgt.rx = 0; tgt.ry = 0; apply();
    }, true);
    var release = function () { if (held) { held = false; aim(); } };
    window.addEventListener('pointerup', release);
    window.addEventListener('pointercancel', release);
    aim();
  }

  // ---- picture cards and the settings shots tilt under the pointer
  if (fine && !reduce) {
    Array.prototype.forEach.call(document.querySelectorAll('.card:not(.wide), .shot'), function (el) {
      el.classList.add('tilt');
      el.addEventListener('pointermove', function (e) {
        var r = el.getBoundingClientRect();
        var nx = clamp((e.clientX - r.left) / r.width * 2 - 1, -1, 1), ny = clamp((e.clientY - r.top) / r.height * 2 - 1, -1, 1);
        el.classList.add('on');
        el.style.setProperty('--rx', (-ny * 2.4).toFixed(2) + 'deg');
        el.style.setProperty('--ry', (nx * 3).toFixed(2) + 'deg');
        el.style.setProperty('--px', nx.toFixed(3));
        el.style.setProperty('--py', ny.toFixed(3));
      });
      el.addEventListener('pointerleave', function () {
        el.classList.remove('on');
        el.style.setProperty('--rx', '0deg'); el.style.setProperty('--ry', '0deg');
        el.style.setProperty('--px', '0'); el.style.setProperty('--py', '0');
      });
    });
  }

  // ---- the ring: the app icon as a solid glass object. Drag to spin it.
  var cv = document.getElementById('ring');
  if (!cv) return;
  var holder = cv.parentNode;
  var gl = null;
  try { gl = cv.getContext('webgl', { alpha: true, premultipliedAlpha: true, antialias: false }); } catch (err) { gl = null; }
  if (!gl) { holder.classList.add('flat'); return; }

  var VS = 'attribute vec2 a;void main(){gl_Position=vec4(a,0.,1.);}';
  var FS = [
    'precision highp float;',
    'uniform vec2 uRes;uniform mat3 uM;',
    // A ring with a gap and rounded ends (Inigo Quilez\'s capped torus), plus the bead that sits in the gap.
    'float ct(vec3 p,vec2 sc,float ra,float rb){p.x=abs(p.x);float k=(sc.y*p.x>sc.x*p.y)?dot(p.xy,sc):length(p.xy);return sqrt(dot(p,p)+ra*ra-2.*ra*k)-rb;}',
    'float map(vec3 p){p=uM*p;vec2 g=vec2(.7071);vec3 q=vec3(dot(p.xy,vec2(-g.y,g.x)),-dot(p.xy,g),p.z);',
    ' float ring=ct(q,vec2(sin(2.72),cos(2.72)),1.,.2);float bead=length(q-vec3(0.,-1.,0.))-.15;return min(ring,bead);}',
    // The room the glass reflects: dark, with a blue, an amber and a coral light and one bright strip overhead.
    'vec3 env(vec3 d){vec3 c=mix(vec3(.015,.02,.035),vec3(.11,.13,.19),smoothstep(-1.,1.,d.y));',
    ' c+=vec3(1.,.5,.32)*pow(max(dot(d,normalize(vec3(-.7,-.55,.45))),0.),5.)*1.3;',
    ' c+=vec3(1.,.78,.46)*pow(max(dot(d,normalize(vec3(.8,.55,.25))),0.),9.)*1.7;',
    ' c+=vec3(.28,.5,1.)*pow(max(dot(d,normalize(vec3(-.6,.7,.3))),0.),7.)*1.5;',
    ' c+=vec3(1.)*smoothstep(.93,.985,dot(d,normalize(vec3(.15,.85,.5))))*3.;',
    ' c+=vec3(.9,.95,1.)*smoothstep(.975,.995,dot(d,normalize(vec3(-.5,.2,.85))))*1.6;return c;}',
    'void main(){vec2 uv=(gl_FragCoord.xy-.5*uRes)/uRes.y;vec3 ro=vec3(0.,0.,4.4),rd=normalize(vec3(uv,-1.6));',
    ' float t=2.7,md=9.,mt=t;bool hit=false;',
    ' for(int i=0;i<80;i++){float d=map(ro+rd*t);if(d<md){md=d;mt=t;}if(d<.001){hit=true;break;}t+=d;if(t>6.3)break;}',
    ' float pix=mt/(1.6*uRes.y);float a=hit?1.:1.-smoothstep(0.,pix*1.6,md);vec3 col=vec3(0.);',
    ' if(a>0.){vec3 p=ro+rd*(hit?t:mt);vec2 e=vec2(.0015,-.0015);',
    '  vec3 n=normalize(e.xyy*map(p+e.xyy)+e.yyx*map(p+e.yyx)+e.yxy*map(p+e.yxy)+e.xxx*map(p+e.xxx));',
    '  float ndv=max(dot(n,-rd),0.);float fr=.10+.90*pow(1.-ndv,3.4);',
    '  vec3 rl=env(reflect(rd,n));vec3 rf=env(refract(rd,n,.69));',
    '  vec3 inner=rf*vec3(.78,.86,.98)*.62+env(-n)*.10+vec3(.02,.024,.036);',
    '  col=mix(inner,rl*1.15,fr);col+=pow(1.-ndv,3.)*.16;col*=1.45;col=col/(1.+col*.7);col=pow(col,vec3(.4545));}',
    ' float halo=exp(-md*9.)*.10*(1.-a);vec3 hc=mix(vec3(.3,.48,1.),vec3(1.,.58,.4),clamp(uv.x*.9+.5,0.,1.));',
    ' gl_FragColor=vec4(col*a+hc*halo,a+halo*.85);}'
  ].join('\n');

  function shader(type, src) {
    var s = gl.createShader(type); gl.shaderSource(s, src); gl.compileShader(s);
    return gl.getShaderParameter(s, gl.COMPILE_STATUS) ? s : null;
  }
  var vs = shader(gl.VERTEX_SHADER, VS), fs = shader(gl.FRAGMENT_SHADER, FS);
  var prog = gl.createProgram();
  if (vs && fs) { gl.attachShader(prog, vs); gl.attachShader(prog, fs); gl.linkProgram(prog); }
  if (!vs || !fs || !gl.getProgramParameter(prog, gl.LINK_STATUS)) { holder.classList.add('flat'); return; }
  gl.useProgram(prog);
  var buf = gl.createBuffer();
  gl.bindBuffer(gl.ARRAY_BUFFER, buf);
  gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1, -1, 3, -1, -1, 3]), gl.STATIC_DRAW);
  var loc = gl.getAttribLocation(prog, 'a');
  gl.enableVertexAttribArray(loc); gl.vertexAttribPointer(loc, 2, gl.FLOAT, false, 0, 0);
  var uRes = gl.getUniformLocation(prog, 'uRes'), uM = gl.getUniformLocation(prog, 'uM');
  gl.clearColor(0, 0, 0, 0);
  holder.classList.add('live3d');

  var yaw = -0.55, pitch = 0.3, vy = 0, vp = 0, hoverY = 0, hoverP = 0, drag = null, seen = false, running = 0, t0 = 0, idle = 0;
  function size() {
    var dpr = Math.min(window.devicePixelRatio || 1, 2), w = Math.round(cv.clientWidth * dpr), h = Math.round(cv.clientHeight * dpr);
    if (w && h && (cv.width !== w || cv.height !== h)) { cv.width = w; cv.height = h; }
    gl.viewport(0, 0, cv.width, cv.height);
  }
  function draw(now) {
    running = 0;
    if (!t0) t0 = now;
    var dt = Math.min((now - t0) / 1000, 0.05); t0 = now;
    if (!drag) {
      idle += dt;
      // Coasts after a throw, then drifts back to face the pointer with a slow sway.
      yaw += vy * dt; pitch += vp * dt;
      vy *= Math.pow(0.08, dt); vp *= Math.pow(0.08, dt);
      var ty = -0.45 + hoverY + (reduce ? 0 : Math.sin(now / 1900) * 0.28), tp = 0.28 + hoverP + (reduce ? 0 : Math.sin(now / 2700) * 0.1);
      var wrap = Math.round((yaw - ty) / (Math.PI * 2)) * Math.PI * 2;   // the nearest turn, so it never unwinds a spin
      var pull = clamp(idle - 0.6, 0, 1) * 2.2 * dt;
      yaw += (ty + wrap - yaw) * pull; pitch += (tp - pitch) * pull;
    }
    pitch = clamp(pitch, -1.3, 1.3);
    var cy = Math.cos(yaw), sy = Math.sin(yaw), cp = Math.cos(pitch), sp = Math.sin(pitch);
    // Turns a point in the room into the ring's own space: the inverse of "yaw, then pitch".
    gl.uniformMatrix3fv(uM, false, [cy, 0, sy, sy * sp, cp, -cy * sp, -sy * cp, sp, cy * cp]);
    size();
    gl.uniform2f(uRes, cv.width, cv.height);
    gl.clear(gl.COLOR_BUFFER_BIT);
    gl.drawArrays(gl.TRIANGLES, 0, 3);
    if (seen && !(reduce && !drag && Math.abs(vy) + Math.abs(vp) < 0.01)) running = requestAnimationFrame(draw);
  }
  function wake() { if (!running) { t0 = 0; running = requestAnimationFrame(draw); } }

  cv.addEventListener('pointerdown', function (e) {
    drag = { x: e.clientX, y: e.clientY, t: performance.now() }; vy = 0; vp = 0;
    try { cv.setPointerCapture(e.pointerId); } catch (err) { }
    holder.classList.add('grab'); wake();
  });
  cv.addEventListener('pointermove', function (e) {
    if (!drag) return;
    var now = performance.now(), dt = Math.max((now - drag.t) / 1000, 0.004);
    var dx = (e.clientX - drag.x) * 0.011, dy = (e.clientY - drag.y) * 0.011;
    yaw += dx; pitch += dy;
    vy = vy * 0.5 + dx / dt * 0.5; vp = vp * 0.5 + dy / dt * 0.5;
    drag.x = e.clientX; drag.y = e.clientY; drag.t = now;
  });
  function drop() { if (drag) { drag = null; idle = 0; vy = clamp(vy, -14, 14); vp = clamp(vp, -6, 6); holder.classList.remove('grab'); } }
  cv.addEventListener('pointerup', drop);
  cv.addEventListener('pointercancel', drop);
  if (fine) window.addEventListener('pointermove', function (e) {
    var r = cv.getBoundingClientRect();
    hoverY = clamp((e.clientX - (r.left + r.width / 2)) / window.innerWidth, -0.5, 0.5) * 1.5;
    hoverP = clamp((e.clientY - (r.top + r.height / 2)) / window.innerHeight, -0.5, 0.5) * 0.9;
    if (reduce) wake();
  }, { passive: true });
  window.addEventListener('resize', wake);
  if ('IntersectionObserver' in window) {
    new IntersectionObserver(function (en) { seen = en[0].isIntersecting; if (seen) wake(); }, { rootMargin: '120px' }).observe(cv);
  } else { seen = true; wake(); }
})();
