// design/levels.json 독립 검산: 페이지 JS 엔진으로 (1) 저장된 정답이 정확히 마지막 수에 목표 달성 (2) par-1수 이하 해법 없음 (BFS) (3) next 일치
// node verify/checklevels.js [design/levels.json]
const fs = require("fs");
const h = fs.readFileSync(__dirname + "/../public/index.html", "utf8");
global.window = {}; eval(h.match(/<script id="engine">([\s\S]*?)<\/script>/)[1]); const E = window.E;
const L = JSON.parse(fs.readFileSync(process.argv[2] || __dirname + "/../design/levels.json", "utf8"));
const st = d => { const s = E.mk(d.N); s.v = d.v.slice(); s.ice = d.ice.slice(); s.wall = d.wall.slice(); return s; };
const key = s => s.v.join("") + s.ice.join("");
// BFS: depth 이하로 목표에 도달 가능한가 (rescue면 goalTap 탭이 마지막 수)
function reachable(s0, depth, T, cap = 4e6) {
  let frontier = [s0], seen = new Set([key(s0)]);
  for (let d = 1; d <= depth; d++) {
    const nx = [];
    for (const s of frontier) for (let i = 0; i < s.v.length; i++) {
      if (s.wall[i]) continue;
      if (T) { if (E.goalTap(s, i, T)) return d; }
      const c = E.clone(s); E.tap(c, i);
      if (!T && E.cleared(c)) return d;
      const k = key(c); if (seen.has(k)) continue; seen.add(k); nx.push(c);
      if (seen.size > cap) return null;
    }
    frontier = nx;
  }
  return -1;
}
let bad = 0, skipped = 0, n = 0, nextUnk = 0;
for (const [mode, list] of [["puzzle", L.puzzle], ["rescue", L.rescue]]) for (const d of list) {
  n++; const T = mode === "rescue" ? d.T : null; const errs = [];
  // (1) 정답 재생
  let s = st(d);
  d.sol.forEach((i, k) => {
    const last = k === d.sol.length - 1;
    if (s.wall[i]) errs.push("벽을 누름");
    if (T) { const g = E.goalTap(s, i, T); if (g !== last) errs.push(`${k + 1}수째 goalTap=${g}`); }
    E.tap(s, i);
    if (!T && E.cleared(s) !== last) errs.push(`${k + 1}수째 cleared=${E.cleared(s)}`);
  });
  if (d.sol.length !== d.par) errs.push("정답 길이≠par");
  // (2) 더 짧은 해법 없음
  const r = reachable(st(d), d.par - 1, T);
  if (r === null) skipped++; else if (r !== -1) errs.push(`${r}수 해법 존재`);
  // (3) next: 엔진의 nextLen으로 (탐색량 제한 안에서)
  const ex = d.N === 5 ? 2 : 3; const nx = T ? E.nextLenM(st(d), T, d.par, ex, 3e6) : E.nextLen(st(d), d.par, ex, 3e6);
  const want = d.next > 0 ? d.next : null;
  if (nx !== null && nx !== want) errs.push(`next 엔진=${nx} 데이터=${d.next}`);
  if (nx === null && want !== null) nextUnk++; // 탐색량 초과: 이 판은 C 결과만으로 확인됨
  if (errs.length) { bad++; console.log(d.id, errs.join(", ")); }
}
console.log(`검산 ${n}개: 오류 ${bad}, 최소성 BFS 생략 ${skipped}, next 탐색량 초과로 미확인 ${nextUnk}`);
process.exit(bad ? 1 : 0);
