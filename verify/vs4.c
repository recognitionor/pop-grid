// 2인 대전 재검토: 난이도별 AI 강도, 선후공 공평성, "영원히 내 땅" 규칙 후보
// 페이지 규칙 그대로: 5x5, 초기값 rand(3)=0~2, 각자 10수(총 20수), 마지막 수는 상대 칸을 지우기만.
// gcc -O3 -march=native -o vs4 verify/vs4.c && ./vs4 3000
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <math.h>
#define N 5
#define NC 25
int A[NC][NC];
int RULE, MOVES = 20, LASTRULE = 1;
// RULE 0: 현재 규칙 (터뜨린 칸 = 내 땅, 상대 칸 뺏기 가능)
// RULE 1: 해석 A "누른 칸이 영원히 내 땅(돌)". 돌이 놓인 칸은 아무도 다시 못 누름. 값은 계속 받고 터지지만 주인은 안 바뀜.
//         그 밖의 터진 칸은 현재 규칙대로(뺏기 가능).
// RULE 2: 해석 A' 위와 같지만 돌 칸도 누를 수 있음(누른 사람이 주인이 되지는 않음, 이미 잠겨 있으면 그대로).
// RULE 3: 해석 B "터뜨린 칸이 영원히 내 땅". 이미 주인 있는 칸은 터져도 주인 그대로(뺏기 없음).
typedef struct { signed char v[NC], o[NC], lk[NC]; int m; } G;
static unsigned long long rs = 88172645463325252ULL;
static inline unsigned xr(void) { rs ^= rs << 13; rs ^= rs >> 7; rs ^= rs << 17; return (unsigned)(rs >> 11); }
static inline int rnd(int n) { return xr() % n; }
static inline int mover(const G *g) { return g->m % 2 + 1; } // 1 = 선공
static inline int legal(const G *g, int i) { return !(RULE == 1 && g->lk[i]); }
static int doMove(G *g, int i) { // 반환: 주인이 바뀐 칸 수
  int p = mover(g), last = LASTRULE && (g->m == MOVES - 1), ch = 0;
  if ((RULE == 1 || RULE == 2) && !g->lk[i]) { g->lk[i] = p; if (g->o[i] != p) ch++; g->o[i] = p; }
  for (int k = 0; k < NC; k++) {
    if (!A[i][k]) continue;
    int n = g->v[k] + A[i][k];
    if (n <= 3) { g->v[k] = n; continue; }
    g->v[k] = 0;
    int o = g->o[k], no;
    if ((RULE == 1 || RULE == 2) && g->lk[k]) no = o;
    else if (RULE == 3 && o) no = o;
    else if (last && o == 3 - p) no = 0;
    else no = p;
    if (no != o) ch++;
    g->o[k] = no;
  }
  g->m++;
  return ch;
}
static inline int diff(const G *g, int p) { int d = 0; for (int k = 0; k < NC; k++) d += (g->o[k] == p) - (g->o[k] == 3 - p); return d; }

