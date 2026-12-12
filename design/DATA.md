# 레벨 데이터 형식과 원격 배포

레벨은 앱 업데이트 없이 바꿀 수 있게 **데이터 파일**로 다룹니다. 지금은 웹 프로토타입에 내장돼 있고, 같은 파일을 `public/levels/`에도 올려 두었습니다 (https://pop-grid.pages.dev/levels/manifest.json). 나중에 사내 스태틱 서버나 Firebase로 옮길 때도 **파일은 그대로**, 올리는 곳만 바뀝니다.

## 파일 구성

| 파일 | 용도 |
|---|---|
| `design/levels.json` | 원본 (분석 지표 포함, 제작·검수용). 게임에는 안 보냄 |
| `public/levels/manifest.json` | 배포 목차: 데이터 버전, 팩 목록, 팩별 크기·sha256 |
| `public/levels/puzzle-001-050.json` … | 팩 (50판 단위, 각 15KB 안팎) |
| `public/levels/rescue-001-050.json` … | 〃 |

만들기: `python3 verify/lvpack.py` (levels.json → public/levels/)

## manifest.json

```json
{
 "schemaVersion": 1,
 "dataVersion": "20261212-1",
 "packs": [
  {"mode": "puzzle", "file": "puzzle-001-050.json", "first": 1, "last": 50, "count": 50, "bytes": 14873, "sha256": "…"}
 ],
 "totals": {"puzzle": 200, "rescue": 100}
}
```

- `schemaVersion`: 형식이 바뀌면 올림. 앱은 자기가 아는 버전보다 크면 원격 데이터를 쓰지 않고 내장 데이터를 씀.
- `dataVersion`: 레벨 내용이 바뀔 때마다 새 값. 앱은 이 값이 바뀌었을 때만 팩을 받음.

## 레벨 한 판

```json
{"id":"p3fa91c0e","stage":12,"chapter":2,"chapterName":"3×3 심화","N":3,
 "v":[0,3,2,3,1,2,1,1,3],"ice":[0,0,0,0,0,0,0,0,0],"wall":[0,0,0,0,0,0,0,0,0],
 "par":4,"next":5,"sol":[5,6,0,8],"intro":"…"}
```

| 필드 | 뜻 |
|---|---|
| `id` | **판 모양의 해시** (회전·뒤집기를 정규화한 뒤 sha1 앞 8자, 판 비우기 `p`, 구출 `r` 접두). 순서를 바꾸거나 판을 교체해도 같은 판이면 같은 id → **저장된 별·기록은 id로 묶을 것** (스테이지 번호로 묶으면 순서가 바뀔 때 별이 다른 판에 붙음) |
| `stage`, `chapter`, `chapterName` | 화면 표시용 순서와 장 |
| `N` | 판 크기 (3~5). 칸 번호 = 행 × N + 열 |
| `v`, `ice`, `wall` | 칸 값(0~3), 얼음(0/1), 벽(0/1). 길이 N×N |
| `T` | (구출만) ★ 칸 번호 목록 |
| `par` | 최소 수 = 별 3개 기준 |
| `next` | 별 2개 기준 (두 번째로 짧은 실제 해법 길이). `-1`이면 par보다 길면 모두 별 2개 |
| `sol` | 최적 해 하나 (힌트용) |
| `intro` | (선택) 그 판에서 보여줄 새 요소 안내 문구 |

## 앱이 받는 순서 (권장)

1. 앱에는 **출시 시점 데이터를 내장**해 둔다 (오프라인·첫 실행 대비).
2. 실행 시 `manifest.json`을 받아 `schemaVersion`이 지원 범위인지, `dataVersion`이 내장/캐시와 다른지 확인.
3. 다르면 바뀐 팩만 받고 **sha256을 확인**한 뒤 캐시에 저장. 하나라도 실패하면 이전 데이터를 그대로 씀 (일부만 바뀐 상태 금지).
4. 진행 저장(별, 마지막 위치)은 `id` 기준. 원격으로 판이 빠지면 그 판의 기록은 남겨 두되 표시만 안 함.

## 올릴 곳별 메모

| 방식 | 방법 | 주의 |
|---|---|---|
| 정적 호스팅 (지금) | `public/levels/`를 그대로 배포. **CORS 헤더 필요** (`public/_headers`: `/levels/*`에 `Access-Control-Allow-Origin: *`) — 웹 빌드가 다른 주소에서 받을 때 | 캐시 헤더: manifest는 짧게(예: 5분), 팩은 파일명에 버전을 넣거나 길게 |
| 사내 스태틱 서버 | 같은 파일 업로드, 또는 표(시트)로 관리하려면 한 판 = 한 행으로 펼침 (`v`/`ice`/`wall`/`T`/`sol`은 문자열로) | 시트로 바꿀 때 변환 스크립트 필요 (요청 시 작성) |
| Firebase | Hosting 또는 Storage에 같은 파일 (Hosting은 `firebase.json` headers, Storage는 버킷 CORS 설정으로 위와 같은 허용 필요). Remote Config에는 `dataVersion`과 manifest 주소만 두는 것을 권장 | Remote Config 값 하나에 레벨 전체를 넣지 말 것 (크기 제한·수정 이력 관리가 어려움) |
