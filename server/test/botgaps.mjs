// AI 상대와 끝까지 두며 AI가 두기까지 걸린 시간 측정 (6초 넘으면 문제)
const BASE = "https://pop-grid-server.recognitionor.workers.dev", WSB = BASE.replace(/^http/, "ws");
async function one() {
  const p = await (await fetch(BASE + "/register", { method: "POST" })).json();
  const lob = new WebSocket(`${WSB}/match?id=${p.id}&token=${p.token}`);
  const room = await new Promise(r => lob.onmessage = e => { const m = JSON.parse(e.data); if (m.type === "matched") r(m.room); });
  const ws = new WebSocket(`${WSB}/room/${room}?id=${p.id}&token=${p.token}`);
  let you = 0, last = Date.now(); const gaps = [];
  return new Promise(res => {
    ws.onmessage = e => {
      const m = JSON.parse(e.data);
      if (m.you) you = m.you;
      if (m.type === "move" && m.by !== you) { gaps.push(Date.now() - last); }
      if (m.type === "end") { ws.close(); res({ gaps, result: m.result }); return; }
      const turn = m.turn;
      if ((m.type === "state" || m.type === "move") && turn) {
        last = Date.now();
        if (turn === you) setTimeout(() => ws.send(JSON.stringify({ type: "move", cell: Math.floor(Math.random() * 25) })), 300);
      }
    };
  });
}
const all = [];
const rs = await Promise.all([one(), one(), one()]);
for (const r of rs) { all.push(...r.gaps); console.log(r.result, "AI 시간(ms)", r.gaps.map(x => Math.round(x)).join(",")); }
console.log("최대", Math.max(...all), "ms / 평균", Math.round(all.reduce((a, b) => a + b, 0) / all.length), "ms");
process.exit(0);
