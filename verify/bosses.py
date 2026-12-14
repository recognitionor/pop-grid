#!/usr/bin/env python3
"""장마다 보스(별 구출) 한 판 고르기 → 게임 내장 목록 + 서버 검증용 레벨 데이터.
보스 난이도 = 그 장 일반 판 난이도의 중간값에 가장 가까운 별 구출 판 (10번째 판이 정점이라 보스는 그보다 쉽게). 남는 별 구출 판은 보관."""
import json, os
H = os.path.dirname(os.path.abspath(__file__)); R = os.path.join(H, "..")
L = json.load(open(os.path.join(R, "design", "levels.json")))
pz, rs = L["puzzle"], L["rescue"]
used, bosses = set(), []
for c in range(len(pz) // 10):
    ch = pz[c * 10:(c + 1) * 10]
    bits = sorted(d["metrics"]["bits"] for d in ch); mid = (bits[4] + bits[5]) / 2
    maxN = max(d["N"] for d in ch)
    cand = [r for r in rs if r["id"] not in used and (c >= 8 or r["N"] <= max(maxN, 3 if c < 2 else 4))]
    if c == 0: cand = [r for r in cand if len(r["T"]) == 1]          # 첫 보스는 별 1칸으로 규칙 소개
    b = min(cand, key=lambda r: abs(r["metrics"]["bits"] - mid))
    used.add(b["id"]); bosses.append(b)
    print(f"{c+1:2d}장 중간 {mid:5.1f} → 보스 bits {b['metrics']['bits']:5.1f} {b['N']}x{b['N']} 별{len(b['T'])} par {b['par']}")
json.dump({"bosses": [b["id"] for b in bosses]}, open(os.path.join(R, "unity/Assets/PopGrid/Resources/Levels/bosses.json"), "w"))
keep = ("N", "v", "ice", "wall", "T", "par", "next")
srv = {}
for c, b in enumerate(bosses):
    for d in pz[c * 10:(c + 1) * 10] + [b]: srv[d["id"]] = {k: d[k] for k in keep if k in d}
json.dump(srv, open(os.path.join(R, "server/src/levels.json"), "w"), separators=(",", ":"))
json.dump({"about": "장별 보스로 쓴 별 구출 판 id (나머지는 보관, 일반 스테이지를 늘릴 때 꺼내 씀)", "bosses": [b["id"] for b in bosses], "reserve": [r["id"] for r in rs if r["id"] not in used]}, open(os.path.join(R, "design/bosses.json"), "w"), indent=1, ensure_ascii=False)
print("서버 레벨", len(srv), "보관", len(rs) - len(used))
