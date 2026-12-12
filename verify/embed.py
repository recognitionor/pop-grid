#!/usr/bin/env python3
"""design/levels.json → public/index.html 의 <script id="levels"> 안에 게임에 필요한 필드만 넣는다."""
import json, os, re
H = os.path.dirname(os.path.abspath(__file__))
L = json.load(open(os.path.join(H, "..", "design", "levels.json")))
keep = ("id", "stage", "chapter", "chapterName", "N", "v", "ice", "wall", "T", "par", "next", "sol", "intro")
slim = {"dataVersion": L["dataVersion"], **{m: [{k: d[k] for k in keep if k in d and d[k] is not None} for d in L[m]] for m in ("puzzle", "rescue")}}
p = os.path.join(H, "..", "public", "index.html"); s = open(p).read()
s2 = re.sub(r"const LEVELS=/\*LEVELS\*/.*?/\*END\*/;", lambda m: "const LEVELS=/*LEVELS*/" + json.dumps(slim, ensure_ascii=False, separators=(",", ":")) + "/*END*/;", s, flags=re.S)
assert s2 != s or "/*LEVELS*/{" in s
open(p, "w").write(s2); print("embedded", len(slim["puzzle"]), len(slim["rescue"]))
