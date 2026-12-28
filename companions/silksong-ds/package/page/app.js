"use strict";
// One JSON object per line from the mod: hello, state, img (a PNG in pieces), icon, pos.
const $ = (id) => document.getElementById(id);
const view = $("view"), map = $("map"), art = $("art"), you = $("you"), reset = $("reset");

let link = "waiting", state = "menu", area = "", hasMap = false;
let size = { w: 0, h: 0 };                 // the map image, in its own pixels
let cam = { x: 0, y: 0, z: 1 };            // z 1 = the whole area fits; x, y = where the screen's middle is on the image, 0..1
let iconShare = 0.03, pos = null;
let greeted = false, asking = 0;           // no hello after connecting: this page was reloaded mid-link
const parts = {};

// ---- messages ----

const handlers = {
  hello() { greeted = true; hasMap = false; pos = null; },
  state(m) {
    if (m.area !== area || m.state !== "map") hasMap = false;   // never show one area's map under another's name
    state = m.state; area = m.area;
    show();
  },
  img(m) {
    const p = parts[m.id] && parts[m.id].rev === m.rev ? parts[m.id] : (parts[m.id] = { rev: m.rev, got: 0, d: new Array(m.n) });
    if (p.d[m.i] === undefined) { p.d[m.i] = m.d; p.got++; }
    if (p.got < m.n) return;
    delete parts[m.id];
    const url = "data:image/png;base64," + p.d.join("");
    if (m.id === "compass") { you.src = url; you.onload = layout; return; }
    const forArea = area, next = new Image();
    next.onload = () => {
      if (forArea !== area || state !== "map") return;
      if (map.dataset.area !== area) { map.dataset.area = area; whole(); }
      size = { w: next.naturalWidth, h: next.naturalHeight };
      art.src = url;
      hasMap = true;
      show();
    };
    next.src = url;
  },
  icon(m) { iconShare = m.w; },
  pos(m) { pos = m.on ? m : null; place(); },
};

droiddeck.onMessage((line) => {
  let m;
  try { m = JSON.parse(line); } catch (e) { return; }
  if (handlers[m.t]) handlers[m.t](m);
});
droiddeck.onStatus((s) => {
  link = s;
  show();
  clearTimeout(asking);
  if (s === "connected") asking = setTimeout(() => { if (!greeted) droiddeck.send("refresh"); }, 1500);
  else greeted = false;
});

// ---- what is on screen ----

function show() {
  const playing = link === "connected" && state !== "menu";
  const mapped = playing && state === "map" && hasMap;
  view.hidden = !mapped;
  $("note").hidden = mapped;
  if (mapped) layout(); else reset.hidden = true;
  let title = area, text = "Drawing the map";
  if (link !== "connected") { title = "Silksong"; text = "Waiting for the game to start"; }
  else if (state === "menu") { title = "Silksong"; text = "Load a save to begin"; }
  else if (state === "nomap") text = "You have no map of this area yet";
  $("title").textContent = title || "Uncharted";
  $("text").textContent = text;
}

// ---- the map ----

function fit() { return Math.min(view.clientWidth / size.w, view.clientHeight / size.h); }

function layout() {
  if (view.hidden || !size.w) return;
  const s = fit() * cam.z, w = size.w * s, h = size.h * s;
  // Along an axis where the whole map fits, keep it centred; otherwise stop at its edges.
  const hold = (c, full, screen) => full <= screen ? 0.5 : Math.min(1 - screen / 2 / full, Math.max(screen / 2 / full, c));
  cam.x = hold(cam.x, w, view.clientWidth); cam.y = hold(cam.y, h, view.clientHeight);
  map.style.width = w + "px"; map.style.height = h + "px";
  map.style.transform = `translate(${view.clientWidth / 2 - cam.x * w}px, ${view.clientHeight / 2 - cam.y * h}px)`;
  reset.hidden = cam.z <= 1.01;
  place();
}

function place() {
  you.hidden = !pos || !you.naturalWidth;
  if (you.hidden || !size.w) return;
  const w = Math.max(26, iconShare * size.w * fit() * Math.sqrt(cam.z)), h = w * you.naturalHeight / you.naturalWidth;
  you.style.width = w + "px";
  you.style.left = `calc(${pos.x * 100}% - ${w / 2}px)`;
  you.style.top = `calc(${pos.y * 100}% - ${h / 2}px)`;
}

function whole() { cam = { x: 0.5, y: 0.5, z: 1 }; }

// ---- touch: drag, pinch, double tap ----

const fingers = new Map();
let lastTap = 0, moved = 0;

function at(x, y) { const r = view.getBoundingClientRect(); return [x - r.left, y - r.top]; }

function zoomAt(px, py, z) {
  z = Math.min(6, Math.max(1, z));
  const s0 = fit() * cam.z, s1 = fit() * z;
  cam.x += (px - view.clientWidth / 2) * (1 / s0 - 1 / s1) / size.w;
  cam.y += (py - view.clientHeight / 2) * (1 / s0 - 1 / s1) / size.h;
  cam.z = z;
}

view.addEventListener("pointerdown", (e) => {
  view.setPointerCapture(e.pointerId);
  if (!fingers.size) moved = 0;
  fingers.set(e.pointerId, { x: e.clientX, y: e.clientY });
});
view.addEventListener("pointermove", (e) => {
  const f = fingers.get(e.pointerId);
  if (!f || !size.w) return;
  const dx = e.clientX - f.x, dy = e.clientY - f.y, s = fit() * cam.z;
  moved += Math.abs(dx) + Math.abs(dy);
  if (fingers.size === 1) {
    cam.x -= dx / (size.w * s); cam.y -= dy / (size.h * s);
  } else if (fingers.size === 2) {
    const o = [...fingers].find(([id]) => id !== e.pointerId)[1];
    const before = Math.hypot(f.x - o.x, f.y - o.y), after = Math.hypot(e.clientX - o.x, e.clientY - o.y);
    cam.x -= dx / 2 / (size.w * s); cam.y -= dy / 2 / (size.h * s);
    if (before > 10) zoomAt(...at((e.clientX + o.x) / 2, (e.clientY + o.y) / 2), cam.z * after / before);
  }
  f.x = e.clientX; f.y = e.clientY;
  layout();
});
function lift(e) {
  if (!fingers.delete(e.pointerId) || fingers.size || e.type !== "pointerup") return;
  if (moved > 12) { lastTap = 0; return; }
  const now = performance.now();
  if (now - lastTap < 320) {
    lastTap = 0;
    if (cam.z > 1.01) whole(); else zoomAt(...at(e.clientX, e.clientY), 2.5);
    layout();
  } else lastTap = now;
}
view.addEventListener("pointerup", lift);
view.addEventListener("pointercancel", lift);
view.addEventListener("wheel", (e) => { zoomAt(...at(e.clientX, e.clientY), cam.z * Math.exp(-e.deltaY / 500)); layout(); }, { passive: true });
reset.addEventListener("click", () => { droiddeck.haptic(10); whole(); layout(); });
addEventListener("resize", layout);
show();
