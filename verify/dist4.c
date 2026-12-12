// 4x4 (벽·얼음 없음) 판 4,294,967,296개 전부의 "0판까지 최소 수" 표 만들기 (칸당 4비트, 약 2GB 파일)
// 역방향 BFS (all4.c와 같은 방식), pthread 병렬.
// clang -O3 -march=native -o dist4 verify/dist4.c -lpthread && ./dist4 /경로/dist4.bin
// 표 읽기: byte = tbl[s>>1], 거리 = (s&1) ? byte>>4 : byte&15   (s = 칸 k의 값이 비트 2k..2k+1)
#include <stdio.h>
#include <stdlib.h>
#include <stdint.h>
#include <string.h>
#include <time.h>
#include <pthread.h>
#define N 4
#define NC 16
#define NS (1ULL << 32)
#define W (NS / 64)
#define NT 10
static uint64_t *vis, *cur, *nxt; static uint8_t *dist;
static int tc[NC][9], ta[NC][9], tn[NC];
static inline void setnext(uint32_t s) {
  uint64_t b = 1ULL << (s & 63), w = s >> 6;
  if (vis[w] & b) return;
  if (!(nxt[w] & b)) __atomic_fetch_or(&nxt[w], b, __ATOMIC_RELAXED);
}
static void expand(uint32_t t, int i) {
  int c[9], opt[9][3], no[9], n = tn[i];
  for (int k = 0; k < n; k++) {
    int cell = tc[i][k], a = ta[i][k], f = (t >> (2 * cell)) & 3; c[k] = cell;
    if (f == 0) { no[k] = a; for (int j = 0; j < a; j++) opt[k][j] = 4 - a + j; }
    else if (f >= a) { no[k] = 1; opt[k][0] = f - a; }
    else return;
  }
  uint32_t base = t; for (int k = 0; k < n; k++) base &= ~(3u << (2 * c[k]));
  int idx[9] = {0};
  while (1) {
    uint32_t s = base; for (int k = 0; k < n; k++) s |= (uint32_t)opt[k][idx[k]] << (2 * c[k]);
    setnext(s);
    int k = 0; while (k < n) { if (++idx[k] < no[k]) break; idx[k] = 0; k++; }
    if (k == n) break;
  }
}
static int LVL; static uint64_t CNT[NT];
static void *work1(void *a) { long id = (long)a; uint64_t lo = W * id / NT, hi = W * (id + 1) / NT;
  for (uint64_t w = lo; w < hi; w++) { uint64_t x = cur[w]; while (x) { int b = __builtin_ctzll(x); x &= x - 1; uint32_t t = (uint32_t)((w << 6) | b); for (int i = 0; i < NC; i++) expand(t, i); } }
  return 0; }
static void *work2(void *a) { long id = (long)a; uint64_t lo = W * id / NT, hi = W * (id + 1) / NT, c = 0;
  for (uint64_t w = lo; w < hi; w++) { uint64_t x = nxt[w] & ~vis[w]; nxt[w] = x; vis[w] |= x; c += __builtin_popcountll(x);
    while (x) { int b = __builtin_ctzll(x); x &= x - 1; uint64_t s = (w << 6) | b; uint8_t *p = &dist[s >> 1]; *p |= (s & 1) ? (LVL << 4) : LVL; } }
  CNT[id] = c; return 0; }
static void par(void *(*f)(void *)) { pthread_t th[NT]; for (long i = 0; i < NT; i++) pthread_create(&th[i], 0, f, (void *)i); for (int i = 0; i < NT; i++) pthread_join(th[i], 0); }
int main(int argc, char **argv) {
  if (argc < 2) { puts("usage: dist4 out.bin"); return 1; }
  for (int i = 0; i < NC; i++) { tn[i] = 0; for (int t = 0; t < NC; t++) { int dr = abs(i / N - t / N), dc = abs(i % N - t % N); if (dr > 1 || dc > 1) continue; tc[i][tn[i]] = t; ta[i][tn[i]] = (!dr && !dc) ? 3 : (!dr || !dc) ? 2 : 1; tn[i]++; } }
  vis = calloc(W, 8); cur = calloc(W, 8); nxt = calloc(W, 8); dist = calloc(NS / 2, 1);
  if (!vis || !cur || !nxt || !dist) { puts("mem"); return 1; }
  cur[0] = 1; vis[0] = 1; uint64_t total = 1; time_t t0 = time(0);
  for (LVL = 1;; LVL++) {
    par(work1); par(work2);
    uint64_t cnt = 0; for (int i = 0; i < NT; i++) cnt += CNT[i];
    if (!cnt) break; total += cnt;
    printf("%2d수: %llu판 (누적 %.4f%%) [%lds]\n", LVL, (unsigned long long)cnt, 100.0 * total / NS, (long)(time(0) - t0)); fflush(stdout);
    uint64_t *tmp = cur; cur = nxt; nxt = tmp; memset(nxt, 0, W * 8);
  }
  printf("못 깨는 판: %llu개\n", (unsigned long long)(NS - total));
  FILE *f = fopen(argv[1], "wb"); fwrite(dist, 1, NS / 2, f); fclose(f); puts("saved");
}
