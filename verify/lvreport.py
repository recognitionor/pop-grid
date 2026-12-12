#!/usr/bin/env python3
"""design/levels.json → design/level-design.html (난이도 곡선 + 판 미리보기 리포트)"""
import json, os
H = os.path.dirname(os.path.abspath(__file__))
L = json.load(open(os.path.join(H, "..", "design", "levels.json")))
def slim(d):
    m = d["metrics"]
    return {"id": d["id"], "s": d["stage"], "c": d["chapter"], "cn": d["chapterName"], "N": d["N"], "v": d["v"], "i": d["ice"], "w": d["wall"],
            "T": d.get("T", []), "p": d["par"], "n": d["next"], "b": m["bits"], "sets": m["sets"], "g": m["goodFirstRatio"], "intro": d["intro"]}
data = {"pz": [slim(d) for d in L["puzzle"]], "rs": [slim(d) for d in L["rescue"]]}
tpl = open(os.path.join(H, "lvreport_template.html")).read()
# 검산 결과 요약 (verify 단계에서 사람이 채우는 design/checks.json)
C = json.load(open(os.path.join(H, "..", "design", "checks.json")))
npz, nrs = len(L["puzzle"]), len(L["rescue"])
facts = "".join(f"<span>{k} <b>{v}</b></span>" for k, v in C["facts"])
tpl = tpl.replace("__FACTS__", facts)
tpl = tpl.replace("__INTRO__", f"판 비우기 {npz}판, ★ 구출 {nrs}판의 고정 스테이지와 난이도 곡선이에요. 데이터 버전 {L['dataVersion']}.")
tpl = tpl.replace("__NPZ__", str(npz)).replace("__NRS__", str(nrs))
open(os.path.join(H, "..", "design", "level-design.html"), "w").write(tpl.replace("__DATA__", json.dumps(data, ensure_ascii=False, separators=(",", ":"))))
print("design/level-design.html")
