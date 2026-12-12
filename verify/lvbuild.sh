#!/bin/bash
# 레벨 전체 다시 만들기: 풀 → 선택 → 문서·리포트 → 게임 내장 → 원격 팩 → 검산
# 사용: DIST4=/경로/dist4.bin bash verify/lvbuild.sh 풀파일들...
#  - DIST4: 4x4 최소 수 표 (verify/dist4.c로 2분, 2GB). 없으면 4x4 표 검산을 건너뜀
#  - LVCACHE: 장애물 검사 캐시 폴더 (기본 /tmp)
set -e
cd "$(dirname "$0")/.."
python3 verify/lvselect.py "$@"
python3 verify/lvdoc.py
python3 verify/embed.py
python3 verify/lvpack.py
cp public/levels/*.json unity/Assets/PopGrid/Resources/Levels/   # Unity 내장 데이터도 같은 파일로
node verify/checklevels.js
[ -n "$DIST4" ] && python3 verify/d4check.py "$DIST4"
python3 verify/lvreport.py
