# 터지는 격자 — Unity (물방울 버전)

Unity 6000.3.0f1 · Built-in 렌더 파이프라인 · 세로 화면 · 외부 에셋 없음

## 구조

| 폴더 | 내용 |
|---|---|
| `Assets/PopGrid/Core` | 규칙 엔진 (Unity 의존성 없음): `Board`(탭·클리어·★ 판정·대전 땅), `Solver`(힌트 탐색), `VersusGame`(대전 + 컴퓨터 3단계), `Levels`(데이터 모델) |
| `Assets/PopGrid/Runtime` | `LevelRepository`(내장/원격 레벨, sha256 검증, 캐시, id 기준 진행 저장), `BoardView`(물방울 연출), `FxView`(물 쏘기 4안·클리어 3안 연출), `GameController`(시안용 플레이 화면) |
| `Assets/PopGrid/Shaders` | `Fx`(연출 도형: 김·구름·별·꽃·물결·분무기·스포이트·무지개·반짝이), `Blob`(물 밀도 덩어리), `Liquid`(밀도장 → 매끈한 물: 테두리·하이라이트), `Pad`(잎사귀 받침·얼음·나무 벽·★·미리보기), `Sunny`(햇살 정원 배경) |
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

## 물 표현 (메타볼)

- 물은 작은 "덩어리"(Blob, 밀도 (1−r²)³)들을 **물 전용 카메라**가 렌더 텍스처(절반 해상도)에 더해서 쌓고, `Liquid` 셰이더가 화면 전체 사각형에서 기준값(0.45)으로 잘라 하나의 물로 그림.
- 덩어리가 가까우면 저절로 이어지고 멀어지면 끊어짐 → 흘러가기, 늘어나 끊어지기, 아래 물과 합쳐지기, 튀기가 따로 계산 없이 자연스럽게 보임.
- 테두리: 경계 바로 안쪽 띠를 짙은 파랑. 입체감: 밀도 기울기로 만든 가짜 법선 → 계단식 하이라이트 + 왼쪽 위 초승달 반사 + 아래 반사광.
- 가만히 있을 때 칸끼리 물이 붙지 않게 3단계 크기를 제한 (이웃 칸 경계에서 밀도 합이 기준값보다 한참 낮음) → 값 0~3이 항상 읽힘.
- 물 카메라는 레이어 8만 그리고, 메인 카메라는 레이어 8을 빼고 그림.

## 연출 (BoardView)

- 게임 상태는 탭 즉시 확정, 화면은 `CellChange` 목록(칸, 이전/새 값, 터짐, 얼음 깨짐, 거리)을 재생만 함. 연출 중 다시 탭하면 이전 연출을 끝내고 새로 시작.
- 시간표: 누른 칸에서 이웃으로 물덩이가 날아감(상하좌우 0.09초, 대각선 0.14초에 도착) → 커지는 칸 0.28초(탄성). 터지는 칸 0~0.14 부풀기 → 0.14~0.30 아래 덩어리가 늘어나며 목이 가늘어짐 → 0.30 끊어져 낙하 → 판 아래에서 물 튀김(0.45초).
- 가만히 있을 때: 3은 계속 떨림("곧 떨어짐"), 2는 살짝 출렁.
- 입력: 누르고 있으면 미리보기(터질 칸 주황, 값만 받는 칸 옅은 색) → 같은 칸에서 떼면 두기, 밖으로 밀면 취소.

## 연출 안 (검토 중, FxView)

- 물 쏘기: SPRAY(분무기) / DROPPER(스포이트) / CLOUD(비구름) / STEAM(스팀). 물이 칸에 닿는 시각(lead 0.16~0.30초)부터 BoardView.Play 시작.
- 클리어: BLOOM(꽃 피우기) / FIREWORKS(물 불꽃놀이) / RAINBOW(무지개). 공통으로 별 개수만큼 금별 + CLEAR! 글자.
- 화면 아래 SHOT / 클리어 버튼으로 바꾸고 TEST로 클리어 미리보기 (PlayerPrefs `pg.shotfx`, `pg.clearfx`).
- 연출의 물(분무 입자·빗방울·불꽃놀이 물방울)은 BoardView.ExtraLiquid 고리로 같은 물 렌더링에 그려져 기존 물방울과 합쳐짐.

## 시안 단계에서 남겨 둔 것

- HUD는 IMGUI 영문 임시 UI (정식 UI + 한글 폰트는 다음 단계)
- 대전 모드 화면 (엔진·AI는 이식·테스트 완료, 화면만 없음)
- 소리, 진동
- 배경·받침은 아직 수식으로 그림 (손그림 텍스처는 다음 단계: 아트 또는 이미지 생성)
