# 물방울 대전 서버

Cloudflare Worker + Durable Objects. 배포 주소: https://pop-grid-server.recognitionor.workers.dev

| 경로 | 내용 |
|---|---|
| `POST /register` | 기기별 익명 계정 `{ id, token, nick, rating }`. 닉네임은 생성만 (자유 입력 없음) |
| `GET /me?id&token` | 프로필: 승·패·무, 점수(Elo, 시작 1000), 최근 20판 |
| `WS /match?id&token` | 대기실. 점수 차 100 + 초당 40 범위에서 상대를 찾고, 7~9초 안에 없으면 AI로 채움 → `{ type: "matched", room, opp }` |
| `WS /room/<room>?id&token` | 대전방. 서버가 모든 판정 (클라이언트는 `{ type: "move", cell }`만). 한 수 15초(첫 수 20초), 넘기면 서버가 대신 둠. 끊겨도 다시 접속하면 이어서 |

- 규칙: `src/rules.js` (웹 엔진·Unity Core와 같은 결과 → `test/golden.test.mjs`가 `design/golden.json` 대전 120케이스로 확인)
- AI 상대: 사람과 같은 닉네임 생성기, 내 점수 ±60, 생각 시간 0.9~3.2초(첫 수·마지막 수는 +0.8초). 세기는 내 점수에 맞춤 (처음 3판은 쉬움, 점수가 오를수록 대등, AI에게 연달아 지면 한 단계 약하게). AI 여부는 서버 안에만 있고 클라이언트에 보내지 않음. 점수·전적은 사람 상대와 똑같이 반영.
- 알람 주의: Durable Object 알람이 예정보다 1ms 미만 일찍 울릴 수 있음 → 판정에 60ms 여유, 다시 맞출 때 최소 30ms 뒤 (안 그러면 수십 초 멈춤).

```bash
cd server
node --test test/golden.test.mjs   # 규칙·AI·점수
npx wrangler deploy
node test/live.mjs                 # 배포본 시나리오: 사람 둘 매칭, AI 채우기, 재접속, 시간 초과, 차례 검사
node test/botgaps.mjs              # AI가 두기까지 걸린 시간
```
