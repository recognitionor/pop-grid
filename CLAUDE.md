# 터지는 격자 (Pop Grid) — 작업 인수인계

이 폴더에서 새 세션을 시작하면 이 문서부터 읽고 이어서 진행해 주세요.
이전 세션(2026-12-11, claude.ai)에서 기획 → 프로토타입 → 검증까지 진행했어요.

## 폴더 구성

| 경로 | 내용 |
|---|---|
| `public/index.html` | 게임 전체 (단일 HTML, 빌드 없음). 배포 대상은 이 폴더만 |
| `README.md` | 공개 저장소용 소개 |
| `deploy.sh` | GitHub 공개 저장소 생성·푸시 + Cloudflare Pages 배포 스크립트 |
| `verify/` | 규칙 검증에 쓴 C/Python 프로그램과 검산용 맵(`maps.json`), 레벨 생성·검산 도구(`lvcore.h`, `lvpool.c`, `lvcheck.c`, `lvselect.py`, `lvdoc.py`, `embed.py`, `checklevels.js`, `golden.js`) |
| `design/` | **제작 기준 문서**: `RULES.md`(규칙 명세), `LEVELS.md`(레벨 설계표), `curve.json`(300판 곡선 정의), `levels.json`(고정 스테이지 300판), `DATA.md`(원격 배포 형식), `golden.json`(규칙 테스트 벡터: 탭 400 + 대전 120), `level-design.html`(곡선 리포트) |
| `public/levels/` | 원격 배포용 레벨 팩 (manifest + 50판 팩 6개). https://pop-grid.pages.dev/levels/manifest.json |
| `unity/` | **Unity 6 물방울 버전** (`unity/README.md`). 엔진 C# 이식·테스트, 레벨 저장소, 물방울 연출 시안. 시안 빌드: https://drops.pop-grid.pages.dev |
| `CLAUDE.md` | 이 문서 |

온라인 미리보기(claude.ai 아티팩트, 소유자만 열람): https://claude.ai/artifact/9AmcKrJGt1SwPQCpvhxsRR
**공개 배포(Cloudflare Pages, 2026-12-11 완료): https://pop-grid.pages.dev/** — 재배포: `npx wrangler pages deploy public --project-name pop-grid --branch main`

## 기본 규칙

- N×N 격자, 각 칸 값 0~3.
- 칸을 누르면 그 칸 +3, 상하좌우 +2, 대각선 +1.
- 3을 넘은 칸은 터져서 0이 됨. **연쇄 없음** (누른 만큼만 터짐).
- 벽: 값을 받지 않고 누를 수 없음. 얼음: **한 번 터지면 값과 함께 사라짐** → "값이 0이어도 한 번은 터뜨려야 하는 칸" (실제 엔진 동작. 예전 문서의 '두 번 터져야'는 틀린 설명이었음. 바꾸려면 레벨 재생성 필요). 레벨에서는 값 0 칸에만 둠.

## 현재 게임 모드 (public/index.html)

### ① 판 비우기
- 모든 칸을 0으로 만들면 클리어. **횟수 제한 없음.**
- 별: 3개 = 최소 수, 2개 = *실제로 존재하는* 두 번째로 짧은 해법 길이 이내, 1개 = 그 이상.
  (최소 수 +1짜리 해법이 아예 없는 판이 많아서 "최소+1"이 아니라 실제 두 번째 길이를 계산함 — `nextLen`)
- 힌트: 정답 순서 전체를 보여주고 다음 칸을 하이라이트. 다른 칸을 누르면 힌트 꺼짐.
- **고정 스테이지 200판(20장)** (`design/levels.json` → `public/index.html`의 `<script id="levels">`에 `verify/embed.py`로 삽입). 장 구성은 `design/curve.json`. 스테이지 고르기는 장별 optgroup.
- 힌트: 처음 상태면 저장된 정답, 진행 중이면 제한 탐색 후 실패 시 처음 판 + 저장된 정답.
- 별 기록(`pg-save`)·플레이 기록(`pg-log`, 페이지 아래 "플레이 기록 복사")은 localStorage. 스테이지 고르기 드롭다운.
- (`genPuzzle` 등 무작위 생성 함수는 엔진에 남아 있지만 화면에서는 안 씀)

