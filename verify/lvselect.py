#!/usr/bin/env python3
"""후보 풀(lvpool 출력)에서 스테이지 곡선대로 고정 레벨을 고른다.
python3 verify/lvselect.py <풀 jsonl 파일들...>  →  design/levels.json
난이도 점수 bits = -log2(아무 데나 눌러서 별 3개 받을 확률) = par*log2(누를 수 있는 칸 수) - log2(최적 순서 수)
"""
import json, sys, subprocess, os, math
from concurrent.futures import ThreadPoolExecutor

HERE = os.path.dirname(os.path.abspath(__file__))
LVCHECK = os.environ.get("LVCHECK", os.path.join(HERE, "lvcheck"))

rows = []
for f in sys.argv[1:]:
    for l in open(f):
        if l.strip():
            rows.append(json.loads(l))

def sym_maps(N):
    idx = [[r * N + c for c in range(N)] for r in range(N)]
    out = []
    g = idx
    for _ in range(4):
        g = [list(x) for x in zip(*g[::-1])]  # 90도 회전
        out.append(sum(g, []))
        out.append(sum([row[::-1] for row in g], []))
    return out  # out[k][new_pos] = old_pos

SYM = {N: sym_maps(N) for N in (3, 4, 5)}

def canon(r):
    N = r["N"]; best = None
    for m in SYM[N]:
        T = sorted(m.index(t) for t in r["T"])
        key = (tuple(r["v"][m[p]] for p in range(N * N)), tuple(r["ice"][m[p]] for p in range(N * N)),
               tuple(r["wall"][m[p]] for p in range(N * N)), tuple(T))
        if best is None or key < best:
            best = key
    return (r["mode"], N, best)

seen = {}
for r in rows:
    k = canon(r)
    if k not in seen:
        seen[k] = r; r["key"] = k
pool = list(seen.values())
print(f"후보 {len(rows)}개 → 대칭·중복 제거 {len(pool)}개", file=sys.stderr)

# 10칸짜리 장(章) 안의 톱니 모양: 올라가다 5번째·9번째에서 한 번 쉬고, 10번째가 장의 정점
SAW = [0.0, 0.14, 0.28, 0.42, 0.22, 0.52, 0.66, 0.80, 0.58, 1.0]

def W(r): return sum(r["wall"])
def I(r): return sum(r["ice"])

PZ = [  # (장 이름, 조건, bits 범위, 처음 등장 요소 설명)
    ("3×3 기초", lambda r: r["N"] == 3, (3.1, 12.0), None),
    ("4×4 넓은 판", lambda r: r["N"] == 4 and W(r) == 0 and I(r) == 0, (9.0, 18.0), "판이 4×4로 넓어졌어요."),
    ("벽", lambda r: r["N"] == 4 and W(r) >= 1 and I(r) == 0, (9.5, 19.0), "빗금 칸은 벽이에요. 값을 받지 않고 누를 수도 없어요."),
    ("얼음", lambda r: r["N"] == 4 and W(r) == 0 and I(r) >= 1, (13.5, 20.0), "파란 테 칸은 얼음이에요. 값이 0이어도 한 번은 터뜨려야 사라져요."),
    ("벽 + 얼음", lambda r: r["N"] == 4 and W(r) >= 1 and I(r) >= 1, (12.0, 21.0), "벽과 얼음이 함께 나와요."),
    ("5×5 큰 판", lambda r: r["N"] == 5, (11.5, 22.5), "가장 큰 5×5 판이에요."),
]
RS = [
    ("3×3 구출", lambda r: r["N"] == 3, (2.5, 12.0), None),
    ("4×4 구출", lambda r: r["N"] == 4 and W(r) == 0, (8.0, 16.0), "판이 4×4로 넓어졌어요."),
    ("벽 구출", lambda r: r["N"] == 4 and W(r) >= 1, (9.0, 17.5), "벽이 나와요. 벽은 값을 받지 않아요."),
    ("5×5 구출", lambda r: r["N"] == 5, (10.0, 19.0), "가장 큰 5×5 판이에요."),
]
# 구출 장별 ★ 개수 (10칸): 처음 2판은 ★1 튜토리얼(운으로 깨지기 쉬워 튜토리얼만)
RS_K = [
    [1, 1, 2, 2, 2, 2, 2, 2, 2, 2],
    [2, 2, 2, 2, 2, 3, 3, 3, 3, 3],
    [3, 3, 3, 3, 3, 4, 4, 4, 4, 4],
    [3, 3, 3, 4, 3, 4, 4, 4, 4, 5],
]
RS_KNOTE = {1: None, 2: "★ 2칸을 한 번에 터뜨려야 해요.", 3: "이제 ★가 3칸이에요.", 4: "★ 4칸! 한 탭 범위(3×3) 안에 다 모여 있어요.", 5: "보스 판: ★ 5칸."}

CACHE_F = os.path.join(os.environ.get("LVCACHE", "/tmp"), "lvcheck_cache.json")
try: CACHE = json.load(open(CACHE_F))
except Exception: CACHE = {}
def lvcheck(line):
    if line not in CACHE:
        CACHE[line] = subprocess.run([LVCHECK], input=line + "\n", capture_output=True, text=True, timeout=600).stdout.strip()
        json.dump(CACHE, open(CACHE_F, "w"))
    return CACHE[line]

