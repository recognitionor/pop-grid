// 배포본: 동네 우선 매칭 — 같은 동네는 바로, 다른 동네는 4초 뒤
import { readFileSync } from "node:fs";
const BASE = "https://pop-grid-server.recognitionor.workers.dev", WSB = BASE.replace(/^http/, "ws");
const RG = JSON.parse(readFileSync(new URL("../src/regions.json", import.meta.url)));
const key = n => RG.find(r => r.name.startsWith(n)); 
async function player(town) { const p = await (await fetch(BASE + "/register", { method: "POST" })).json(); const r = key(town);
  await fetch(`${BASE}/region?id=${p.id}&token=${p.token}`, { method: "POST", body: JSON.stringify({ region: r.key, lat: r.lat, lon: r.lon }) }); return p; }
function match(p) { const t0 = Date.now(); return new Promise(res => { const ws = new WebSocket(`${WSB}/match?id=${p.id}&token=${p.token}`); ws.onmessage = e => { const m = JSON.parse(e.data); if (m.type === "matched") { ws.close(); res({ room: m.room, opp: m.opp.nick, sec: (Date.now() - t0) / 1000 }); } }; }); }
const [a, b] = await Promise.all([player("제주시"), player("제주시")]);
const [ma, mb] = await Promise.all([match(a), match(b)]);
console.log("같은 동네 둘:", ma.room === mb.room ? "서로 매칭 ✓" : "✗", ma.sec.toFixed(1) + "초");
const [c, d] = await Promise.all([player("제주시"), player("부산")]);
const [mc, md] = await Promise.all([match(c), match(d)]);
console.log("다른 동네 둘:", mc.room === md.room ? "서로 매칭 ✓" : "✗ (AI와 매칭)", mc.sec.toFixed(1) + "초");
process.exit(0);
