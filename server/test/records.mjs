// 배포본: 기록 검증·최다 수 기록·랭킹
import { readFileSync } from "node:fs";
const BASE = "https://pop-grid-server.recognitionor.workers.dev";
const ALL = JSON.parse(readFileSync(new URL("../../design/levels.json", import.meta.url)));
const d = ALL.puzzle[0], d2 = ALL.puzzle[1];
const reg = async () => (await fetch(BASE + "/register", { method: "POST" })).json();
const post = async (p, level, moves) => { const r = await fetch(`${BASE}/clear?id=${p.id}&token=${p.token}`, { method: "POST", body: JSON.stringify({ level, moves }) }); return [r.status, await r.json()]; };
const a = await reg(), b = await reg();
console.log("정답 제출", JSON.stringify(await post(a, d.id, d.sol)));
console.log("가짜 제출(수 부풀리기)", JSON.stringify(await post(a, d.id, [...d.sol, 0, 0, 0])));
console.log("없는 레벨", (await post(a, "zzz", [1]))[0], "인증 없음", (await fetch(BASE + "/clear?id=x&token=y", { method: "POST", body: "{}" })).status);
console.log("b가 2판 정답", JSON.stringify(await post(b, d2.id, d2.sol)));
const rec = await (await fetch(`${BASE}/records?id=${a.id}&token=${a.token}`)).json();
console.log("기록 수", rec.list.length, "내 것", rec.list.filter(x => x.mine).length);
const rk = await (await fetch(`${BASE}/rank?id=${a.id}&token=${a.token}`)).json();
console.log("랭킹", JSON.stringify(rk).slice(0, 600));
