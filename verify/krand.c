// 아무렇게나 눌렀을 때 60번 안에 구출되는 비율 (3x3, 무작위 판 × 무작위 ★ 배치)
#include <stdio.h>
#include <stdlib.h>
int A[9][9];
int main(){srand(1);for(int i=0;i<9;i++)for(int t=0;t<9;t++){int dr=abs(i/3-t/3),dc=abs(i%3-t%3);A[i][t]=(dr>1||dc>1)?0:(!dr&&!dc)?3:(!dr||!dc)?2:1;}
 for(int K=1;K<=6;K++){int succ=0,R=20000;for(int r=0;r<R;r++){int v[9];for(int k=0;k<9;k++)v[k]=rand()%4;int T;do{T=rand()&511;}while(__builtin_popcount(T)!=K);
   for(int step=0;step<60;step++){int i=rand()%9,m=0;for(int k=0;k<9;k++){int n=v[k]+A[i][k];if(n>3){m|=1<<k;v[k]=0;}else v[k]=n;}if(m==T){succ++;break;}}}
  printf("★%d개: 아무렇게나 60번 눌러 구출되는 비율 %.0f%%\n",K,100.0*succ/R);}}
