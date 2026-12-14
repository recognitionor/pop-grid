// 초기 판이 공정성에 주는 영향: 판마다 같은 실력 AI(보통, 실수 15%)끼리 30판 → 선공 승률 분포
import { vsTap, aiMove, newBoard, count, TOTAL_MOVES } from "../src/rules.js";
let s = 12345; const rand = () => (s = (s * 16807) % 2147483647) / 2147483647;
function firstRate(b0, games) {
  let w = 0;
  for (let g = 0; g < games; g++) {
    const v = b0.v.slice(), own = b0.own.slice(); let turn = 1;
    for (let m = 0; m < TOTAL_MOVES; m++) { const left = TOTAL_MOVES - m; vsTap(v, own, aiMove(v, own, turn, left, 2, rand, 0.15), turn, left === 1); turn = 3 - turn; }
    const d = count(own, 1) - count(own, 2); w += d > 0 ? 1 : d === 0 ? 0.5 : 0;
  }
  return w / games;
}
const B = 300, G = 30, rates = [];
for (let i = 0; i < B; i++) rates.push(firstRate(newBoard(rand), G));
const mean = rates.reduce((a, b) => a + b) / B;
const sd = Math.sqrt(rates.reduce((a, b) => a + (b - mean) ** 2, 0) / B);
const bin = (lo, hi) => rates.filter(r => r >= lo && r < hi).length;
console.log("평균 선공 승률", (mean * 100).toFixed(1) + "%", "판별 표준편차", (sd * 100).toFixed(1) + "%p", "(같은 승률 50%인 판을 30번 돌릴 때 생기는 우연 편차는 약 9%p)");
console.log("선공 승률 <30%:", bin(0, .3), "| 30~40:", bin(.3, .4), "| 40~60:", bin(.4, .6), "| 60~70:", bin(.6, .7), "| >=70%:", bin(.7, 1.01), "/", B, "판");
