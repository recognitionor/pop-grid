#!/usr/bin/env python3
"""후보 풀(lvpool 출력)에서 design/curve.json 곡선대로 고정 레벨을 고른다.
python3 verify/lvselect.py <풀 jsonl(.gz) 파일들...>  →  design/levels.json
난이도 점수 bits = -log2(아무 데나 눌러서 별 3개 받을 확률) = par*log2(누를 수 있는 칸 수) - log2(최적 순서 수)
레벨 id = 판 모양(회전·뒤집기 정규화)의 해시 → 순서를 바꾸거나 원격으로 교체해도 저장된 별 기록이 같은 판에 붙음.
"""
import json, sys, subprocess, os, gzip, hashlib, datetime

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(HERE, "..")
LVCHECK = os.environ.get("LVCHECK", os.path.join(HERE, "lvcheck"))
CURVE = json.load(open(os.path.join(ROOT, "design", "curve.json")))
SAW = CURVE["saw"]

rows = []
for f in sys.argv[1:]:
    op = gzip.open if f.endswith(".gz") else open
    for l in op(f, "rt"):
        if l.strip():
            rows.append(json.loads(l))

def sym_maps(N):
    g = [[r * N + c for c in range(N)] for r in range(N)]; out = []
    for _ in range(4):
        g = [list(x) for x in zip(*g[::-1])]
        out.append(sum(g, [])); out.append(sum([row[::-1] for row in g], []))
    return out  # out[k][new_pos] = old_pos
SYM = {N: sym_maps(N) for N in (3, 4, 5)}

def canon(r):
    N = r["N"]; best = None
    for m in SYM[N]:
        T = sorted(m.index(t) for t in r["T"])
        key = (tuple(r["v"][m[p]] for p in range(N * N)), tuple(r["ice"][m[p]] for p in range(N * N)),
               tuple(r["wall"][m[p]] for p in range(N * N)), tuple(T))
        if best is None or key < best: best = key
    return (r["mode"], N, best)

def level_id(r):
    h = hashlib.sha1(repr(r["key"]).encode()).hexdigest()[:8]
    return ("p" if r["mode"] == "pz" else "r") + h

seen = {}
for r in rows:
    k = canon(r)
    if k not in seen: seen[k] = r; r["key"] = k
pool = list(seen.values())
print(f"후보 {len(rows)}개 → 대칭·중복 제거 {len(pool)}개", file=sys.stderr)

def W(r): return sum(r["wall"])
def I(r): return sum(r["ice"])

CACHE_F = os.path.join(os.environ.get("LVCACHE", "/tmp"), "lvcheck_cache.json")
try: CACHE = json.load(open(CACHE_F))
except Exception: CACHE = {}
def lvcheck(line):
    if line not in CACHE:
        CACHE[line] = subprocess.run([LVCHECK], input=line + "\n", capture_output=True, text=True, timeout=900).stdout.strip()
        json.dump(CACHE, open(CACHE_F, "w"))
    return CACHE[line]

def relevant(r):
    """장애물마다 없앴을 때 최소 수 또는 서로 다른 정답 조합 수가 바뀌는지. 모두 바뀌어야 채택."""
    if W(r) == 0 and I(r) == 0: return True, None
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
        changed = int(p2) != r["par"] or int(s2) != r["sets"]
        detail[name] = {"par_without": int(p2), "sets_without": int(s2), "changed": changed}
        ok &= changed
    return ok, detail

def fits(r, ch, mode, k):
    if r["mode"] != mode or r["N"] not in ch["N"]: return False
    if not (ch["walls"][0] <= W(r) <= ch["walls"][1]): return False
    if mode == "pz" and not (ch["ice"][0] <= I(r) <= ch["ice"][1]): return False
    if mode == "rs" and len(r["T"]) != k: return False
    return True