### ② ★ 구출
- 흰 테두리 ★ 칸들**만** 한 번의 탭으로 동시에 터뜨리면 성공. 다른 칸이 같이 터지면 인정 안 됨. 판은 안 비워도 됨.
- **고정 스테이지 100판(10장)**, ★ 개수 1~5 (`goalTap`이 T 길이 일반화됨). 구출 1–2만 ★1, 마지막 장 ★5.
- 함수: `goalTap`, `solveM`, `nextLenM`, `genMission`.

### ③ 2인 대전 (땅따먹기)
- 5×5, 초기값 0~2, 각자 10수. 터뜨린 칸이 내 땅, 상대 땅을 터뜨리면 뺏어옴.
- **마지막 턴(20번째 수)은 상대 칸을 뺏지 못하고 중립으로만 만듦.**
- 선공은 판마다 교대.
- 컴퓨터 난이도 3단계 + 2인 모드 (버튼 선택, localStorage `pg-vs-lv`에 기억):
  쉬움 = 40% 무작위 + 나머지 1수 탐욕 / 보통 = 기존 2수 앞보기(상대 되받기 손실×0.7) / 어려움 = 알파베타 3수 미니맥스(`vsAB`, 한 수 약 1ms).
  모든 단계가 마지막 턴 규칙을 알고 둠. 컴퓨터끼리 한 단계 위가 아래를 92~97% 이김.
- **"영원히 내 땅" 규칙은 검토만 하고 채택 안 함** (아래 검증표 참고).

## 검증 결과 요약 (verify/ 프로그램으로 재현 가능)

| 질문 | 결과 | 프로그램 |
|---|---|---|
| 판 비우기에 못 깨는 판이 있나 | 3×3 26만 판, 4×4 약 43억 판 **전수 확인 → 0개**. 3×3 최대 7수, 4×4 최대 10수 | `all3.c`, `all4.c` (4×4는 약 5분, 메모리 1.5GB) |
| 5×5는? | 무작위 320판 빔 탐색으로 전부 해결 (증명 아님) | `beam5.c` |
| 4×4 최소 수 분포 | 7수 51.5%, 8수 32.7%, 6수 13.4% … | `all4.c` |
| 3×3에서 정답 조합이 하나뿐인 판 | 약 10만 개. 6~7수 판은 거의 유일해 없음 | `uniq3.c` |
| 생성 맵 독립 검산 | 페이지 엔진과 별개 구현으로 최소 수·해법 수 일치 | `pz.c`, `pz2.c`, `chain.py`, `maps.json` |
| "매 탭 정확히 2칸만 터져야" 제약 | **불가능** (마지막 수는 최소 4칸이 터짐) | `two3.c` |
| ★ 구출(★ k개만 동시에) | 3×3 전체 × 모든 ★ 배치: **k=1~9 모두 100% 가능**. 평균 최소 수 k=1 2.1, k=2 2.8, k=3 3.6, k=4 4.2, k=5 4.8 | `exact3.c`, `kstar.c` |
| ★ 구출 운으로 깨지는 비율 (60번 무작위) | k=1 78%, k=2 35%, k=3 13%, k=4 4% | `krand.c`, `tgt.c` |
| 판 비우기 + "마지막 탭에 ★ 포함" | 3×3 944만 경우 100% 가능, 약 38%는 ★가 무의미 → 필터 필요 | `comb3.c` (현재 페이지에서는 제외됨) |
| 대전 선후공 | 기존 규칙: 선공 24% / 후공 68% (막타 이점, 57%가 마지막 수로 뒤집힘) | `vs.c` |
| 대전 보정안 | 마지막 턴 지우기만: **45% / 43%** (채택). 점수 누적: 53/46. 선공 보너스 2칸: 45/44 | `vs2.c`, `vs3.c` |
| 대전 AI 난이도 강도 (3,000판×양쪽 자리) | 쉬움→보통 승률 2.6%, 보통→어려움 7.5%, 무작위→쉬움 7.8%. JS 구현으로 재측정해도 일치 | `vs4.c ai` |
| 대전 선후공 (현재 규칙, 실력별 같은 AI끼리) | 쉬움 48/46, 보통 46/43, 어려움 40/43 (무승부 6~17%). 마지막 턴 규칙 없으면 후공 62~84% | `vs4.c seat` |
| "영구 땅" A: 누른 칸이 영원히 내 돌(재탭 불가) | 선공 34% / 후공 53% (보통 AI) — 후공 유리 지속, 칸은 끝까지 바뀜 | `vs4.c perm` |
| "영구 땅" B: 터뜨린 칸이 영원히 내 땅(뺏기 없음) | 선공 80% / 후공 11%, 평균 12.6수째 이후 판이 굳어 나머지 7~8수는 의미 없음 → **불채택** | `vs4.c perm` |

