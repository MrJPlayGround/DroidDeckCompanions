"use strict";
// One JSON object per line from the mod: hello, state, img (a PNG in pieces), icon, pos,
// hud, tools, tasks, inv, journal (texts) and kills (its numbers, in the same order).
const $ = (id) => document.getElementById(id);
const view = $("view"), map = $("map"), art = $("art"), you = $("you"), reset = $("reset");

let link = "waiting", state = "menu", area = "", hasMap = false;
let size = { w: 0, h: 0 };                 // the map image, in its own pixels
let cam = { x: 0, y: 0, z: 1 };            // z 1 = the whole area fits; x, y = where the screen's middle is on the image, 0..1
let iconShare = 0.03, pos = null;
let greeted = false, asking = 0;           // no hello after connecting: this page was reloaded mid-link
const parts = {}, icons = {};               // icons: name -> data URL, kept across reconnects
let tab = "map", kills = [];
const data = {}, picked = {}, stale = new Set();   // a tab is only drawn while it is on screen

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
    if (m.id.startsWith("icon:")) {
      const name = m.id.slice(5);
      icons[name] = url;
      document.querySelectorAll("img[data-icon]").forEach((i) => { if (i.dataset.icon === name) i.src = url; });
      return;
    }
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
  pos(m) { pos = m.on ? m : null; place(); chase(); },
  hud: drawHud,
  tools(m) { data.tools = m; fresh("tools"); },
  tasks(m) { data.tasks = m; fresh("tasks"); },
  inv(m) { data.inv = m; fresh("inv"); },
  journal(m) { data.journal = m; fresh("journal"); },
  kills(m) { kills = m.n; fresh("journal"); },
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
  $("hud").hidden = $("tabs").hidden = !playing;
  for (const b of $("tabs").children) {
    b.classList.toggle("on", b.dataset.tab === tab);
    $(b.dataset.tab + "-tab").hidden = !playing || tab !== b.dataset.tab;
  }
  view.hidden = !mapped;
  $("note").hidden = playing && (tab !== "map" || mapped);
  if (mapped && tab === "map") layout(); else reset.hidden = true;
  if (playing && stale.has(tab)) draw();
  let title = area, text = "Drawing the map";
  if (link !== "connected") { title = "Silksong"; text = "Waiting for the game to start"; }
  else if (state === "menu") { title = "Silksong"; text = "Load a save to begin"; }
  else if (state === "nomap") text = "You have no map of this area yet";
  $("title").textContent = title || "Uncharted";
  $("text").textContent = text;
}

$("tabs").addEventListener("click", (e) => {
  const to = e.target.dataset.tab;
  if (!to || to === tab) return;
  droiddeck.haptic(10);
  tab = to; stale.add(to);
  show();
});

function make(tag, props, ...children) {
  const e = Object.assign(document.createElement(tag), props);
  e.append(...children.filter((c) => c !== null && c !== undefined));
  return e;
}

function icon(name, className) {
  const i = make("img", { alt: "", draggable: false, className: className || "" });
  i.dataset.icon = name;
  if (icons[name]) i.src = icons[name];
  return i;
}

function drawHud(m) {
  const [full, empty, blue, geo, shard] = m.art, masks = $("masks"), silk = $("silk");
  const want = [];
  for (let i = 0; i < m.max; i++) want.push(i < m.hp ? full : empty);
  for (let i = 0; i < m.blue; i++) want.push(blue);
  if (masks.dataset.now !== want.join()) { masks.dataset.now = want.join(); masks.replaceChildren(...want.map((n) => icon(n))); }
  const now = [m.silk, m.silkMax, m.cost].join();
  if (silk.dataset.now !== now) {   // white once there is enough for a silk skill
    silk.dataset.now = now;
    silk.replaceChildren(...Array.from({ length: m.silkMax }, (_, i) => make("i", { className: i >= m.silk ? "" : m.silk >= m.cost ? "on ready" : "on" })));
  }
  silk.classList.toggle("broken", m.broken);
  const purse = $("purse").children;
  if (purse[0].dataset.icon !== geo) purse[0].replaceWith(icon(geo));
  if (purse[2].dataset.icon !== shard) purse[2].replaceWith(icon(shard));
  purse[1].textContent = m.geo; purse[3].textContent = m.shards;
  const journal = $("tabs").querySelector("[data-tab=journal]");
  if (journal.hidden === m.journal) {
    journal.hidden = !m.journal;
    if (!m.journal && tab === "journal") { tab = "map"; show(); }
  }
}

