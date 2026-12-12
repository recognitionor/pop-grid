#!/usr/bin/env python3
"""design/levels.json → public/levels/ (원격 배포용 묶음: manifest.json + 50판 단위 팩)
정적 호스팅(현재 Cloudflare Pages), 사내 스태틱 서버, Firebase Hosting/Storage 어디에 올려도 같은 파일을 쓰면 됨.
형식은 design/DATA.md 참고."""
import json, os, hashlib
H = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.join(H, "..")
L = json.load(open(os.path.join(ROOT, "design", "levels.json")))
OUT = os.path.join(ROOT, "public", "levels"); os.makedirs(OUT, exist_ok=True)
for f in os.listdir(OUT):
    if f.endswith(".json"): os.remove(os.path.join(OUT, f))
KEEP = ("id", "stage", "chapter", "chapterName", "N", "v", "ice", "wall", "T", "par", "next", "sol", "intro")
PACK = 50
man = {"schemaVersion": L["schemaVersion"], "dataVersion": L["dataVersion"], "packs": []}
for mode in ("puzzle", "rescue"):
    lst = [{k: d[k] for k in KEEP if k in d and d[k] is not None} for d in L[mode]]
    for a in range(0, len(lst), PACK):
        chunk = lst[a:a + PACK]
        name = f"{mode}-{a+1:03d}-{a+len(chunk):03d}.json"
        body = json.dumps({"schemaVersion": L["schemaVersion"], "dataVersion": L["dataVersion"], "mode": mode, "levels": chunk},
                          ensure_ascii=False, separators=(",", ":")).encode()
        open(os.path.join(OUT, name), "wb").write(body)
        man["packs"].append({"mode": mode, "file": name, "first": a + 1, "last": a + len(chunk), "count": len(chunk),
                             "bytes": len(body), "sha256": hashlib.sha256(body).hexdigest()})
man["totals"] = {m: len(L[m]) for m in ("puzzle", "rescue")}
json.dump(man, open(os.path.join(OUT, "manifest.json"), "w"), ensure_ascii=False, indent=1)
print("public/levels:", len(man["packs"]), "packs, max", max(p["bytes"] for p in man["packs"]), "bytes")