컴파일 예: `gcc -O3 -march=native -o all3 verify/all3.c && ./all3`
(`all4.c`는 `-fopenmp` 필요)

## 버린 것 (다시 꺼내지 말 것, 이유 포함)

- **연쇄 폭발 모드**: 터진 칸이 주변에 다시 뿌리는 규칙. 이해하기 어렵고, 벽이 없으면 거의 어디를 눌러도 판 전체가 터져서 퍼즐이 안 됨.
- **생존 스코어 모드**: 사용자 판단으로 제외.
- **판 비우기 안의 ★ 미션**: 구출 모드로 분리함.

## 남은 일 (우선순위 순)

1. ~~**배포**~~ 완료. Cloudflare https://pop-grid.pages.dev/ , GitHub https://github.com/recognitionor/pop-grid
   ```bash
   cd ~/workspace-web/pop-grid && npx wrangler pages deploy public --project-name pop-grid
   ```
   또는 `bash deploy.sh` (GitHub 공개 저장소 `pop-grid` 생성·푸시 + Cloudflare 배포. `gh` 로그인 필요).
   사용자는 GitHub 공개 업로드도 허락함.
2. ~~★ 구출 개수 늘리기~~ **고정 스테이지에 반영됨.** (원래 제안): 스테이지 진행에 따라 ★ 개수를 늘리는 안.
   구출 1: ★1 / 2~3: ★2 / 4~7: ★3 / 8~: ★4 / 가끔 보스: ★5~6.
   주의: 4×4 이상에서는 ★들이 한 탭 범위(3×3) 안에 모두 들어가야 함. ★5개 이상은 안쪽 칸 탭만 가능.
   `goalTap`을 T 배열 길이 일반화(현재 2 고정)하고 `genMission`에 k 인자 추가하면 됨.
3. ~~고정 스테이지~~ **완료 (2026-12-12)**: 판 비우기 200 + 구출 100 (사용자가 300판으로 정함, 나중에 사내 스태틱 또는 Firebase로 원격 배포 예정 → `design/DATA.md`). 레벨 id = 판 모양 해시(순서 바뀌어도 별 기록 유지). 난이도 점수 bits = −log2(무작위로 별3 받을 확률). 근거는 `design/LEVELS.md`, 리포트 https://claude.ai/artifact/Fe8zmtKeiCoa3XA5V3LMWn (소유자만).
   **다음**: 플레이 테스트 기록(pg-log)으로 bits가 체감 난이도와 맞는지 보정 → 안 맞으면 `lvselect.py` 곡선 조정 후 재생성. 그다음 Unity 이식(사용자는 Unity 6 사용 의향, 물방울 연출 계획은 대화 기록 참고: 비 오는 유리창 추천, SVG/셰이더 물방울, 탭 연출 0.6초).
4. 판 검사 도구: 판을 입력하면 깰 수 있는지·최소 몇 수인지 알려주는 에디터 (벽·얼음 수동 배치 스테이지용).
5. PvP 확장 아이디어: 같은 퍼즐을 각자 풀고 적은 수로 깬 사람이 이기는 비동기 PvP (선후공 문제 없음).

## 레벨 파이프라인 (요약)