def relevant(r):
    """lvcheck로 장애물마다 '없애면 결과가 바뀌는지' 확인. 모두 의미 있으면 True. 재검산 결과도 함께 반환."""
    if W(r) == 0 and I(r) == 0:
        return True, None
    line = f"{1 if r['mode']=='rs' else 0} {r['N']} {len(r['T'])} {' '.join(map(str, r['T']))} " + \
           " ".join(map(str, r["v"])) + " " + " ".join(map(str, r["ice"])) + " " + " ".join(map(str, r["wall"]))
    out = lvcheck(line)
    head, _, rest = out.partition("|")
    par, nxt, nopt, sets = head.split()
    assert int(par) == r["par"] and int(nxt) == r["next"], (out, r["par"], r["next"])
    ok = True; detail = {}
    for tok in rest.split():
        name, val = tok.split(":")
        p2, s2, n2 = (val.split("/") + ["0"])[:3]
        changed = int(p2) != r["par"] or int(s2) != r["sets"]  # 최소 수나 정답 조합 수가 바뀌어야 의미 있는 장애물
        detail[name] = {"par_without": int(p2), "sets_without": int(s2), "changed": changed}
        ok &= changed
    return ok, detail

def pick(chapters, mode, used, kplan=None):
    out = []; maxK = [0]
    for ci, (name, cond, (lo, hi), intro) in enumerate(chapters):
        for j in range(10):
            target = lo + (hi - lo) * SAW[j]
            k = kplan[ci][j] if kplan else 0
            cands = [r for r in pool if r["mode"] == mode and cond(r) and r["key"] not in used and len(r["T"]) == k]
            last = j == 9
            def cost(r):
                c = abs(r["bits"] - target)
                if last and r["sets"] != 1: c += 3          # 장의 정점: 정답 조합이 하나뿐인 판 선호
                if j == 0 and ci > 0: c += 0.3 * r["par"]    # 새 요소 소개 판: 짧은 판 선호
                if mode == "pz" and r["par"] == 1 and j > 1: c += 5
                return c
            cands.sort(key=cost)
            chosen = None
            for r in cands[:120]:
                ok, det = relevant(r)
                if ok:
                    chosen = r; chosen["obstacles"] = det; break
            if chosen is None:
                raise SystemExit(f"{mode} {name} {j+1}: 조건 맞는 후보 없음 (후보 {len(cands)})")
            used.add(chosen["key"])
            note = None
            if j == 0 and intro: note = intro
            if mode == "rs" and k > maxK[0]:  # ★ 개수는 지금까지 최대보다 늘어날 때만 안내
                kn = RS_KNOTE.get(k)
                note = (note + " " + kn) if (note and kn) else (kn or note)
            if mode == "rs": maxK[0] = max(maxK[0], k)
            out.append(dict(chosen, chapter=ci + 1, chapterName=name, target=round(target, 2), intro=note))
            print(f"{mode} {ci+1}-{j+1:2d} {name:8s} 목표 {target:5.1f} → bits {chosen['bits']:5.1f} par {chosen['par']} next {chosen['next']} sets {chosen['sets']} 벽{W(chosen)} 얼음{I(chosen)} ★{len(chosen['T'])}", file=sys.stderr)
    return out

used = set()
pz = pick(PZ, "pz", used)
rs = pick(RS, "rs", used, RS_K)

def clean(r, i, prefix):
    m = {k: r[k] for k in ("bits", "nopt", "sets", "good", "ntap", "greedy3")}
    good = r["nopt"] if (r["par"] == 1 and r["mode"] == "pz") else r["good"]  # 1수 판: 바로 깨는 칸 수 = 최적 순서 수
    m["good"] = good; m["goodFirstRatio"] = round(good / r["ntap"], 3)
    m["random3StarChance"] = f"1/{round(2 ** r['bits']):,}"
    d = {"id": f"{prefix}{i+1:02d}", "stage": i + 1, "chapter": r["chapter"], "chapterName": r["chapterName"],
         "N": r["N"], "v": r["v"], "ice": r["ice"], "wall": r["wall"]}
    if prefix == "R": d["T"] = r["T"]
    d.update({"par": r["par"], "next": r["next"], "sol": r["sol"], "intro": r["intro"], "targetBits": r["target"], "metrics": m})
    if r.get("obstacles"): d["obstacles"] = r["obstacles"]
    return d

res = {
    "version": 1,
    "notes": {
        "par": "별 3개 = par 수 이내",
        "next": "별 2개 = next 수 이내 (실제로 존재하는 두 번째로 짧은 해법 길이). -1이면 par보다 길면 모두 별 2개",
        "sol": "최적 해 하나 (칸 번호 = 행*N+열, 0부터)",
        "bits": "-log2(아무 데나 눌러 별 3개 받을 확률). 난이도 기준 점수",
        "goodFirstRatio": "첫 수로 누를 수 있는 칸 중 최적 해로 이어지는 칸의 비율",
        "obstacles": "각 벽(w)/얼음(i)을 없앴을 때 결과(par/정답 조합 수)가 바뀌는지. 모두 바뀌어야 채택",
    },
    "puzzle": [clean(r, i, "P") for i, r in enumerate(pz)],
    "rescue": [clean(r, i, "R") for i, r in enumerate(rs)],
}
os.makedirs(os.path.join(HERE, "..", "design"), exist_ok=True)
json.dump(res, open(os.path.join(HERE, "..", "design", "levels.json"), "w"), ensure_ascii=False, indent=1)
print("design/levels.json 저장", file=sys.stderr)
