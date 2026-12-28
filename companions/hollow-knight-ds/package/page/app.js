"use strict";
// One JSON object per line from the mod: hello, state, img (a PNG in pieces), icon, pos, hud, charms, inv,
// journal (texts) and kills (its numbers, in the same order).
const $ = (id) => document.getElementById(id);
const view = $("view"), map = $("map"), art = $("art"), you = $("you"), reset = $("reset");

let link = "waiting", state = "menu", area = "", hasMap = false;
let size = { w: 0, h: 0 };                 // the map image, in its own pixels
let cam = { x: 0, y: 0, z: 1 };            // z 1 = the whole area fits; x, y = where the screen's middle is on the image, 0..1
let iconShare = 0.03, pos = null;
let greeted = false, asking = 0;           // no hello after connecting: this page was reloaded mid-link
const parts = {}, icons = {};               // icons: name -> data URL, kept across reconnects
let tab = "map", charms = null, inv = null, journal = null, kills = [];
const picked = { charms: null, inv: null, journal: null };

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
  charms(m) { charms = m; drawCharms(); },
  inv(m) { inv = m; drawItems(); },
  journal(m) { journal = m; drawJournal(); },
  kills(m) { kills = m.n; drawJournal(); },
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
  $("map-tab").hidden = !playing || tab !== "map";
  $("charms-tab").hidden = !playing || tab !== "charms";
  $("inv-tab").hidden = !playing || tab !== "inv";
  $("journal-tab").hidden = !playing || tab !== "journal";
  for (const b of $("tabs").children) b.classList.toggle("on", b.dataset.tab === tab);
  view.hidden = !mapped;
  $("note").hidden = playing && (tab !== "map" || mapped);
  if (mapped && tab === "map") layout(); else reset.hidden = true;
  let title = area, text = "Drawing the map";
  if (link !== "connected") { title = "Hollow Knight"; text = "Waiting for the game to start"; }
  else if (state === "menu") { title = "Hollow Knight"; text = "Load a save to begin"; }
  else if (state === "nomap") text = "You have no map of this area yet";
  $("title").textContent = title || "Uncharted";
  $("text").textContent = text;
}

$("tabs").addEventListener("click", (e) => {
  const to = e.target.dataset.tab;
  if (!to || to === tab) return;
  droiddeck.haptic(10);
  tab = to;
  show();
  if (tab === "journal") drawJournal();
});

function icon(name) {
  const i = new Image();
  i.alt = ""; i.draggable = false; i.dataset.icon = name;
  if (icons[name]) i.src = icons[name];
  return i;
}

function drawHud(m) {
  const [full, empty, blue, geo] = m.art, masks = $("masks");
  const want = [];
  for (let i = 0; i < m.max; i++) want.push(i >= m.hp ? empty : m.joni ? blue : full);
  for (let i = 0; i < m.blue; i++) want.push(blue);
  if (masks.dataset.now !== want.join()) { masks.dataset.now = want.join(); masks.replaceChildren(...want.map(icon)); }
  $("soul").firstChild.style.height = Math.min(100, 100 * m.soul / Math.max(1, m.soulMax)) + "%";
  const spare = $("spare"), n = Math.round(m.spareMax / 33);
  while (spare.children.length > n) spare.lastChild.remove();
  while (spare.children.length < n) spare.append(Object.assign(document.createElement("span"), { innerHTML: "<i></i>" }));
  [...spare.children].forEach((v, i) => { v.firstChild.style.height = Math.max(0, Math.min(1, m.spare / 33 - i)) * 100 + "%"; });
  const coin = $("geo").firstChild;
  if (coin.dataset.icon !== geo) coin.replaceWith(icon(geo));
  $("geo").lastChild.textContent = m.geo;
  const book = $("tabs").querySelector("[data-tab=journal]");
  if (book.hidden === m.journal) {
    book.hidden = !m.journal;
    if (!m.journal && tab === "journal") { tab = "map"; show(); }
  }
}

// ---- charms, inventory and journal: tap one to read about it ----

function detail(pane, thing, hint) {
  const box = $(pane + "-tab").querySelector(".detail"), h = box.querySelector("h2");
  const key = JSON.stringify(thing || hint);
  if (box.dataset.now === key) return;
  box.dataset.now = key;
  h.textContent = thing ? thing.name : "";
  box.querySelectorAll(".notes").forEach((p) => p.remove());
  if (thing && thing.cost !== undefined) for (let i = 0; i < thing.cost; i++) h.append(icon(charms.pip));
  if (thing && thing.on) h.append(Object.assign(document.createElement("small"), { textContent: "Equipped" }));
  if (thing && thing.left !== undefined) h.append(Object.assign(document.createElement("small"), { textContent: thing.left + " more for the Hunter's notes" }));
  box.querySelector("p").textContent = thing ? thing.desc : hint;
  if (thing && thing.notes) box.append(Object.assign(document.createElement("p"), { className: "notes", textContent: thing.notes }));
  box.scrollTop = 0;
}

function slot(pane, thing, redraw) {
  const b = document.createElement("button");
  b.setAttribute("aria-label", thing.name || "Not found yet");
  if (thing.icon) b.append(icon(thing.icon)); else b.className = "none";
  if (thing.id === picked[pane]) b.classList.add("picked");
  if (thing.on) b.classList.add("on");
  if (thing.left) b.classList.add("short");
  if (thing.n !== undefined) b.append(Object.assign(document.createElement("b"), { textContent: thing.n }));
  if (thing.icon) b.addEventListener("click", () => { droiddeck.haptic(10); picked[pane] = thing.id; redraw(); });
  return b;
}

function drawCharms() {
  const rows = [];
  for (let i = 0; i < charms.list.length; i += 10) {
    const row = document.createElement("div");
    row.append(...charms.list.slice(i, i + 10).map((c) => slot("charms", c, drawCharms)));
    rows.push(row);
  }
  $("charms").replaceChildren(...rows);
  const notches = [Object.assign(document.createElement("span"), { textContent: "Notches" })];
  for (let i = 0; i < Math.max(charms.slots, charms.used); i++) {
    const p = icon(charms.pip);
    if (i >= charms.used) p.className = "free";
    notches.push(p);
  }
  if (charms.over) notches.push(Object.assign(document.createElement("span"), { className: "over", textContent: "Overcharmed" }));
  $("notches").replaceChildren(...notches);
  const found = charms.list.filter((c) => c.icon);
  detail("charms", found.find((c) => c.id === picked.charms), found.length ? "Tap a charm to read about it." : "You have not found any charms yet.");
}

function drawItems() {
  const box = $("items"), top = box.scrollTop;
  box.replaceChildren(...inv.groups.filter((g) => g.length).map((g) => {
    const row = document.createElement("div");
    row.append(...g.map((t) => slot("inv", t, drawItems)));
    return row;
  }));
  box.scrollTop = top;
  detail("inv", inv.groups.flat().find((t) => t.id === picked.inv), "Tap an item to read about it.");
}

function drawJournal() {   // up to 170 pictures, so only while it is on screen
  if (!journal || $("journal-tab").hidden) return;
  const box = $("creatures"), top = box.scrollTop;
  const all = journal.list.map((t, i) => kills[i] > 0 ? { ...t, left: kills[i] } : t), row = document.createElement("div");
  row.append(...all.map((t) => slot("journal", t, drawJournal)));
  box.replaceChildren(row);
  box.scrollTop = top;
  detail("journal", all.find((t) => t.id === picked.journal), all.length ? "Tap a creature to read about it." : "Your journal is still empty.");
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
addEventListener("resize", layout);
show();