def pick(chapters, mode, used):
    out = []; maxK = 0; shortfall = []
    for ci, ch in enumerate(chapters):
        lo, hi = ch["bits"]
        for j in range(10):
            target = lo + (hi - lo) * SAW[j]
            k = ch["k"][j] if mode == "rs" else 0
            cands = [r for r in pool if r["key"] not in used and fits(r, ch, mode, k)]
            last = j == 9
            def cost(r):
                c = abs(r["bits"] - target)
                if last and r["sets"] != 1: c += 3          # 장의 정점: 정답 조합이 하나뿐인 판 선호
                if j == 0 and ch.get("intro"): c += 0.3 * r["par"]  # 새 요소 소개 판: 짧은 판 선호
                if mode == "pz" and r["par"] == 1 and (ci > 0 or j > 1): c += 5
                return c
            cands.sort(key=cost)
            chosen = None
            for r in cands[:150]:
                ok, det = relevant(r)
                if ok: chosen = r; chosen["obstacles"] = det; break
            if chosen is None:
                raise SystemExit(f"{mode} {ci+1}장 {ch['name']} {j+1}번: 조건 맞는 후보 없음 (후보 {len(cands)})")
            used.add(chosen["key"])
            note = ch.get("intro") if j == 0 else None
            if mode == "rs" and k > maxK:
                kn = CURVE["kNotes"].get(str(k))
                if kn and maxK > 0: note = (note + " " + kn) if note else kn
                maxK = k
            if abs(chosen["bits"] - target) > 1.5: shortfall.append((ci + 1, j + 1, round(target, 1), chosen["bits"]))
            out.append(dict(chosen, chapter=ci + 1, chapterName=ch["name"], target=round(target, 2), intro=note))
            print(f"{mode} {ci+1:2d}-{j+1:2d} {ch['name']:10s} 목표 {target:5.1f} → bits {chosen['bits']:5.1f} par {chosen['par']} next {chosen['next']} sets {chosen['sets']} 벽{W(chosen)} 얼음{I(chosen)} ★{len(chosen['T'])}", file=sys.stderr)
    print(f"[{mode}] 목표에서 1.5 넘게 벗어난 판 {len(shortfall)}개: {shortfall}", file=sys.stderr)
    return out

used = set()
pz = pick(CURVE["puzzle"], "pz", used)
rs = pick(CURVE["rescue"], "rs", used)

def clean(r, i):
    m = {k: r[k] for k in ("bits", "nopt", "sets", "ntap", "greedy3")}
    good = r["nopt"] if (r["par"] == 1 and r["mode"] == "pz") else r["good"]
    m["good"] = good; m["goodFirstRatio"] = round(good / r["ntap"], 3)
    m["random3StarChance"] = f"1/{round(2 ** r['bits']):,}"
    d = {"id": level_id(r), "stage": i + 1, "chapter": r["chapter"], "chapterName": r["chapterName"],
         "N": r["N"], "v": r["v"], "ice": r["ice"], "wall": r["wall"]}
    if r["mode"] == "rs": d["T"] = r["T"]
    d.update({"par": r["par"], "next": r["next"], "sol": r["sol"], "intro": r["intro"], "targetBits": r["target"], "metrics": m})
    if r.get("obstacles"): d["obstacles"] = r["obstacles"]
    return d

res = {
    "schemaVersion": 1,
    "dataVersion": datetime.date.today().strftime("%Y%m%d") + "-1",
    "notes": {
        "id": "판 모양 해시(회전·뒤집기 정규화). 순서가 바뀌어도 같은 판이면 같은 id",
        "par": "별 3개 = par 수 이내", "next": "별 2개 = next 수 이내 (실제로 존재하는 두 번째로 짧은 해법 길이). -1이면 par보다 길면 모두 별 2개",
        "sol": "최적 해 하나 (칸 번호 = 행*N+열, 0부터)", "bits": "-log2(아무 데나 눌러 별 3개 받을 확률). 난이도 기준 점수",
        "goodFirstRatio": "첫 수로 누를 수 있는 칸 중 최적 해로 이어지는 칸의 비율",
        "obstacles": "각 벽(w)/얼음(i)을 없앴을 때 par 또는 정답 조합 수가 바뀌는지. 모두 바뀌어야 채택",
    },
    "puzzle": [clean(r, i) for i, r in enumerate(pz)],
    "rescue": [clean(r, i) for i, r in enumerate(rs)],
}
ids = [d["id"] for d in res["puzzle"] + res["rescue"]]
assert len(ids) == len(set(ids)), "id 충돌"
json.dump(res, open(os.path.join(ROOT, "design", "levels.json"), "w"), ensure_ascii=False, indent=1)
print(f"design/levels.json 저장 (판 비우기 {len(pz)}, 구출 {len(rs)})", file=sys.stderr)
