#!/usr/bin/env python3
"""design/levels.json → design/LEVELS.md (레벨 설계표)"""
import json, os
H = os.path.dirname(os.path.abspath(__file__))
L = json.load(open(os.path.join(H, "..", "design", "levels.json")))
o = []
C = json.load(open(os.path.join(H, "..", "design", "checks.json")))
o.append(f"# 터지는 격자 — 레벨 설계 (데이터 버전 {L['dataVersion']})\n")
o.append("데이터: `design/levels.json` · 곡선 정의: `design/curve.json` · 배포 형식: `design/DATA.md`\n")
o.append("""## 난이도 기준

- **bits** = −log₂(아무 칸이나 눌러서 별 3개를 받을 확률) = par × log₂(누를 수 있는 칸 수) − log₂(최적 순서 수).
  최소 수, 판 크기, 벽 수, 정답이 여러 개인지가 한 숫자에 들어감. bits가 1 오르면 운으로 깰 확률이 절반.
- 모든 값(par, next, 정답 수)은 **근사 없이 정확히 계산**했고, 따로 검산함:
""" + "\n".join(f"  - {x}" for x in C["lines"]) + """
- 벽·얼음은 **하나씩 없애 봤을 때 최소 수(par) 또는 서로 다른 정답 조합 수가 바뀌는 판만** 채택 → 장식용 장애물 없음 (정답 순서 수만 바뀌는 건 인정 안 함).
- 같은 판의 회전·뒤집기는 중복으로 보고 제거.
- **가정**: bits는 사람의 체감 난이도에 대한 가설. 플레이 기록(페이지 아래 "플레이 기록 복사")으로 보정 예정.

## 곡선 설계

- 10판 = 1장. 장 안에서 톱니 모양: 1→4번 오르고, **5번째 쉬어 가기**, 6→8번 오르고, **9번째 쉬어 가기**, **10번째가 장의 정점** (정답 조합이 하나뿐인 판 우선).
- 새 요소(넓은 판·벽·얼음·★ 개수)는 장의 첫 판, 즉 **난이도가 내려간 지점**에서 소개.
- 장 시작 난이도는 이전 장 정점보다 낮게 (리셋). 장 정점은 전반에는 꾸준히 오르고, 후반(판 비우기 9장~, 구출 7장~)은 비슷한 높이에서 장마다 판 종류(크기·벽·얼음·★ 수)를 바꿔 변화를 줌. 몇몇 장은 앞 장 정점보다 낮음 (예: 판 비우기 9장 5×5 첫 장, 구출 8장 18.0 > 10장 보스 17.8 — ★5에서 정답 조합이 하나뿐인 판 중 최고가 17.8).
""")
def table(lst, rescue):
    o.append("| # | 장 | 판 | 벽 | 얼음 | " + ("★ | " if rescue else "") + "par (★★★) | next (★★) | bits | 정답 조합 | 첫 수 정답 비율 | 소개 |")
    o.append("|---|---|---|---|---|" + ("---|" if rescue else "") + "---|---|---|---|---|---|")
    for d in lst:
        m = d["metrics"]
        o.append(f"| {d['stage']} | {d['chapter']} {d['chapterName']} | {d['N']}×{d['N']} | {sum(d['wall'])} | {sum(d['ice'])} | " +
                 (f"{len(d['T'])} | " if rescue else "") +
                 f"{d['par']} | {d['next'] if d['next']>0 else '—'} | {m['bits']:.1f} | {m['sets']} | {m['goodFirstRatio']*100:.0f}% | {d['intro'] or ''} |")
    o.append("")
o.append(f"## ① 판 비우기 {len(L['puzzle'])}판\n")
table(L["puzzle"], False)
o.append(f"## ② ★ 구출 {len(L['rescue'])}판\n")
o.append("★ 개수: 구출 1–2만 ★1(튜토리얼, 운으로도 잘 깨져서). 장별 ★ 개수는 `design/curve.json`의 k.\n")
table(L["rescue"], True)
o.append("""## 장별 요약
""")
for name, lst in (("판 비우기", L["puzzle"]), ("구출", L["rescue"])):
    o.append(f"**{name}**\n")
    o.append("| 장 | 판 | bits 범위 | par 범위 |\n|---|---|---|---|")
    for c in sorted(set(d["chapter"] for d in lst)):
        ds = [d for d in lst if d["chapter"] == c]
        b = [d["metrics"]["bits"] for d in ds]; p = [d["par"] for d in ds]
        o.append(f"| {c} {ds[0]['chapterName']} | {ds[0]['stage']}–{ds[-1]['stage']} | {min(b):.1f}–{max(b):.1f} | {min(p)}–{max(p)} |")
    o.append("")
o.append("""## 다시 만들기

이번 후보 풀 약 1만 판(`verify/pool/pool.jsonl.gz`)과 생성 명령 목록(`verify/pool/jobs.txt`), 장애물 검사 캐시를 저장해 두었으니 곡선만 바꿀 때는 풀을 다시 만들 필요가 없음:

```bash
gzip -dc verify/pool/pool.jsonl.gz > /tmp/pool.jsonl
gzip -dc verify/pool/lvcheck_cache.json.gz > /tmp/lvcheck_cache.json   # 선택 (없으면 다시 계산, 수 분)
LVCACHE=/tmp python3 verify/lvselect.py /tmp/pool.jsonl
python3 verify/lvdoc.py && python3 verify/lvreport.py && python3 verify/embed.py && node verify/checklevels.js
```

풀을 새로 만들 때:

```bash
gcc -O3 -march=native -o verify/lvpool verify/lvpool.c -lm
gcc -O3 -march=native -o verify/lvcheck verify/lvcheck.c -lm
# 후보 생성 예: 판 비우기 4×4 벽2 얼음0, par 3~8, 40개, 시드 51 / 얼음은 pzi(의미 있는 칸에만)
./verify/lvpool pz 4 2 0 3 8 40 51 > pool_a.jsonl
./verify/lvpool pzi 4 0 1 2 7 30 711 > pool_b.jsonl
python3 verify/lvselect.py pool_*.jsonl     # → design/levels.json
python3 verify/lvdoc.py                     # → design/LEVELS.md
python3 verify/lvreport.py                  # → design/level-design.html
python3 verify/embed.py                     # → public/index.html 에 반영
node verify/checklevels.js                  # JS 엔진으로 독립 검산
```
곡선(장별 판 종류, bits 범위, 톱니 모양, ★ 개수)은 `design/curve.json`에서 바꾸고 `bash verify/lvbuild.sh 풀파일`로 전체를 다시 만들면 됨.
""")
open(os.path.join(H, "..", "design", "LEVELS.md"), "w").write("\n".join(o))
print("ok")