// ---- the tabs: tap something to read about it ----

function fresh(name) {
  stale.add(name);
  if (name === tab && !$(name + "-tab").hidden) draw();
}

function draw() {
  stale.delete(tab);
  if (tab === "map" || !data[tab]) return;
  const list = $(tab + "-tab").querySelector(".list"), top = list.scrollTop;
  drawers[tab](list, data[tab]);
  list.scrollTop = top;
}

function pick(id) { droiddeck.haptic(10); picked[tab] = id; draw(); }

function detail(thing, hint, ...more) {
  const box = $(tab + "-tab").querySelector(".detail"), key = thing ? thing.id : "";
  const top = box.dataset.now === key ? box.scrollTop : 0;
  box.dataset.now = key;
  if (thing) box.replaceChildren(...[make("h2", { textContent: thing.name }), ...more, make("p", { textContent: thing.desc })].filter(Boolean));
  else box.replaceChildren(make("p", { className: "hint", textContent: hint }));
  box.scrollTop = top;
}

function small(text) { return text ? make("small", { textContent: text }) : null; }

function cell(thing, className) {
  const b = make("button", { className: className || "" });
  b.setAttribute("aria-label", thing.name || "Not met yet");
  if (thing.icon) b.append(icon(thing.icon)); else b.classList.add("none");
  if (thing.id === picked[tab]) b.classList.add("picked");
  if (thing.on) b.classList.add("on");
  if (thing.n !== undefined) b.append(make("b", { textContent: thing.n }));
  if (thing.icon) b.addEventListener("click", () => pick(thing.id));
  return b;
}

