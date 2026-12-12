// 레벨 분석 공통 엔진 (페이지 엔진과 같은 규칙, 독립 구현)
// 판: N x N (3~5), 칸 값 0~3, 벽(값 안 받음·탭 불가), 얼음(터지면 얼음과 값이 함께 0. 얼음이 남아 있으면 클리어 아님)
// 상태: v = 칸당 2비트, ice = 칸당 1비트
#pragma once
#include <stdio.h>
#include <stdlib.h>
#include <stdint.h>
#include <string.h>
#include <math.h>

typedef struct { uint64_t v; uint32_t ice; } St;
typedef struct {
  int N, nc, ntap, tapc[25];       // 누를 수 있는 칸 목록
  uint32_t wall;                    // 벽 비트
  int tn[25], tcell[25][9], tadd[25][9];
  int T[9], nT; uint32_t Tmask;     // 구출 모드 목표(★) 칸
  int mode;                         // 0 = 판 비우기, 1 = ★ 구출
} Bd;

static inline int gv(uint64_t v, int c) { return (v >> (2 * c)) & 3; }
static void bdInit(Bd *b, int N, uint32_t wall) {
  b->N = N; b->nc = N * N; b->wall = wall; b->ntap = 0; b->nT = 0; b->Tmask = 0; b->mode = 0;
  for (int i = 0; i < b->nc; i++) {
    b->tn[i] = 0;
    if (!(wall >> i & 1)) b->tapc[b->ntap++] = i;
    for (int t = 0; t < b->nc; t++) {
      int dr = abs(i / N - t / N), dc = abs(i % N - t % N);
      if (dr > 1 || dc > 1 || (wall >> t & 1)) continue;
      b->tcell[i][b->tn[i]] = t; b->tadd[i][b->tn[i]] = (!dr && !dc) ? 3 : (!dr || !dc) ? 2 : 1; b->tn[i]++;
    }
  }
}
// 탭: 반환 = 터진 칸 비트
static inline uint32_t tapS(const Bd *b, St *s, int i) {
  uint32_t p = 0;
  for (int k = 0; k < b->tn[i]; k++) {
    int t = b->tcell[i][k], nv = gv(s->v, t) + b->tadd[i][k];
    s->v &= ~(3ULL << (2 * t));
    if (nv > 3) { p |= 1u << t; s->ice &= ~(1u << t); }
    else s->v |= (uint64_t)nv << (2 * t);
  }
  return p;
}
static inline int clearedS(const St *s) { return s->v == 0 && s->ice == 0; }
// ★ 구출 성공 탭: 터지는 칸이 정확히 ★ 칸들 전부
static inline int goalTapS(const Bd *b, const St *s, int i) {
  uint32_t p = 0;
  for (int k = 0; k < b->tn[i]; k++) { int t = b->tcell[i][k]; if (gv(s->v, t) + b->tadd[i][k] > 3) p |= 1u << t; }
  return p == b->Tmask;
}
// 4x4 최소 수 표 (dist4.c 출력, 칸당 4비트). 환경변수 DIST4=경로 로 켜짐. 벽 없는 4x4에서만 사용.
#include <sys/mman.h>
#include <fcntl.h>
#include <unistd.h>
static const uint8_t *D4;
static void d4Load(void) {
  const char *p = getenv("DIST4"); if (!p) return;
  int fd = open(p, O_RDONLY); if (fd < 0) { fprintf(stderr, "DIST4 열기 실패\n"); return; }
  D4 = mmap(0, 1ULL << 31, PROT_READ, MAP_SHARED, fd, 0); if (D4 == MAP_FAILED) D4 = 0;
}
static inline int d4(uint64_t v) { uint32_t s = (uint32_t)v; uint8_t b = D4[s >> 1]; return (s & 1) ? b >> 4 : b & 15; }
// 하한: 더러운 칸(값>0 또는 얼음) 중 서로 체비셰프 거리 3 이상인 칸들의 묶음(한 탭으로 둘을 못 건드림)
static int lowerBound(const Bd *b, const St *s) {
  if (b->mode == 1) return 1;
  // 벽 없는 4x4: 값만 본 정확한 최소 수 (얼음은 터뜨릴 일만 늘리므로 여전히 하한)
  if (D4 && b->N == 4 && b->wall == 0) { int d = d4(s->v); return (s->ice && d < 1) ? 1 : d; }
  int pk[25], np = 0, dirty = 0;
  for (int c = 0; c < b->nc; c++) {
    if (!(gv(s->v, c) || (s->ice >> c & 1))) continue;
    dirty++;
    int ok = 1;
    for (int q = 0; q < np && ok; q++) {
      int dr = abs(c / b->N - pk[q] / b->N), dc = abs(c % b->N - pk[q] % b->N);
      if ((dr > dc ? dr : dc) < 3) ok = 0;
    }
    if (ok) pk[np++] = c;
  }
  int a = (dirty + 8) / 9;
  return np > a ? np : a;
}

