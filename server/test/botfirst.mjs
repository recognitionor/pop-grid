const BASE = "https://pop-grid-server.recognitionor.workers.dev", WSB = BASE.replace(/^http/, "ws");
const p = await (await fetch(BASE + "/register", { method: "POST" })).json();
const lob = new WebSocket(`${WSB}/match?id=${p.id}&token=${p.token}`);
const room = await new Promise(r => lob.onmessage = e => { const m = JSON.parse(e.data); if (m.type === "matched") r(m.room); });
const t0 = Date.now();
for (let tries = 0; tries < 4; tries++) {
  const ws = new WebSocket(`${WSB}/room/${room}?id=${p.id}&token=${p.token}`);
  let first = null;
  ws.onmessage = e => { const m = JSON.parse(e.data); console.log(((Date.now() - t0) / 1000).toFixed(1), m.type, "you", m.you, "turn", m.turn, "left", m.left, "by", m.by, m.auto ? "auto" : ""); first ??= m; };
  await new Promise(r => setTimeout(r, 9000));
  if (first && first.you !== first.turn) { await new Promise(r => setTimeout(r, 14000)); ws.close(); process.exit(0); }
  ws.close(); console.log("내가 선공이라 다시"); break;
}
process.exit(0);
