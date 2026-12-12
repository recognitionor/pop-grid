#!/usr/bin/env python3
"""4x4 최소 수 표(dist4.c 결과)로 levels.json의 벽 없는 4x4 판을 독립 검산.
얼음 없는 판: 표의 값 == par 이어야 함. 얼음 있는 판: 표의 값 <= par (얼음은 터뜨릴 일만 늘림).
python3 verify/d4check.py /경로/dist4.bin [design/levels.json]"""
import sys, json, mmap, os
H = os.path.dirname(os.path.abspath(__file__))
f = open(sys.argv[1], "rb"); T = mmap.mmap(f.fileno(), 0, access=mmap.ACCESS_READ)
L = json.load(open(sys.argv[2] if len(sys.argv) > 2 else os.path.join(H, "..", "design", "levels.json")))
def dist(v):
    s = 0
    for k, x in enumerate(v): s |= x << (2 * k)
    b = T[s >> 1]; return (b >> 4) if s & 1 else (b & 15)
n = bad = 0
for d in L["puzzle"]:
    if d["N"] != 4 or any(d["wall"]): continue
    n += 1; t = dist(d["v"]); ice = any(d["ice"])
    if (not ice and t != d["par"]) or (ice and t > d["par"]):
        bad += 1; print(d["id"], d["stage"], "표", t, "데이터 par", d["par"], "얼음" if ice else "")
print(f"4x4 표 검산 {n}판: 불일치 {bad}")
sys.exit(1 if bad else 0)