// ---- 메모 테이블: (상태, 남은 수) -> 경로 수 ----
typedef struct { uint64_t v; uint32_t ice; int16_t d; int16_t used; double cnt; } Ent;
static Ent *TT; static uint64_t TTN, TTused; static int TTfull;
static void ttInit(int bits) { TTN = 1ULL << bits; TT = calloc(TTN, sizeof(Ent)); TTused = 0; }
static void ttClear(void) { memset(TT, 0, TTN * sizeof(Ent)); TTused = 0; TTfull = 0; }
static inline uint64_t hsh(const St *s, int d) {
  uint64_t h = s->v * 0x9E3779B97F4A7C15ULL ^ ((uint64_t)s->ice << 7) * 0xC2B2AE3D27D4EB4FULL ^ (uint64_t)d * 0x165667B19E3779F9ULL;
  h ^= h >> 31; h *= 0xD6E8FEB86659FD93ULL; h ^= h >> 32; return h;
}
static inline Ent *ttFind(const St *s, int d, int create) {
  uint64_t h = hsh(s, d) & (TTN - 1);
  for (int k = 0; k < 64; k++) {
    Ent *e = &TT[(h + k) & (TTN - 1)];
    if (!e->used) { if (!create) return NULL; if (TTused > TTN * 7 / 10) { TTfull = 1; return NULL; } e->used = 1; e->v = s->v; e->ice = s->ice; e->d = d; e->cnt = -1; TTused++; return e; }
    if (e->v == s->v && e->ice == s->ice && e->d == d) return e;
  }
  return NULL;
}
static uint64_t NODES;
// 정확히 d번 눌러서 (그 전에 끝나지 않고) 마지막 수에 목표 달성하는 순서의 개수
static double cntPaths(const Bd *b, const St *s, int d) {
  if (b->mode == 0) { if (clearedS(s)) return d == 0; if (d == 0) return 0; if (lowerBound(b, s) > d) return 0; }
  else if (d == 0) return 0;
  Ent *e = ttFind(s, d, 0); if (e && e->cnt >= 0) return e->cnt;
  NODES++;
  double c = 0;
  for (int q = 0; q < b->ntap; q++) {
    int i = b->tapc[q];
    if (b->mode == 1) { int g = goalTapS(b, s, i); if (d == 1) { c += g; continue; } if (g) continue; }
    St x = *s; tapS(b, &x, i); c += cntPaths(b, &x, d - 1);
  }
  e = ttFind(s, d, 1); if (e) e->cnt = c;
  return c;
}
typedef struct { int par, next; double nopt; } Sol;
static Sol analyze(const Bd *b, const St *s, int maxPar, int extra) {
  Sol r = {-1, -1, 0};
  for (int d = 1; d <= maxPar; d++) { double c = cntPaths(b, s, d); if (c > 0) { r.par = d; r.nopt = c; break; } }
  if (r.par < 0) return r;
  for (int d = r.par + 1; d <= r.par + extra; d++) if (cntPaths(b, s, d) > 0) { r.next = d; break; }
  return r;
}
// 최적 해 하나 (사전순 첫 번째)
static int onePath(const Bd *b, const St *s, int d, int *out) {
  for (int q = 0; q < b->ntap; q++) {
    int i = b->tapc[q];
    if (b->mode == 1) { int g = goalTapS(b, s, i); if (d == 1) { if (g) { out[0] = i; return 1; } continue; } if (g) continue; }
    St x = *s; tapS(b, &x, i);
    if (cntPaths(b, &x, d - 1) > 0) { out[0] = i; return d == 1 ? 1 : onePath(b, &x, d - 1, out + 1); }
  }
  return 0;
}
// 서로 다른 칸 조합(순서 무시) 수: 최적 해를 전부 나열해 정렬된 다중집합 해시로 셈
static uint64_t setH[1 << 16]; static int nSetH; static long setVisits;
static void enumSets(const Bd *b, const St *s, int d, int *path, int depth) {
  if (nSetH >= 3000 || ++setVisits > 3000000) return;
  if (d == 0) {
    int t[16]; memcpy(t, path, depth * sizeof(int));
    for (int a = 1; a < depth; a++) for (int c = a; c > 0 && t[c] < t[c - 1]; c--) { int z = t[c]; t[c] = t[c - 1]; t[c - 1] = z; }
    uint64_t h = 1469598103934665603ULL; for (int a = 0; a < depth; a++) { h ^= t[a] + 1; h *= 1099511628211ULL; }
    for (int a = 0; a < nSetH; a++) if (setH[a] == h) return;
    setH[nSetH++] = h; return;
  }
  for (int q = 0; q < b->ntap; q++) {
    int i = b->tapc[q];
    if (b->mode == 1) { int g = goalTapS(b, s, i); if (d == 1) { if (g) { path[depth] = i; enumSets(b, s, 0, path, depth + 1); } continue; } if (g) continue; }
    St x = *s; tapS(b, &x, i);
    if (cntPaths(b, &x, d - 1) > 0) { path[depth] = i; enumSets(b, &x, d - 1, path, depth + 1); }
  }
}
static int distinctSets(const Bd *b, const St *s, int par) { int path[16]; nSetH = 0; setVisits = 0; enumSets(b, s, par, path, 0); return nSetH; }
