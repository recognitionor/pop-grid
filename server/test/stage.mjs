// 배포본: 스테이지 랭킹(최소 수+시간 / 최다 수), 9칸 마무리
import { readFileSync } from "node:fs";
const BASE = "https://pop-grid-server.recognitionor.workers.dev";
const ALL = JSON.parse(readFileSync(new URL("../../design/levels.json", import.meta.url)));
const d = ALL.puzzle[4];   // 3×3
const reg = async () => (await fetch(BASE + "/register", { method: "POST" })).json();
const post = async (p, moves, ms) => (await fetch(`${BASE}/clear?id=${p.id}&token=${p.token}`, { method: "POST", body: JSON.stringify({ level: d.id, moves, ms }) })).json();
const [a, b, c] = [await reg(), await reg(), await reg()];
const ra = await post(a, d.sol, 9000), rb = await post(b, d.sol, 4000), rc = await post(c, d.sol, 1);
console.log("a(9초) 순위", ra.bestRank, "| b(4초) 순위", rb.bestRank, "| c(0.001초 주장) 순위", rc.bestRank, "터진 칸", ra.pops, "9칸", ra.nine);
const st = await (await fetch(`${BASE}/stage?level=${d.id}&id=${a.id}&token=${a.token}`)).json();
console.log("최소 수 부문", st.best.map(x => `${x.nick.split(" ")[1]} ${x.value}수 ${x.extra}${x.me ? "(나)" : ""}`).join(" / "), "| 내 순위", st.myBest);
console.log("최다 수 부문", st.most.map(x => `${x.value}수`).join(","), "| 내 순위", st.myMost);