// 탐색 (알파베타, 루트 플레이어 관점 땅 차이)
static int ab(const G *g, int d, int p, int a, int b) {
  if (d == 0 || g->m >= MOVES) return diff(g, p);
  int me = mover(g) == p;
  int best = me ? -999 : 999;
  for (int i = 0; i < NC; i++) {
    if (!legal(g, i)) continue;
    G c = *g; doMove(&c, i);
    int s = ab(&c, d - 1, p, a, b);
    if (me) { if (s > best) best = s; if (best > a) a = best; }
    else { if (s < best) best = s; if (best < b) b = best; }
    if (a >= b) break;
  }
  return best;
}
// 에이전트: 0 무작위 / 1 쉬움(탐욕+EPS 무작위) / 2 탐욕 / 3 페이지 AI(2수 앞, 0.7) / 4 미니맥스 깊이2 / 5 깊이3 / 6 깊이4
double EPS = 0.4;
static int pick(const G *g, int type) {
  int p = mover(g), mv[NC], n = 0;
  for (int i = 0; i < NC; i++) if (legal(g, i)) mv[n++] = i;
  if (type == 0 || (type == 1 && (xr() % 1000) < EPS * 1000)) return mv[rnd(n)];
  double best = -1e9; int bi = mv[0];
  for (int q = 0; q < n; q++) {
    int i = mv[q]; G c = *g; doMove(&c, i);
    double s;
    if (type <= 2) s = diff(&c, p);
    else if (type == 3) {
      double d = diff(&c, p), worst = 0;
      if (c.m < MOVES) for (int j = 0; j < NC; j++) { if (!legal(&c, j)) continue; G c2 = c; doMove(&c2, j); double loss = d - diff(&c2, p); if (loss > worst) worst = loss; }
      s = d - 0.7 * worst;
    } else s = ab(&c, type - 4 + 1, p, -999, 999);
    s += (xr() % 1000) * 1e-4; // 동점 무작위 (페이지는 0~0.1)
    if (s > best) { best = s; bi = i; }
  }
  return bi;
}
typedef struct { int w1, w2, dr; double margin, flip, leadCh, lead16, unclaimed, deadFrom, chPer[40]; } R;
static R match(int t1, int t2, int games) {
  R r; memset(&r, 0, sizeof r);
  for (int gi = 0; gi < games; gi++) {
    G g; memset(&g, 0, sizeof g);
    for (int k = 0; k < NC; k++) g.v[k] = rnd(3);
    int lastLead = 0, l16 = 0, before = 0, lastCh = 0;
    for (int m = 0; m < MOVES; m++) {
      before = diff(&g, 1);
      int i = pick(&g, mover(&g) == 1 ? t1 : t2);
      int ch = doMove(&g, i);
      r.chPer[m] += ch; if (ch) lastCh = m + 1;
      int d = diff(&g, 1), lead = d > 0 ? 1 : d < 0 ? -1 : 0;
      if (lead && lastLead && lead != lastLead) r.leadCh++;
      if (lead) lastLead = lead;
      if (m == MOVES - 5) l16 = lead; // 16수 뒤(마지막 4수 전) 앞선 쪽
    }
    int d = diff(&g, 1), res = d > 0 ? 1 : d < 0 ? -1 : 0, b = before > 0 ? 1 : before < 0 ? -1 : 0;
    if (res > 0) r.w1++; else if (res < 0) r.w2++; else r.dr++;
    if (b != res) r.flip++;
    if (l16 && l16 == res) r.lead16++;
    r.margin += d;
    int un = 0; for (int k = 0; k < NC; k++) un += g.o[k] == 0; r.unclaimed += un;
    r.deadFrom += lastCh;
  }
  r.margin /= games; r.flip /= games; r.leadCh /= games; r.lead16 /= games; r.unclaimed /= games; r.deadFrom /= games;
  for (int m = 0; m < MOVES; m++) r.chPer[m] /= games;
  return r;
}
static double ci(int games) { return 1.96 * sqrt(0.25 / games) * 100; }
static void line(const char *nm, R r, int games) {
  printf("  %-26s 선공 %5.1f%%  후공 %5.1f%%  무 %5.1f%%  | 막수로 뒤집힘 %4.1f%%  리드교체 %.2f회  16수 리더 승 %4.1f%%  남은 빈칸 %.1f  마지막 변동 %.1f수째\n",
         nm, 100.0 * r.w1 / games, 100.0 * r.w2 / games, 100.0 * r.dr / games, 100 * r.flip, r.leadCh, 100 * r.lead16, r.unclaimed, r.deadFrom);
}
const char *NM[] = {"무작위", "쉬움(탐욕+40%무작위)", "탐욕(1수)", "현재AI(2수,0.7)", "미니맥스2", "미니맥스3", "미니맥스4"};
int main(int argc, char **argv) {
  int G0 = argc > 1 ? atoi(argv[1]) : 3000;
  const char *part = argc > 2 ? argv[2] : "all";
  for (int i = 0; i < NC; i++) for (int t = 0; t < NC; t++) {
    int dr = abs(i / N - t / N), dc = abs(i % N - t % N);
    A[i][t] = (dr > 1 || dc > 1) ? 0 : (!dr && !dc) ? 3 : (!dr || !dc) ? 2 : 1;
  }
  printf("판 수 %d, 95%% 오차 약 ±%.1f%%p\n", G0, ci(G0));
  if (!strcmp(part, "all") || !strcmp(part, "ai")) {
    RULE = 0;
    printf("\n[1] AI 강도표 (현재 규칙). 행 AI의 승률 = 양쪽 자리 바꿔 각 %d판, 무승부 0.5승\n", G0);
    int ts[] = {0, 1, 2, 3, 4, 5, 6}, nt = 7;
    printf("%-24s", ""); for (int b = 0; b < nt; b++) printf("%12s", NM[ts[b]]); printf("\n");
    for (int a = 0; a < nt; a++) {
      printf("%-24s", NM[ts[a]]);
      for (int b = 0; b < nt; b++) {
        if (a == b) { printf("%12s", "-"); continue; }
        int g = (ts[a] >= 6 || ts[b] >= 6) ? G0 / 5 : G0;
        R x = match(ts[a], ts[b], g), y = match(ts[b], ts[a], g);
        double w = (x.w1 + y.w2 + 0.5 * (x.dr + y.dr)) / (2.0 * g);
        printf("%11.1f%%", 100 * w);
      }
      printf("\n"); fflush(stdout);
    }
  }
  if (!strcmp(part, "all") || !strcmp(part, "seat")) {
    RULE = 0;
    printf("\n[2] 선후공 (현재 규칙, 같은 실력끼리)\n");
    for (int t = 0; t <= 6; t++) { int g = t >= 6 ? G0 / 5 : G0; line(NM[t], match(t, t, g), g); fflush(stdout); }
    LASTRULE = 0;
    printf("  (참고: 마지막 턴 규칙 없을 때)\n");
    for (int t = 1; t <= 5; t++) line(NM[t], match(t, t, G0), G0);
    LASTRULE = 1;
  }
  if (!strcmp(part, "all") || !strcmp(part, "perm")) {
    const char *RN[] = {"현재 규칙", "A: 누른 칸=영구 돌(재탭 불가)", "A': 누른 칸 영구(재탭 가능)", "B: 터뜨린 칸 영구(뺏기 없음)"};
    for (RULE = 0; RULE <= 3; RULE++) for (LASTRULE = 1; LASTRULE >= 0; LASTRULE--) {
      if (RULE == 3 && !LASTRULE) continue; // B는 뺏기가 없어 마지막 턴 규칙 무의미
      printf("\n[3] %s%s\n", RN[RULE], LASTRULE ? " + 마지막 턴 지우기" : " (마지막 턴 규칙 없음)");
      int lv[] = {1, 3, 5};
      for (int q = 0; q < 3; q++) { R r = match(lv[q], lv[q], G0); line(NM[lv[q]], r, G0);
        if (lv[q] == 3) { printf("    수별 평균 주인 바뀐 칸:"); for (int m = 0; m < MOVES; m++) printf(" %.1f", r.chPer[m]); printf("\n"); } }
      // 실력차가 결과에 반영되나
      R x = match(5, 1, G0), y = match(1, 5, G0);
      printf("    실력차: 미니맥스3 vs 쉬움 승률 %.1f%%\n", 100.0 * (x.w1 + y.w2 + 0.5 * (x.dr + y.dr)) / (2.0 * G0));
      x = match(3, 2, G0); y = match(2, 3, G0);
      printf("    실력차: 현재AI vs 탐욕 승률 %.1f%%\n", 100.0 * (x.w1 + y.w2 + 0.5 * (x.dr + y.dr)) / (2.0 * G0));
      fflush(stdout);
    }
  }
}
