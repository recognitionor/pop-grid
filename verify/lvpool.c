// 레벨 후보 풀 생성 + 정확 지표 계산. 결과는 한 줄에 JSON 하나.
// gcc -O3 -march=native -o lvpool verify/lvpool.c -lm
// 판 비우기: ./lvpool pz  N 벽수 얼음수 최소par 최대par 개수 시드
// ★ 구출:    ./lvpool rs  N 벽수 ★수   최소par 최대par 개수 시드
#include "lvcore.h"
#include <time.h>

static unsigned long long rs = 88172645463325252ULL;
static inline unsigned xr(void) { rs ^= rs << 13; rs ^= rs >> 7; rs ^= rs << 17; return (unsigned)(rs >> 11); }
static inline int rnd(int n) { return xr() % n; }

// 역생성: 빈 판(얼음 후보 포함)에서 k번 역탭. 정답이 보장된 판.
static int revGen(Bd *b, St *s, int k) {
  *s = (St){0, 0}; int made = 0;
  for (int step = 0; step < k * 20 && made < k; step++) {
    int i = b->tapc[rnd(b->ntap)]; St n = *s; int ok = 1, pop = 0;
    for (int q = 0; q < b->tn[i]; q++) {
      int t = b->tcell[i][q], a = b->tadd[i][q], f = gv(s->v, t); n.v &= ~(3ULL << (2 * t));
      if (f - a >= 0) n.v |= (uint64_t)(f - a) << (2 * t);
      else if (f == 0) { n.v |= (uint64_t)(4 - a + rnd(a)) << (2 * t); pop++; }
      else { ok = 0; break; }
    }
    if (!ok || !pop) continue; *s = n; made++;
  }
  return made == k && !clearedS(s);
}
// 사람 흉내 탐욕 플레이어: 매번 "판에 남은 양(값 합 + 얼음×4)"이 가장 줄어드는 칸, 동점은 무작위.
// 반환: 클리어까지 걸린 수 (limit 넘으면 99)
static int greedyRun(const Bd *b, St s, int limit) {
  for (int m = 1; m <= limit; m++) {
    int best = 1 << 30, cand[25], nc = 0;
    for (int q = 0; q < b->ntap; q++) {
      int i = b->tapc[q]; St x = s;
      if (b->mode == 1) { if (goalTapS(b, &s, i)) return m; }
      tapS(b, &x, i);
      int sc = 0; for (int c = 0; c < b->nc; c++) sc += gv(x.v, c) + 4 * (x.ice >> c & 1);
      if (b->mode == 1) { // 구출: ★ 칸을 3 근처로 키우고 다른 칸은 낮추는 쪽
        sc = 0; for (int c = 0; c < b->nc; c++) { int v = gv(x.v, c); sc += (b->Tmask >> c & 1) ? 4 * (3 - v) : v; }
      }
      if (sc < best) { best = sc; nc = 0; }
      if (sc == best) cand[nc++] = i;
    }
    tapS(b, &s, cand[rnd(nc)]);
    if (b->mode == 0 && clearedS(&s)) return m;
  }
  return 99;
}
static void emit(const Bd *b, const St *s, uint32_t ice0, const char *mode, int nIce) {
  ttClear(); NODES = 0;
  int maxPar = b->N == 5 ? 6 : (D4 && b->N == 4 && b->wall == 0) ? 10 : 8, extra = (b->N == 5 ? 2 : 3);
  Sol r = analyze(b, s, maxPar, extra);
  if (r.par < 1 || TTfull) return;
  int sol[16]; onePath(b, s, r.par, sol);
  int sets = distinctSets(b, s, r.par);
  // 첫 수 중 최적 경로에 있는 칸 비율
  int good = 0;
  for (int q = 0; q < b->ntap; q++) {
    int i = b->tapc[q]; St x = *s;
    if (b->mode == 1) { if (goalTapS(b, s, i)) { if (r.par == 1) good++; continue; } }
    tapS(b, &x, i); if (r.par > 1 && cntPaths(b, &x, r.par - 1) > 0) good++;
  }
  double bits = r.par * log2((double)b->ntap) - log2(r.nopt);
  int g3 = 0, g2 = 0, G = 200, lim2 = r.next > 0 ? r.next : r.par + extra;
  for (int t = 0; t < G; t++) { int m = greedyRun(b, *s, lim2); if (m <= r.par) g3++; if (m <= lim2) g2++; }
  printf("{\"mode\":\"%s\",\"N\":%d,\"par\":%d,\"next\":%d,\"nopt\":%.0f,\"sets\":%d,\"good\":%d,\"ntap\":%d,\"bits\":%.2f,\"greedy3\":%.3f,\"greedy2\":%.3f,\"nodes\":%llu,\"v\":[",
         mode, b->N, r.par, r.next, r.nopt, sets, good, b->ntap, bits, (double)g3 / G, (double)g2 / G, (unsigned long long)NODES);
  for (int c = 0; c < b->nc; c++) printf("%s%d", c ? "," : "", gv(s->v, c));
  printf("],\"ice\":["); for (int c = 0; c < b->nc; c++) printf("%s%d", c ? "," : "", ice0 >> c & 1);
  printf("],\"wall\":["); for (int c = 0; c < b->nc; c++) printf("%s%d", c ? "," : "", b->wall >> c & 1);
  printf("],\"T\":["); for (int k = 0; k < b->nT; k++) printf("%s%d", k ? "," : "", b->T[k]);
  printf("],\"sol\":["); for (int k = 0; k < r.par; k++) printf("%s%d", k ? "," : "", sol[k]);
  printf("]}\n"); fflush(stdout);
  (void)nIce;
}
int main(int argc, char **argv) {
  if (argc < 9) { fprintf(stderr, "usage\n"); return 1; }
  const char *mode = argv[1]; int N = atoi(argv[2]), nW = atoi(argv[3]), nX = atoi(argv[4]);
  int pmin = atoi(argv[5]), pmax = atoi(argv[6]), count = atoi(argv[7]); rs ^= (unsigned long long)atoi(argv[8]) * 0x9E3779B97F4A7C15ULL; xr(); xr();
  ttInit(N == 5 ? 25 : 24); d4Load();
  int nc = N * N, out = 0, tries = 0;
  while (out < count && tries < count * 400) {
    tries++;
    uint32_t wall = 0; for (int w = 0; w < nW;) { int c = rnd(nc); if (!(wall >> c & 1)) { wall |= 1u << c; w++; } }
    Bd b; bdInit(&b, N, wall);
    St s;
    if (!strcmp(mode, "pz") || !strcmp(mode, "pzi")) {
      // 낮은 par는 역생성, 4x4 높은 par는 무작위 판도 섞음
      int k = pmin + rnd(pmax - pmin + 1);
      if (N == 4 && nW == 0 && D4 && nX == 0) { // 표가 있으면: 무작위 판 중 최소 수가 범위 안인 것 (치우침 없는 표본)
        do { s = (St){0, 0}; for (int c = 0; c < nc; c++) s.v |= (uint64_t)rnd(4) << (2 * c); } while (d4(s.v) < pmin || d4(s.v) > pmax);
      }
      else if (N == 4 && nW == 0 && k >= 7 && rnd(2)) { s = (St){0, 0}; for (int c = 0; c < nc; c++) s.v |= (uint64_t)rnd(4) << (2 * c); }
      else if (!revGen(&b, &s, k)) continue;
      // 얼음: 값 0인 칸에만 (값 있는 칸의 얼음은 규칙상 아무 의미 없음)
      int z[25], nz = 0; for (int c = 0; c < nc; c++) if (!(wall >> c & 1) && !gv(s.v, c)) z[nz++] = c;
      if (nz < nX) continue;
      for (int x = 0; x < nz; x++) { int j = x + rnd(nz - x); int t = z[j]; z[j] = z[x]; z[x] = t; }
      if (!strcmp(mode, "pzi")) {
        // 얼음을 하나씩: 넣었을 때 (par, 최적 순서 수)가 바뀌는 칸에만 둠 → 장식용 얼음 없음
        int placed = 0;
        for (int q = 0; q < nz && placed < nX; q++) {
          St t = s; t.ice |= 1u << z[q];
          int p0 = 0, p1 = 0; double n0 = 0, n1 = 0;
          ttClear(); for (int d = 1; d <= pmax + 1; d++) { double c = cntPaths(&b, &s, d); if (c > 0) { p0 = d; n0 = c; break; } }
          ttClear(); for (int d = 1; d <= pmax + 1; d++) { double c = cntPaths(&b, &t, d); if (c > 0) { p1 = d; n1 = c; break; } }
          if (TTfull) break;
          if (p0 != p1 || n0 != n1) { s = t; placed++; }
        }
        if (placed < nX) continue;
      } else for (int x = 0; x < nX; x++) s.ice |= 1u << z[x];
      if (clearedS(&s)) continue;
      // 빠른 거르기: par 범위
      ttClear(); int okp = 0; for (int d = 1; d <= pmax; d++) if (cntPaths(&b, &s, d) > 0) { okp = d >= pmin; break; }
      if (!okp || TTfull) continue;
      emit(&b, &s, s.ice, "pz", nX);
    } else {
      b.mode = 1;
      for (int c = 0; c < nc; c++) if (!(wall >> c & 1)) { int r = rnd(100); s.v |= (uint64_t)(r < 20 ? 0 : r < 45 ? 1 : r < 75 ? 2 : 3) << (2 * c); }
      s.ice = 0;
      // ★ nX개: 한 탭 범위(누를 수 있는 칸 중심 3x3) 안에서 고름
      int ctr = b.tapc[rnd(b.ntap)]; int cand[9], ncand = 0;
      for (int q = 0; q < b.tn[ctr]; q++) cand[ncand++] = b.tcell[ctr][q];
      if (ncand < nX) continue;
      for (int x = 0; x < nX; x++) { int j = x + rnd(ncand - x); int t = cand[j]; cand[j] = cand[x]; cand[x] = t; }
      b.nT = nX; b.Tmask = 0; for (int x = 0; x < nX; x++) { b.T[x] = cand[x]; b.Tmask |= 1u << cand[x]; }
      ttClear(); int okp = 0; for (int d = 1; d <= pmax; d++) if (cntPaths(&b, &s, d) > 0) { okp = d >= pmin; break; }
      if (!okp || TTfull) continue;
      emit(&b, &s, 0, mode, 0);
    }
    out++;
  }
  return 0;
}
