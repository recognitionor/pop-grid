#!/usr/bin/env python3
"""얼음 있는 벽 없는 4x4 판의 최소 수 독립 검산: 4x4 최소 수 표(값만 본 정확한 거리)를 하한으로 쓰는 깊이 우선 탐색.
par-1 수 이하로 (값 0 + 얼음 없음)에 도달할 수 없으면 par가 최소임을 확인.
python3 verify/d4ice.py /경로/dist4.bin id1 id2 ..."""
import sys, json, mmap, os
f = open(sys.argv[1], "rb"); T = mmap.mmap(f.fileno(), 0, access=mmap.ACCESS_READ)
H = os.path.dirname(os.path.abspath(__file__))
L = json.load(open(os.path.join(H, "..", "design", "levels.json")))
OFF = [(0,0,3),(-1,0,2),(1,0,2),(0,-1,2),(0,1,2),(-1,-1,1),(-1,1,1),(1,-1,1),(1,1,1)]
TG = [[(r2*4+c2, a) for dr,dc,a in OFF for r2,c2 in [((i//4)+dr,(i%4)+dc)] if 0<=r2<4 and 0<=c2<4] for i in range(16)]
def dist(s): b = T[s >> 1]; return (b >> 4) if s & 1 else (b & 15)
def tap(s, ice, i):
    for t, a in TG[i]:
        v = (s >> (2*t)) & 3; nv = v + a; s &= ~(3 << (2*t))
        if nv > 3: ice &= ~(1 << t)
        else: s |= nv << (2*t)
    return s, ice
def can(s, ice, d, memo):
    if s == 0 and ice == 0: return True
    if d == 0 or dist(s) > d or (ice and d < 1): return False
    k = (s, ice, d)
    if k in memo: return False
    for i in range(16):
        ns, ni = tap(s, ice, i)
        if can(ns, ni, d - 1, memo): return True
    memo.add(k); return False
bad = 0
for d in L["puzzle"]:
    if d["id"] not in sys.argv[2:]: continue
    s = sum(v << (2*k) for k, v in enumerate(d["v"])); ice = sum(1 << k for k, x in enumerate(d["ice"]) if x)
    shorter = can(s, ice, d["par"] - 1, set())
    ok_sol = True; s2, i2 = s, ice
    for m in d["sol"]: s2, i2 = tap(s2, i2, m)
    ok_sol = s2 == 0 and i2 == 0
    print(d["id"], "par", d["par"], "더 짧은 해법", "있음 ✗" if shorter else "없음 ✓", "정답 재생", "✓" if ok_sol else "✗")
    bad += shorter or not ok_sol
sys.exit(1 if bad else 0)
