// 배포본: 동네 인증 — 위치가 먼 동네는 거절, 가까운 동네는 허용
import { readFileSync } from "node:fs";
const BASE = "https://pop-grid-server.recognitionor.workers.dev";
const RG = JSON.parse(readFileSync(new URL("../src/regions.json", import.meta.url)));
const key = n => RG.find(r => r.name.startsWith(n)).key, name = k => RG.find(r => r.key === k)?.name;
const a = await (await fetch(BASE + "/register", { method: "POST" })).json(); const q = `id=${a.id}&token=${a.token}`;
const set = async body => { const r = await fetch(`${BASE}/region?${q}`, { method: "POST", body: JSON.stringify(body) }); const j = await r.json(); return `${r.status} ${j.ok ? "허용" : j.error}${j.allowed ? " (가능: " + j.allowed.map(name).join(", ") + ")" : ""}`; };
console.log("자동 동네:", name(a.region));
console.log("판교 위치에서 제주시:", await set({ region: key("제주시"), lat: 37.4, lon: 127.11 }));
console.log("판교 위치에서 성남시:", await set({ region: key("성남시"), lat: 37.4, lon: 127.11 }));
console.log("제주 위치에서 제주시:", await set({ region: key("제주시"), lat: 33.5, lon: 126.53 }));
console.log("위치 없이 제주시(IP만):", await set({ region: key("제주시") }));
console.log("위치 없이 IP 동네:", await set({ region: a.region }));
console.log("한국 밖 좌표로 제주시:", await set({ region: key("제주시"), lat: 0, lon: 0 }));
