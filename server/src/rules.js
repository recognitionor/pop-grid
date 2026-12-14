// 대전 규칙 + 컴퓨터 (design/RULES.md 4절). 웹 엔진(public/index.html)과 Unity Core와 같은 결과를 내야 함 → test/golden.test.mjs
// 판: 5×5, v = 칸 값(0~3), own = 땅 주인(0 중립, 1, 2)
export const N = 5, NC = 25, TOTAL_MOVES = 20;
const OFF = [[0, 0, 3], [-1, 0, 2], [1, 0, 2], [0, -1, 2], [0, 1, 2], [-1, -1, 1], [-1, 1, 1], [1, -1, 1], [1, 1, 1]];
const TG = [];
for (let i = 0; i < NC; i++) {
  const r = (i / N) | 0, c = i % N, o = [];
  for (const [dr, dc, a] of OFF) { const rr = r + dr, cc = c + dc; if (rr >= 0 && rr < N && cc >= 0 && cc < N) o.push([rr * N + cc, a]); }
  TG.push(o);
}

/** 탭: 누른 칸 +3, 상하좌우 +2, 대각선 +1. 3 넘으면 0. 반환 = 터진 칸 (엔진과 같은 순서) */
export function tap(v, i) {
  const p = [];
  for (const [t, a] of TG[i]) { const nv = v[t] + a; if (nv > 3) { v[t] = 0; p.push(t); } else v[t] = nv; }
  return p;
}
/** 대전 탭: 터진 칸은 p의 땅. last(마지막 수)면 상대 땅이 터질 때 중립. */
export function vsTap(v, own, i, p, last) {
  const got = tap(v, i);
  for (const t of got) { if (last && own[t] === 3 - p) own[t] = 0; else own[t] = p; }
  return got;
}
export const count = (own, p) => own.reduce((n, o) => n + (o === p ? 1 : 0), 0);
const diff = (own, p) => { let d = 0; for (const o of own) d += (o === p) - (o === 3 - p); return d; };

export function newBoard(rand = Math.random) {
  const v = new Array(NC); for (let i = 0; i < NC; i++) v[i] = Math.floor(rand() * 3);
  return { v, own: new Array(NC).fill(0) };
}

// ---- 컴퓨터 ----
function ab(v, own, left, d, q, p, a, b) {
  if (!d || !left) return diff(own, p);
  const me = q === p; let best = me ? -999 : 999;
  for (let i = 0; i < NC; i++) {
    const v2 = v.slice(), o2 = own.slice(); vsTap(v2, o2, i, q, left === 1);
    const s = ab(v2, o2, left - 1, d - 1, 3 - q, p, a, b);
    if (me) { if (s > best) best = s; if (best > a) a = best; } else { if (s < best) best = s; if (best < b) b = best; }
    if (a >= b) break;
  }
  return best;
}
/**
 * 컴퓨터 수. level: 1 쉬움(40% 아무 칸 + 탐욕) / 2 보통(2수 앞, 되받기 손실 0.7) / 3 어려움(3수 미니맥스).
 * slip: 이 확률로 일부러 덜 좋은 수 (사람 같은 실수).
 */
export function aiMove(v, own, p, left, level, rand = Math.random, slip = 0) {
  const last = left === 1;
  if (level === 1 && rand() < 0.4) return Math.floor(rand() * NC);
  const scored = [];
  for (let i = 0; i < NC; i++) {
    const v2 = v.slice(), o2 = own.slice(); vsTap(v2, o2, i, p, last);
    const d = diff(o2, p); let sc = d;
    if (level === 2) {
      let worst = 0;
      if (left > 1) {
        const l2 = left === 2;
        for (let j = 0; j < NC; j++) { const v3 = v2.slice(), o3 = o2.slice(); vsTap(v3, o3, j, 3 - p, l2); const loss = d - diff(o3, p); if (loss > worst) worst = loss; }
      }
      sc = d - 0.7 * worst;
    } else if (level === 3) sc = ab(v2, o2, left - 1, 2, 3 - p, p, -999, 999);
    scored.push([sc + rand() * 0.1, i]);
  }
  scored.sort((x, y) => y[0] - x[0]);
  if (slip > 0 && rand() < slip) return scored[Math.min(scored.length - 1, 1 + Math.floor(rand() * 4))][1];   // 2~5번째로 좋은 수
  return scored[0][1];
}

// ---- 닉네임 (자유 입력 없음 → 관리할 게 없음) ----
const ADJ = ["졸린", "신난", "반짝이는", "말랑한", "용감한", "수줍은", "배고픈", "느긋한", "씩씩한", "보송한", "재빠른", "꼼꼼한", "행복한", "엉뚱한", "다정한", "튼튼한"];
const ANI = ["올챙이", "개구리", "소금쟁이", "잠자리", "물방개", "송사리", "달팽이", "오리", "거북이", "수달", "왜가리", "가재", "연꽃", "물총새", "도롱뇽", "청개구리"];
export function nickname(rand = Math.random) {
  return `${ADJ[Math.floor(rand() * ADJ.length)]} ${ANI[Math.floor(rand() * ANI.length)]} ${100 + Math.floor(rand() * 900)}`;
}

// ---- 점수 (Elo) ----
export function eloDelta(r, ro, score, games) {
  const k = games < 10 ? 40 : 28;
  const e = 1 / (1 + Math.pow(10, (ro - r) / 400));
  return Math.round(k * (score - e));
}

// ---- 퍼즐 기록 검증: 보낸 수 순서를 그대로 다시 둬 봄 (벽·얼음 포함, 판 크기 자유) ----
const OFFS = [[0, 0, 3], [-1, 0, 2], [1, 0, 2], [0, -1, 2], [0, 1, 2], [-1, -1, 1], [-1, 1, 1], [1, -1, 1], [1, 1, 1]];
/** 반환: 유효하면 받은 별 개수(1~3), 아니면 0. 마지막 수에 정확히 끝나야 하고 그 전에 끝나면 안 됨. */
export function replay(L, moves) { return replayDetail(L, moves).stars; }
/** 별 개수와 마지막 탭에 터진 칸 수 (9 = 안쪽 칸에서 한 방 마무리) */
export function replayDetail(L, moves) {
  let lastPops = 0; const N = L.N, nc = N * N, v = L.v.slice(), ice = L.ice.slice(), wall = L.wall, T = L.T;
  if (!Array.isArray(moves) || moves.length < 1 || moves.length > 3000) return { stars: 0, pops: 0 };
  for (let k = 0; k < moves.length; k++) {
    const i = moves[k]; if (!Number.isInteger(i) || i < 0 || i >= nc || wall[i]) return { stars: 0, pops: 0 };
    const r = (i / N) | 0, c = i % N, popped = []; lastPops = 0;
    for (const [dr, dc, a] of OFFS) {
      const rr = r + dr, cc = c + dc; if (rr < 0 || rr >= N || cc < 0 || cc >= N) continue;
      const t = rr * N + cc; if (wall[t]) continue;
      const nv = v[t] + a; if (nv > 3) { v[t] = 0; ice[t] = 0; popped.push(t); } else v[t] = nv;
    }
    const last = k === moves.length - 1;
    const done = T && T.length ? (popped.length === T.length && popped.every(t => T.includes(t))) : (v.every(x => !x) && ice.every(x => !x));
    if (done !== last) return { stars: 0, pops: 0 };
    lastPops = popped.length;
  }
  const u = moves.length;
  return { stars: u <= L.par ? 3 : L.next <= 0 ? 2 : u <= L.next ? 2 : 1, pops: lastPops };
}
