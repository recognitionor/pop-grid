// ★ k개 구출: 한 번의 탭으로 ★ k칸'만' 터뜨리기. 3x3 전체 판 × 가능한 모든 ★ 배치
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#define NS 262144
int A[9][9],nx[NS][9];unsigned short pm[NS][9];signed char d[NS];
int main(){for(int i=0;i<9;i++)for(int t=0;t<9;t++){int dr=abs(i/3-t/3),dc=abs(i%3-t%3);A[i][t]=(dr>1||dc>1)?0:(!dr&&!dc)?3:(!dr||!dc)?2:1;}
 for(int s=0;s<NS;s++){int v[9],x=s;for(int k=0;k<9;k++){v[k]=x&3;x>>=2;}for(int i=0;i<9;i++){int e=0,m=0;for(int k=8;k>=0;k--){int n=v[k]+A[i][k];if(n>3)m|=1<<k;e=e*4+(n>3?0:n);}nx[s][i]=e;pm[s][i]=m;}}
 // 어떤 탭이든 '정확히 이 집합만' 터질 수 있는 배치인지(이론상 가능 여부)
 for(int K=1;K<=9;K++){long tot=0,ok=0,h[40]={0},layouts=0,deadLayouts=0;
  for(int T=1;T<512;T++){if(__builtin_popcount(T)!=K)continue;layouts++;
    memset(d,-1,NS);long g=0;
    for(int s=0;s<NS;s++)for(int i=0;i<9;i++)if(pm[s][i]==T){d[s]=1;g++;break;}
    if(!g){deadLayouts++;tot+=NS;continue;}
    for(int l=1,ch=1;ch;l++){ch=0;for(int s=0;s<NS;s++)if(d[s]<0)for(int i=0;i<9;i++)if(pm[s][i]!=T&&d[nx[s][i]]==l){d[s]=l+1;ch=1;break;}}
    for(int s=0;s<NS;s++){tot++;if(d[s]>0){ok++;h[d[s]]++;}}}
  double avg=0;for(int k=1;k<40;k++)avg+=k*h[k];avg/=ok?ok:1;
  printf("★%d개: 배치 %ld가지(불가능 배치 %ld) | 구출 가능 %.1f%% | 평균 최소 %.2f수 |",K,layouts,deadLayouts,100.0*ok/tot,avg);
  for(int k=1;k<40;k++)if(h[k])printf(" %d수 %.0f%%",k,100.0*h[k]/ok);printf("\n");fflush(stdout);}
}