const drawers = {
  tools(list, m) {
    const known = new Map(m.list.map((t) => [t.id, t]));
    const slot = (s) => {
      const t = known.get(s.tool);
      const b = make("button", { className: "slot t" + s.type + (s.locked ? " locked" : "") + (t && t.id === picked.tools ? " picked" : "") }, t ? icon(t.icon) : null);
      b.setAttribute("aria-label", t ? t.name : s.locked ? "Locked slot" : "Empty slot");
      if (t) b.addEventListener("click", () => pick(t.id));
      return b;
    };
    const box = $("crest"), c = m.crest;
    $("extra").replaceChildren(...m.extra.map(slot));
    box.replaceChildren();
    if (c) {
      // Everything in the game's units around the crest's own middle, fitted to the space there is.
      const half = 19, w = box.clientWidth, h = box.clientHeight;
      const xs = c.slots.map((s) => s.x), ys = c.slots.map((s) => s.y);
      const x0 = Math.min(c.x, ...xs), x1 = Math.max(c.x + c.w, ...xs), y0 = Math.min(c.y, ...ys), y1 = Math.max(c.y + c.h, ...ys);
      const k = Math.min((w - 2 * half) / (x1 - x0), (h - 2 * half) / (y1 - y0));
      const ox = w / 2 - k * (x0 + x1) / 2, oy = h / 2 - k * (y0 + y1) / 2;
      const art = icon(c.icon);
      Object.assign(art.style, { left: ox + k * c.x + "px", top: oy + k * c.y + "px", width: k * c.w + "px", height: k * c.h + "px" });
      box.append(art, ...c.slots.map((s) => { const b = slot(s); b.style.left = ox + k * s.x + "px"; b.style.top = oy + k * s.y + "px"; return b; }));
    }
    const groups = [0, 1, 2, 3].map((type) => m.list.filter((t) => t.type === type)).filter((g) => g.length);
    list.replaceChildren(...groups.map((g) => make("div", { className: "grid t" + g[0].type }, ...g.map((t) => cell(t)))),
      ...(m.crests.length ? [make("div", { className: "grid" }, ...m.crests.map((t) => cell(t)))] : []));
    const t = known.get(picked.tools) || m.crests.find((x) => x.id === picked.tools);
    const says = t && [t.on && "Equipped", t.of && t.n + " of " + t.of + " left"].filter(Boolean).join(", ");
    detail(t, m.list.length ? "Tap a tool or a crest to read about it." : "You have not found any tools yet.", small(says));
  },

  tasks(list, m) {
    const count = (t) => t.have === undefined ? "" : t.need === undefined ? String(t.have) : t.have + " / " + t.need;
    const rank = (t) => t.done ? 2 : t.main ? 0 : 1;
    const all = m.list.map((t, i) => [t, i]).sort((a, b) => rank(a[0]) - rank(b[0]) || a[1] - b[1]).map((x) => x[0]);
    list.replaceChildren(...all.map((t) => {
      const type = make("small", { textContent: t.done ? "Completed" : t.ready ? "Ready to hand in" : t.type || "" });
      if (t.color && !t.done) type.style.color = t.color;
      const row = make("button", { className: "task" + (t.done ? " done" : "") + (t.id === picked.tasks ? " picked" : "") }, icon(t.icon), make("div", {}, t.name, type), make("b", { textContent: count(t) }));
      row.addEventListener("click", () => pick(t.id));
      return row;
    }));
    const t = all.find((x) => x.id === picked.tasks) || all.find((x) => !x.done);
    detail(t, all.length ? "Tap a task to read about it." : "You have no tasks yet.", small(t && t.type));
    if (t && t.steps) $("tasks-tab").querySelector(".detail").append(make("div", { className: "steps" }, ...t.steps.map((s) =>
      s.on === undefined ? make("span", {}, icon(s.icon), s.have + " / " + s.need) : icon(s.icon, s.on ? "" : "todo"))));
  },

  inv(list, m) {
    list.replaceChildren(...m.groups.filter((g) => g.length).map((g) => make("div", { className: "grid" + (g[0].big ? " big" : "") }, ...g.map((t) => cell(t)))));
    detail(m.groups.flat().find((t) => t.id === picked.inv), "Tap an item to read about it.");
  },

  journal(list, m) {
    list.replaceChildren(make("div", { className: "grid" }, ...m.list.map((t, i) => cell(t, t.icon && (kills[i] || 0) < t.need ? "short" : ""))));
    const i = m.list.findIndex((t) => t.id === picked.journal), t = m.list[i], n = kills[i] || 0;
    detail(t, m.list.length ? "Tap a creature to read about it." : "Your journal is still empty.", small(t && (n < t.need ? n + " of " + t.need + " defeated" : n + " defeated")));
    if (t && t.notes) $("journal-tab").querySelector(".detail").append(make("p", { className: "notes", textContent: t.notes }));
  },
};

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

// Zoomed in, the map moves along when the player nears an edge, but not for a while after it was touched.
const HANDS_OFF = 4000;
let touched = -HANDS_OFF, chasing = 0;

function follow() {
  chasing = 0;
  if (!pos || cam.z <= 1.01 || view.hidden || $("map-tab").hidden || fingers.size || !size.w) return;
  const wait = touched + HANDS_OFF - performance.now();
  if (wait > 0) { chasing = setTimeout(follow, wait); return; }
  const s = fit() * cam.z, w = size.w * s, h = size.h * s, was = [cam.x, cam.y];
  const past = (d, room) => Math.sign(d) * Math.max(0, Math.abs(d) - room);   // how far outside the middle of the screen
  cam.x += past((pos.x - cam.x) * w, view.clientWidth * 0.22) / w * 0.12;
  cam.y += past((pos.y - cam.y) * h, view.clientHeight * 0.22) / h * 0.12;
  layout();
  if (Math.abs(cam.x - was[0]) * w > 0.2 || Math.abs(cam.y - was[1]) * h > 0.2) chase();
}

function chase() { if (!chasing) chasing = setTimeout(follow, 16); }
function touch() { touched = performance.now(); clearTimeout(chasing); chasing = 0; chase(); }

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
  touch();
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
  touch();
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
view.addEventListener("wheel", (e) => { zoomAt(...at(e.clientX, e.clientY), cam.z * Math.exp(-e.deltaY / 500)); layout(); touch(); }, { passive: true });
reset.addEventListener("click", () => { droiddeck.haptic(10); whole(); layout(); });
addEventListener("resize", () => { layout(); if (tab !== "map") draw(); });
show();
