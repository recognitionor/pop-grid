// 고른 레벨 재검산 + 장애물 의미 검사
// 입력(한 줄에 판 하나): mode(0=판비우기,1=구출) N nT T... v[nc] ice[nc] wall[nc]
// 출력: par next nopt sets | 장애물마다 "w칸:par/sets" 또는 "i칸:par/sets" (그 장애물을 없앴을 때)
#include "lvcore.h"
int main(void) {
  ttInit(25); d4Load();
  int mode, N;
  while (scanf("%d %d", &mode, &N) == 2) {
    int nT, T[9], nc = N * N, v[25], ice[25], wl[25];
    scanf("%d", &nT); for (int k = 0; k < nT; k++) scanf("%d", &T[k]);
    for (int c = 0; c < nc; c++) scanf("%d", &v[c]);
    for (int c = 0; c < nc; c++) scanf("%d", &ice[c]);
    for (int c = 0; c < nc; c++) scanf("%d", &wl[c]);
    int maxPar = N == 5 ? 6 : 8, extra = N == 5 ? 2 : 3;
    { int anyWall = 0; for (int c = 0; c < nc; c++) anyWall |= wl[c]; if (D4 && N == 4 && !anyWall) maxPar = 10; }
    // variant -1 = 원래 판, 그 외 = 해당 칸 장애물 제거
    for (int var = -1; var < nc; var++) {
      if (var >= 0 && !wl[var] && !ice[var]) continue;
      uint32_t wall = 0; St s = {0, 0};
      for (int c = 0; c < nc; c++) {
        if (wl[c] && c != var) wall |= 1u << c;
        s.v |= (uint64_t)v[c] << (2 * c);
        if (ice[c] && c != var) s.ice |= 1u << c;
      }
      Bd b; bdInit(&b, N, wall); b.mode = mode; b.nT = nT; b.Tmask = 0;
      for (int k = 0; k < nT; k++) { b.T[k] = T[k]; b.Tmask |= 1u << T[k]; }
      ttClear();
      if (var >= 0 && clearedS(&s)) { printf(" %c%d:0/0", wl[var] ? 'w' : 'i', var); continue; }
      Sol r = analyze(&b, &s, var < 0 ? maxPar : maxPar + 1, var < 0 ? extra : 0);
      int sets = r.par > 0 ? distinctSets(&b, &s, r.par) : 0;
      if (var < 0) printf("%d %d %.0f %d |", r.par, r.next, r.nopt, sets);
      else printf(" %c%d:%d/%d/%.0f", wl[var] ? 'w' : 'i', var, r.par, sets, r.nopt);
    }
    printf("\n"); fflush(stdout);
  }
}
