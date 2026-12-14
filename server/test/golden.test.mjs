// 서버 규칙이 웹 엔진 골든 벡터(대전 120개)와 같은지 + 컴퓨터 강도 순서
import { readFileSync } from "node:fs";
import { test } from "node:test";
import assert from "node:assert/strict";
import { vsTap, aiMove, newBoard, count, TOTAL_MOVES, eloDelta, nickname, replay, replayDetail } from "../src/rules.js";
const G = JSON.parse(readFileSync(new URL("../../design/golden.json", import.meta.url)));

test("대전 탭 120개가 웹 엔진과 같음", () => {
  assert.equal(G.battle.length, 120);
  for (const c of G.battle) {
    const v = c.in.v.slice(), own = c.in.own.slice();
    const got = vsTap(v, own, c.tap, c.player, c.last);
    assert.deepEqual(v, c.out.v); assert.deepEqual(own, c.out.own);
    assert.deepEqual(got.slice().sort((a, b) => a - b), c.popped);
  }
});

function play(lvA, lvB, games, seed) {
  let s = seed; const rand = () => (s = (s * 16807) % 2147483647) / 2147483647;
  let w = 0;
  for (let g = 0; g < games; g++) for (const aFirst of [true, false]) {
    const { v, own } = newBoard(rand); let turn = 1;
    for (let m = 0; m < TOTAL_MOVES; m++) {
      const left = TOTAL_MOVES - m, aTurn = (turn === 1) === aFirst;
      const i = aiMove(v, own, turn, left, aTurn ? lvA : lvB, rand);
      vsTap(v, own, i, turn, left === 1); turn = 3 - turn;
    }
    const a = aFirst ? 1 : 2, d = count(own, a) - count(own, 3 - a);
    w += d > 0 ? 1 : d === 0 ? 0.5 : 0;
  }
  return w / (games * 2);
}
test("컴퓨터 강도: 보통 > 쉬움, 어려움 > 보통", () => {
  assert.ok(play(2, 1, 40, 7) > 0.85);
  assert.ok(play(3, 2, 20, 9) > 0.8);
});
test("Elo / 닉네임", () => {
  assert.ok(eloDelta(1000, 1000, 1, 20) > 0 && eloDelta(1000, 1000, 0, 20) < 0 && eloDelta(1000, 1000, 0.5, 20) === 0);
  assert.match(nickname(), /^\S+ \S+ \d{3}$/);
});

test("퍼즐 기록 검증: 저장된 정답은 별 3개, 틀린 순서·중간에 끝나는 순서는 거절", () => {
  const LV = JSON.parse(readFileSync(new URL("../src/levels.json", import.meta.url)));
  const ALL = JSON.parse(readFileSync(new URL("../../design/levels.json", import.meta.url)));
  const sol = Object.fromEntries([...ALL.puzzle, ...ALL.rescue].map(d => [d.id, d.sol]));
  let n = 0;
  for (const [id, L] of Object.entries(LV)) {
    n++; assert.equal(replay(L, sol[id]), 3, id);
    assert.equal(replay(L, sol[id].slice(0, -1)), 0, id + " 덜 둠");
    assert.equal(replay(L, [...sol[id], sol[id][0]]), 0, id + " 끝난 뒤 더 둠");
    assert.equal(replay(L, []), 0); assert.equal(replay(L, [999]), 0);
  }
  assert.equal(n, 220);
});

test("마지막 탭에 터진 칸 수: 벽 없는 판은 누른 자리에 따라 4·6·9", () => {
  const z = n => new Array(n).fill(0);
  const L = (v) => ({ N: 3, v, ice: z(9), wall: z(9), par: 1, next: -1 });
  assert.deepEqual(replayDetail(L([3, 2, 3, 2, 1, 2, 3, 2, 3]), [4]), { stars: 3, pops: 9 });
  assert.equal(replayDetail(L([1, 2, 0, 2, 3, 0, 0, 0, 0]), [0]).pops, 4);
  assert.equal(replayDetail(L([2, 1, 2, 3, 2, 3, 0, 0, 0]), [1]).pops, 6);
});
