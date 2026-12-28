// Stands in for DroidDeck on a PC: listens for the mod with DroidDeck's token and size rules, and serves the page.
// Usage: node tools/bridge.js <companion id>, then open http://127.0.0.1:8765/ (counters at /stats, received images in dev/out).
const http = require("http"), net = require("net"), fs = require("fs"), path = require("path");
const id = process.argv[2] || "", home = path.join(__dirname, "..", "companions", id), root = path.join(home, "package");
if (!/^[\w-]+$/.test(id) || !fs.existsSync(path.join(root, "companion.json"))) { console.error("usage: node tools/bridge.js <companion id>"); process.exit(1); }
const manifest = JSON.parse(fs.readFileSync(path.join(root, "companion.json"), "utf8"));
const PORT = +new URL(manifest.link.listen.replace("tcp:", "http:")).port, TOKEN = "dev-token", MAX = 1 << 20;
const parts = {}, out = path.join(home, "dev", "out"); fs.rmSync(out, { recursive: true, force: true }); fs.mkdirSync(out);
let pages = [], mod = null, status = "waiting";
const stats = { lines: 0, biggest: 0, dropped: 0, badToken: 0, types: {} };
const push = (kind, data) => pages.forEach((r) => r.write(`event: ${kind}\ndata: ${JSON.stringify(data)}\n\n`));
const setStatus = (s) => push("status", status = s);
net.createServer((sock) => {
  if (mod || !pages.length) return sock.destroy();   // DroidDeck only listens while the page is open
  mod = sock; let buf = Buffer.alloc(0), trusted = false;
  const timer = setTimeout(() => trusted || sock.destroy(), 3000);
  sock.on("data", (d) => {
    buf = Buffer.concat([buf, d]); let i;
    while ((i = buf.indexOf(10)) >= 0) {
      const line = buf.subarray(0, i).toString(); buf = buf.subarray(i + 1);
      if (!trusted) { if (line !== TOKEN) { stats.badToken++; return sock.destroy(); } trusted = true; setStatus("connected"); continue; }
      stats.lines++; stats.biggest = Math.max(stats.biggest, i);
      if (i > MAX) { stats.dropped++; continue; }
      const m = JSON.parse(line); stats.types[m.t] = (stats.types[m.t] || 0) + 1;
      if (m.t !== "img") stats[m.t] = m;
      if (m.t === "img") { const p = parts[m.id] = m.i ? parts[m.id] : []; p.push(m.d); if (p.length === m.n) fs.writeFileSync(path.join(out, m.id.replace(/[^\w-]+/g, "_") + "-" + m.rev + ".png"), Buffer.from(p.join(""), "base64")); }
      push("line", line);
    }
  });
  sock.on("error", () => {});
  sock.on("close", () => { clearTimeout(timer); mod = null; setStatus("waiting"); });
}).listen(PORT, "127.0.0.1");
const client = `(()=>{const m=[],s=[];const a=window.droiddeck={info:{appId:${manifest.games[0].steam}},onMessage(f){m.push(f)},onStatus(f){s.push(f);f(a.status)},status:"waiting",
send(t){fetch("/send",{method:"POST",body:t});return true},haptic(){}};const e=new EventSource("/events");
e.addEventListener("status",x=>{a.status=JSON.parse(x.data);s.forEach(f=>f(a.status))});e.addEventListener("line",x=>{const l=JSON.parse(x.data);m.forEach(f=>f(l))})})()`;
const types = { ".html": "text/html", ".js": "text/javascript", ".css": "text/css" };
http.createServer((q, r) => {
  if (q.url === "/") return r.writeHead(302, { Location: "/page/index.html" }).end();
  if (q.url === "/droiddeck/bridge.js") return r.writeHead(200, { "Content-Type": "text/javascript" }).end(client);
  if (q.url === "/stats") return r.end(JSON.stringify({ status, ...stats }));
  if (q.url === "/send") { let b = ""; q.on("data", (d) => b += d).on("end", () => { if (mod) mod.write(b + "\n"); r.end(); }); return; }
  if (q.url === "/events") {
    r.writeHead(200, { "Content-Type": "text/event-stream", "Cache-Control": "no-store" });
    pages.push(r); r.write(`event: status\ndata: "${status}"\n\n`);
    q.on("close", () => { pages = pages.filter((p) => p !== r); if (!pages.length && mod) mod.destroy(); });
    return;
  }
  const f = path.join(root, q.url.split("?")[0]);
  if (!f.startsWith(path.join(root, "page")) || !fs.existsSync(f)) return r.writeHead(404).end();
  r.writeHead(200, { "Content-Type": types[path.extname(f)] || "application/octet-stream", "Cache-Control": "no-store" }); r.end(fs.readFileSync(f));
}).listen(8765, "127.0.0.1", () => console.log("http://127.0.0.1:8765/"));
