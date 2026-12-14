# 터지는 격자 · 물방울 연못

Unity 6000.3.0f1 · Built-in RP · 세로 화면 기준. `Assets/PopGrid/Scenes/Drops.unity`를 열고 Play를 누르면 첫 미완료 퍼즐로 진입한다.

왼쪽 위 격자에서 판 비우기 200판, 별 구출 100판, 한 기기 2인 대전 및 컴퓨터 대전 3단계를 선택한다. 오른쪽 위 설정에 효과 고르기, 효과음, 숫자 표시, 움직임 줄이기가 있다. 보드 아래 안내를 누르면 규칙과 현재 판의 별 기준이 나온다.

칸을 누르고 있으면 더하는 값과 터질 곳을 미리 본다. 같은 칸에서 떼면 확정하며 다른 칸에서 떼면 취소한다. 힌트는 좌표 순서와 다음 칸을 표시한다. 탐색 한도를 넘으면 처음 판으로 돌아가 저장된 해법을 사용한다.

## 효과 미리보기

설정 → 효과 고르기에서 탭 효과와 퍼즐 완료 효과를 각각 선택한다. 탭은 물결, 분무기, 스팀, 비구름, 스포이트, 비눗방울 중에서 고른다. 완료는 꽃 피우기, 불꽃놀이, 무지개 중에서 고른다. 처음 설정은 물결과 꽃 피우기다.

연습판은 실제 판과 분리된 3×3 보드다. 원하는 칸을 눌러 다시 재생할 수 있다. 자동 반복은 무음이고 직접 누를 때는 효과음 설정을 따른다. 움직임 줄이기가 켜져 있으면 자동 반복과 실제 게임 연출은 생략한다. 적용하고 계속을 눌러야 두 선택이 저장된다. 취소나 Esc는 선택을 버리고 설정으로 돌아간다.

## 구조

| 경로 | 역할 |
|---|---|
| `Core/` | [규칙](../design/RULES.md), 솔버, 대전, 데이터 모델 |
| `Runtime/LevelRepository.cs` | 내장 팩, 해시를 확인한 원격 캐시, ID별 최고 별 저장 |
| `Runtime/GameController.cs` | 모드 전환, 입력, 기록, 대전 차례 |
| `Runtime/Screens.cs` | 홈(오프닝)·같이 하기(온라인 대전·연습해보기·둘이서)·매칭·온라인 대전·전적 화면 |
| `Runtime/Online.cs` | 익명 계정·프로필, 대기실/대전방 WebSocket (WebGL은 `Plugins/WebGL/PopGridSocket.jslib`, 그 외 .NET), 끊기면 재접속 |
| `Runtime/Skins.cs` | 효과 스킨 해금 (퍼즐 최고 별 합계 기준, `Resources/Pond/skins.json`) |
| `Runtime/PondHud.cs` | 안전 영역과 카메라 배치, 한글 HUD, 스테이지 선택, 도움말, 설정, 결과 |
| `Runtime/BoardView.cs` | 미리보기, 각 칸의 변화, 물방울 밀도 렌더링 |
| `Runtime/EffectPicker.cs` | 탭과 완료 효과 조합, 별도 연습판, 적용과 취소, 로컬 저장 |
| `Runtime/FxView.cs` | 탭 효과 6종, 퍼즐 완료 효과 3종의 타이밍과 도형 렌더링 |
| `Runtime/PondAudio.cs` | 탭, 물방울, 얼음, 완료 효과음 합성 |
| `Shaders/` | Sunny는 연못과 받침, Pad는 타일, Blob과 Liquid는 밀도와 표정, Fx는 물결과 꽃을 그린다 |
| `Resources/Pond/` | [그림과 제작 정보](../design/POND.md), 아이콘, 주아체와 [OFL 라이선스](Assets/PopGrid/Resources/Pond/OFL.txt) |
| `Tests/` | 골든 520건, 레벨 정답, 작은 판 최소성, 미리보기 대조, AI, 캐시 교체 검증 |

위 경로의 기준은 `unity/Assets/PopGrid/`이다. 장면과 재질은 `Editor/Tools.cs`의 BuildScene에서 생성한다. 레벨을 교체할 때는 루트에서 `cp public/levels/*.json unity/Assets/PopGrid/Resources/Levels/`를 실행한다.

## 저장소 루트에서 실행

```bash
U=/Applications/Unity/Hub/Editor/6000.3.0f1/Unity.app/Contents/MacOS/Unity
P=$PWD/unity
"$U" -batchmode -quit -projectPath "$P" -executeMethod PopGrid.EditorTools.Tools.BuildScene -logFile -
"$U" -batchmode -projectPath "$P" -runTests -testPlatform EditMode -testResults /tmp/pg-tests.xml -logFile -
"$U" -batchmode -quit -projectPath "$P" -executeMethod PopGrid.EditorTools.Tools.Shots -logFile -
"$U" -batchmode -quit -projectPath "$P" -executeMethod PopGrid.EditorTools.Tools.BuildWebGL -logFile -
python3 -m http.server 8369 --bind 127.0.0.1 --directory unity/Builds/WebGL
```

[로컬 플레이](http://127.0.0.1:8369/)에서 HUD와 입력을 확인한다. Shots는 보드와 이펙트만 렌더링하며 런타임 HUD는 캡처하지 않는다. WebGL 출력 폴더와 Shots는 Git 추적에서 제외한다.

## 온라인 · 스킨 (2026-12-14)

- 첫 화면은 홈(오프닝 1.6초, 누르면 건너뜀): 퍼즐 이어하기 / 별 구출 / 같이 하기 / 효과 스킨, 닉네임·대전 점수·모은 별.
- 같이 하기: **온라인 대전**(서버 `server/`, 상대가 없으면 AI가 일반 플레이어처럼 매칭) · **연습해보기** 쉬움/보통/어려움(점수 변동 없음) · 둘이서(한 기기) · 전적(승패무·점수·최근 기록).
- 효과 스킨: 물결·꽃 피우기는 기본, 나머지는 퍼즐 별 합계로 해금 (분무기 12 · 스팀 35 · 비구름 70 · 스포이트 120 · 비눗방울 190 · 불꽃놀이 50 · 무지개 150). 클리어 결과에 "새 효과 획득!" 표시.
- 계정은 기기에 저장(PlayerPrefs) → 앱을 지우면 새 계정.