`lvpool`(후보 생성+정확 지표, 3×3·4×4 par≤8 — 벽 없는 4×4는 `DIST4` 표로 par≤10, 5×5 par≤6) → `lvselect.py`(대칭 중복 제거, 장별 톱니 곡선, 장애물 의미 검사 `lvcheck`) → `levels.json` → `lvdoc.py`/`embed.py` → `checklevels.js`(JS 엔진 독립 검산: 정답 재생, BFS 최소성, next).
한 번에 돌리기: `DIST4=… LVCACHE=… bash verify/lvbuild.sh 풀파일`. 4×4 최소 수 표는 `verify/dist4.c`(pthread, 2분, 2GB — 저장소에 넣지 말 것, 스크래치에 생성).
얼음 후보는 `pzi` 모드(넣었을 때 결과가 바뀌는 칸에만)로 만들어야 함 — 무작위 얼음은 84%가 장식용이었음.

## 온라인 대전 서버 (server/, 2026-12-14)

- Cloudflare Worker + Durable Objects (Player/Lobby/Room), https://pop-grid-server.recognitionor.workers.dev — `server/README.md`.
- 사용자 결정: 상대가 없으면 **AI가 일반 유저인 척** 매칭(유저가 이긴 것처럼 느끼게) · 전적 = 승패무+최근 20판+Elo · 스킨 = 퍼즐 별 모으기로 해금 · 계정 = 기기별 익명 ID.
- 서버가 판정(클라는 칸 번호만). AI 여부는 서버 밖으로 안 나감. 알람 1ms 조기 발화 대응(60ms 여유) 필요.

## 보스·랭킹·도전 과제 (2026-12-15)

- 진행 = 장마다 일반 10판 + 보스(별 구출) 1판, 총 220판 (`repo.Journey`, 보스 목록 `Resources/Levels/bosses.json`, 고르기 `verify/bosses.py`). 별 구출 모드는 없애고 남은 80판은 `design/bosses.json`의 reserve에 보관 → 일반 스테이지를 늘릴 때 보스로 꺼냄.
- 서버 `/clear`: 클라가 보낸 수 순서를 서버가 다시 둬서 검증(`rules.js replay`, `server/src/levels.json`) → 별 합계, **판별 최다 수 기록**(사용자 아이디어: 가장 많은 수로 깬 사람을 기념) 갱신. `/rank`: 대전 점수·별·느림보(최다 수 기록 보유 수).
- 도전 과제 9개(로컬, `Goals.cs`), 가장 높은 달성 과제가 칭호. 유니티 로고 시작 화면 끔.
- 최종 목표: iOS·Android 앱으로 마켓 출시 (아직 앱 빌드 안 함).

## 잠금·이슬·힌트·스테이지 랭킹 (2026-12-15)

- 스테이지 잠금: 앞의 일반 판을 깨야 열림, 보스만 건너뛸 수 있음(`Wallet.Unlocked`). 테스트 모드 = 홈에서 개구리 7번(`pg.master`), 사용자는 테스트 마스터로 씀.
- 재화 이슬(`Wallet.cs`): 새 별 1, 보스 첫 격파 5, 판별 첫 9칸 마무리 3, 도전 과제 10. 힌트는 개수제(시작 3개, 이슬 10개에 1개), 한 판에서 한 번 쓰면 재사용 무료.
- 스테이지 랭킹(`/stage`): 번개왕(최소 수, 같으면 빠른 시간 — 시간은 클라 측정이라 검증 불가, 한 수 0.12초 미만만 보정) / 물장구왕(최다 수). 9칸 한 방 마무리는 서버 replay로 판정.
- **나중에 할 일 (사용자 결정 2026-12-15)**: 번개왕 시간은 당분간 폰에서 잰 값을 쓰고, 나중에 서버가 터치를 받은 시각으로 계산하도록 바꾼다 (탭마다 서버에 보내거나 판 시작·끝을 서버 시각으로 기록).
- 대전 초기 판 공정성: 같은 실력 AI로 판 300개×30판 → 판별 선공 승률 표준편차 9.6%p(우연 편차 9.1%p) ≈ 판 자체 영향 약 3%p. 별도 보정 안 함 (`server/test/boardfair.mjs`).
- 협업: 사용자가 Codex(아스트라)에게 의견·그래픽을 맡겨도 된다고 함. `codex exec --sandbox workspace-write -C <repo> - < brief.md`. Codex는 샌드박스에서 Unity 테스트를 못 돌리므로 Claude가 테스트·빌드·캡처로 검수.

## 지역 랭킹 (2026-12-15)

