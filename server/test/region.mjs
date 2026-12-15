// 배포본: IP로 동네 자동 지정, 동네 바꾸기, 지역 순위, 지역 요약
import { readFileSync } from "node:fs";
const BASE = "https://pop-grid-server.recognitionor.workers.dev";
const ALL = JSON.parse(readFileSync(new URL("../../design/levels.json", import.meta.url)));
const RG = JSON.parse(readFileSync(new URL("../src/regions.json", import.meta.url)));
const name = k => RG.find(r => r.key === k)?.name ?? `(${k})`;
const a = await (await fetch(BASE + "/register", { method: "POST" })).json();
const q = `id=${a.id}&token=${a.token}`;
console.log("등록 때 자동 동네:", a.region ? name(a.region) : "(없음)");
const d = ALL.puzzle[0];
await fetch(`${BASE}/clear?${q}`, { method: "POST", body: JSON.stringify({ level: d.id, moves: d.sol, ms: 3000 }) });
const busan = RG.find(r => r.name.startsWith("부산")).key;
console.log("바꾸기", JSON.stringify(await (await fetch(`${BASE}/region?${q}`, { method: "POST", body: JSON.stringify({ region: busan }) })).json()), "잘못된 key", (await fetch(`${BASE}/region?${q}`, { method: "POST", body: JSON.stringify({ region: "x" }) })).status);
console.log("내 정보 동네:", name((await (await fetch(`${BASE}/me?${q}`)).json()).region));
const rk = await (await fetch(`${BASE}/rank?${q}&region=${busan}`)).json();
console.log("부산 별 순위", rk.stars.map(x => x.nick + (x.me ? "(나)" : "")).join(", "), "| 내 순위", rk.myStars, "| 전국 별 순위 인원", (await (await fetch(`${BASE}/rank?${q}`)).json()).stars.length);
const rs = await (await fetch(`${BASE}/regions?${q}`)).json();
console.log("지역 요약", rs.list.map(x => `${name(x.key)} ${x.players}명 별${x.stars} 1등 ${x.top}`).join(" / "), "| 내 동네", name(rs.my));
