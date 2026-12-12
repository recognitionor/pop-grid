# 터지는 격자 — Unity (물방울 버전)

Unity 6000.3.0f1 · Built-in 렌더 파이프라인 · 세로 화면 · 외부 에셋 없음

## 구조

| 폴더 | 내용 |
|---|---|
| `Assets/PopGrid/Core` | 규칙 엔진 (Unity 의존성 없음): `Board`(탭·클리어·★ 판정·대전 땅), `Solver`(힌트 탐색), `VersusGame`(대전 + 컴퓨터 3단계), `Levels`(데이터 모델) |
| `Assets/PopGrid/Runtime` | `LevelRepository`(내장/원격 레벨, sha256 검증, 캐시, id 기준 진행 저장), `BoardView`(물방울 연출), `GameController`(시안용 플레이 화면) |
| `Assets/PopGrid/Shaders` | `Droplet`(물방울·칸·얼음·벽·★·미리보기를 수식으로 그림), `Glass`(비 오는 밤 유리창 배경) |
| `Assets/PopGrid/Resources/Levels` | 내장 레벨 팩 (`public/levels/`와 같은 파일) |
| `Assets/PopGrid/Tests` | EditMode 테스트: 웹 엔진 골든 520케이스, 내장 레벨 정답·최소 수, 별 규칙, AI 강도 순서 |
| `Assets/PopGrid/Editor/Tools.cs` | 명령줄 도구: 장면 생성, 연출 스냅샷, WebGL 빌드 |

장면(`Scenes/Drops.unity`)과 재질은 `Tools.BuildScene`이 코드로 만듦 → 손으로 고치지 말고 코드를 고친 뒤 다시 생성.

## 명령줄

```bash
U=/Applications/Unity/Hub/Editor/6000.3.0f1/Unity.app/Contents/MacOS/Unity
P=$PWD/unity
"$U" -batchmode -quit -projectPath $P -executeMethod PopGrid.EditorTools.Tools.BuildScene -logFile -
"$U" -batchmode -projectPath $P -runTests -testPlatform EditMode -testResults /tmp/tests.xml -logFile -
"$U" -batchmode -quit -projectPath $P -executeMethod PopGrid.EditorTools.Tools.Shots -logFile -      # → ../Shots/*.png
"$U" -batchmode -quit -projectPath $P -executeMethod PopGrid.EditorTools.Tools.BuildWebGL -logFile -  # → Builds/WebGL
```

레벨을 바꾼 뒤에는 `cp public/levels/*.json unity/Assets/PopGrid/Resources/Levels/`.

## 연출 (BoardView)

- 게임 상태는 탭 즉시 확정, 화면은 `CellChange` 목록(칸, 이전/새 값, 터짐, 얼음 깨짐, 거리)을 재생만 함. 연출 중 다시 탭하면 이전 연출을 끝내고 새로 시작.
- 시간표: 누른 칸 → 상하좌우 +0.05초 → 대각선 +0.10초. 커지는 칸 0.28초(탄성). 터지는 칸 0~0.14 부풀기 → 0.14~0.30 아래로 늘어남·떨림 → 0.30 떨어져 나감 → 0.55초 동안 낙하·사라짐.
- 가만히 있을 때: 3은 계속 떨림("곧 떨어짐"), 2는 살짝 출렁.
- 입력: 누르고 있으면 미리보기(터질 칸 주황, 값만 받는 칸 옅은 색) → 같은 칸에서 떼면 두기, 밖으로 밀면 취소.

## 시안 단계에서 남겨 둔 것

- HUD는 IMGUI 영문 임시 UI (정식 UI + 한글 폰트는 다음 단계)
- 대전 모드 화면 (엔진·AI는 이식·테스트 완료, 화면만 없음)
- 소리, 진동, 물 튀김 파티클