- 지도 원본 `design/map-src/korea_map.json`(167개 시·군) → `verify/mapprep.py` → `Resources/Map/`(64KB). 화면은 Codex 작업: `PondMap.cs`, `Regions.cs`, `LeavesMap.shader` (연잎풍 지도, 확대·이동, 시·도→시·군 목록, 내 동네 설정).
- 서버: `/register`·`/me`에서 Cloudflare IP 위치로 가까운 시·군 자동 지정(`regionFromRequest`), `POST /region`, `/rank?region=`, `/regions`.
- **사용자 구상(미구현)**: 기록은 동 단위로 해 두고, 사람이 적으면 시 단위로 묶어 보여 주다가 동네에 사람이 충분히 늘면 동 단위로 세분화. 동은 IP로 알 수 없어 직접 고르기 또는 위치 권한 필요, 동 경계 지도 데이터는 없음 → 사용자 답 대기 중(목록 선택 vs 위치 권한).

## 앱 빌드·동네 인증·동네 우선 매칭 (2026-12-15)

- iOS: `Tools.BuildIOS`(환경변수 PG_TEAM=개인 팀 ID) → `xcodebuild … -allowProvisioningUpdates` → `xcrun devicectl device install app`. 개인 팀 서명이라 7일 만료. 번들 ID `com.jungheelee.pondpop`.
- Android: `Tools.BuildAndroid` → `unity/Builds/Android/pondpop.apk` (IL2CPP ARM64, 디버그 서명). 시안 배포 때 `https://drops.pop-grid.pages.dev/pondpop.apk`로 같이 올림.
- 기능 검수는 웹 시안으로, 폰 앱은 큰 묶음마다 (사용자 합의).
- 동네 인증: `/region`은 기기 위치(없으면 IP)에서 가까운 시·군 3곳만 허용. 매칭은 처음 4초 같은 동네만, 그 뒤 전국, 7~9초에 AI.

## Unity (unity/)

- Unity 6000.3.0f1, Built-in RP, 명령줄(batchmode)로 장면 생성·테스트·스냅샷·WebGL 빌드 (`unity/README.md`). 라이선스는 이 Mac에서 batchmode 동작 확인됨.
- `Core`(엔진, Unity 의존성 없음) / `Runtime`(LevelRepository, BoardView, GameController) / `Shaders`(Droplet, Glass) / `Tests`(골든 520 + 레벨 + AI) / `Editor/Tools.cs`.
- 장면·재질은 `Tools.BuildScene`이 코드로 생성. 연출 확인은 `Tools.Shots` → `Shots/*.png` (저장소 밖).
- 힌트 탐색(`Solver`)은 탐색량 한도 15만 노드 + 할당 없는 탭 (WebGL 한 프레임 안에서 돌기 때문). 한도를 넘으면 처음 판 + 저장된 정답.
- 원격 레벨: `public/_headers`로 `/levels/*` CORS 허용. 원격 교체·검증 실패 유지는 EditMode 테스트로 확인 (file:// 서버 흉내).
- 시안 HUD는 IMGUI 영문 (한글 폰트 없음). 레벨 intro 문구는 아직 화면에 안 나옴. 다음: 정식 UI + 한글 폰트, 대전 화면, 소리·진동, Android APK.
- WebGL 시안은 Cloudflare `pop-grid` 프로젝트의 `drops` 브랜치로 배포: `npx wrangler pages deploy unity/Builds/WebGL --project-name pop-grid --branch drops`.
- 헤드리스 Chrome 캡처 주의: mac에서 창 최소 너비가 500px라 412px로 찍으면 오른쪽이 잘려 보임 (게임 문제 아님).

## 작업 시 주의

- `public/index.html`은 단일 파일. 맨 앞 `<script id="engine">` 블록이 규칙/생성/탐색 엔진(DOM 없음, `window.E`로 노출),
  두 번째 스크립트가 UI. 엔진만 Node로 떼어 테스트하려면 첫 스크립트 내용을 추출해 `module.exports=window.E` 붙이면 됨.
- 생성 함수들은 탐색량 상한(budget)이 있음. 5×5에서 두 번째 해법 길이 계산이 오래 걸리면 상한 안에서 포기하고 "나머지 ★★"로 처리.
- 사용자와의 대화는 한국어.
