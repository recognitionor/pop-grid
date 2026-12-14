// 배포된 서버에 가상 플레이어로 실제 시나리오 시험: node test/live.mjs <base>
const BASE = process.argv[2] ?? "https://pop-grid-server.recognitionor.workers.dev";
const WSB = BASE.replace(/^http/, "ws");
const sleep = ms => new Promise(r => setTimeout(r, ms));
async function register() { return (await fetch(BASE + "/register", { method: "POST" })).json(); }
async function me(p) { return (await fetch(`${BASE}/me?id=${p.id}&token=${p.token}`)).json(); }
function open(url) { return new Promise((res, rej) => { const ws = new WebSocket(url); const q = []; let wake = null; ws.onmessage = e => { q.push(JSON.parse(e.data)); wake?.(); }; ws.onopen = () => res({ ws, next: async (pred = () => true, ms = 40000) => { const t0 = Date.now(); for (;;) { const k = q.findIndex(pred); if (k >= 0) return q.splice(k, 1)[0]; if (Date.now() - t0 > ms) throw new Error("timeout waiting"); await new Promise(r => { wake = r; setTimeout(r, 200); }); } } }); ws.onerror = rej; }); }
async function match(p) { const c = await open(`${WSB}/match?id=${p.id}&token=${p.token}`); const m = await c.next(x => x.type === "matched"); c.ws.close(); return m; }
// 한 판 두기: myMove = (state) => cell. stopAfter: 이 수만큼 두고 연결 끊기
async function playRoom(p, room, { stopAfter = 99, idle = false } = {}) {
  const c = await open(`${WSB}/room/${room}?id=${p.id}&token=${p.token}`);
  let s = await c.next(x => x.type === "state" || x.type === "ended" || x.type === "waiting");
  while (s.type === "waiting") s = await c.next(x => x.type === "state");
  const you = s.you; let state = s, mine = 0, moves = [];
  for (;;) {
    if (state.type === "end") return { you, end: state, moves };
    if (state.turn === you && state.left > 0 && !idle) {
      if (mine >= stopAfter) { c.ws.close(); return { you, stopped: true, moves }; }
      const cell = Math.floor(Math.random() * 25); c.ws.send(JSON.stringify({ type: "move", cell })); mine++;
    }
    const m = await c.next(x => x.type === "move" || x.type === "end");
    if (m.type === "move") { moves.push({ by: m.by, auto: m.auto, at: Date.now() }); state = { ...m, type: "state" }; }
    else state = m;
  }
}
const log = (...a) => console.log(...a);
(async () => {
  // 1) 사람 둘
  const [a, b] = await Promise.all([register(), register()]);
  log("등록", a.nick, "/", b.nick);
  const [ma, mb] = await Promise.all([match(a), match(b)]);
  log("매칭", ma.room === mb.room ? "같은 방 ✓" : "다른 방 ✗", "상대:", ma.opp.nick, mb.opp.nick);
  // 차례 아님 거절 확인
  const [ra, rb] = await Promise.all([playRoom(a, ma.room), playRoom(b, mb.room)]);
  log("사람 대전 끝:", ra.end.result, ra.end.me, ":", ra.end.them, "Δ", ra.end.delta, "|", rb.end.result, rb.end.me, ":", rb.end.them, "Δ", rb.end.delta, "| 수", ra.moves.length);
  const pa = await me(a); log("전적 a:", pa.w, pa.l, pa.d, "점수", pa.rating, "최근", pa.recent.length, pa.recent[0]?.opp);
  // 2) 혼자 → AI 채우기 + 재접속
  const c = await register(); const t0 = Date.now(); const mc = await match(c);
  log("AI 채우기까지", ((Date.now() - t0) / 1000).toFixed(1), "초, 상대", mc.opp.nick, mc.opp.rating);
  const part = await playRoom(c, mc.room, { stopAfter: 3 });
  log("3수 두고 끊음", part.stopped ? "✓" : "✗"); await sleep(1500);
  const rc = await playRoom(c, mc.room);
  const gaps = []; for (let k = 1; k < rc.moves.length; k++) if (rc.moves[k].by !== rc.you && rc.moves[k - 1].by === rc.you) gaps.push(rc.moves[k].at - rc.moves[k - 1].at);
  log("재접속 후 끝:", rc.end.result, rc.end.me, ":", rc.end.them, "Δ", rc.end.delta, "| AI 생각 시간(ms)", gaps.slice(0, 6).join(","));
  // 3) 시간 초과: 아무것도 안 두기 (AI 상대) → 내 차례에 15초 뒤 대신 둠
  const d = await register(); const md = await match(d);
  const cd = await open(`${WSB}/room/${md.room}?id=${d.id}&token=${d.token}`);
  const sd = await cd.next(x => x.type === "state");
  const t1 = Date.now(); const mv = await cd.next(x => x.type === "move" && x.by === sd.you, 60000);
  log("시간 초과 대리 수:", mv.auto ? "auto ✓" : "✗", ((Date.now() - t1) / 1000).toFixed(1), "초 (상대 차례 포함)");
  // 차례 아닐 때 두기 → 거절
  if (mv.turn !== sd.you) { cd.ws.send(JSON.stringify({ type: "move", cell: 3 })); const rj = await cd.next(x => x.type === "reject" || x.type === "move", 10000); log("차례 아님:", rj.type === "reject" ? "거절 ✓" : "(상대가 먼저 둠)"); }
  cd.ws.close();
  process.exit(0);
})().catch(e => { console.error("실패", e); process.exit(1); });
