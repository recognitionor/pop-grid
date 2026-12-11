// 의도한 규칙: 한 번의 탭으로 ★ 두 칸'만' 터지면 성공 (판을 비울 필요 없음). 3x3 전체 판 × ★쌍 36가지
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#define NS 262144
int A[9][9],nx[NS][9];unsigned short pm[NS][9];signed char d[NS];
int main(){for(int i=0;i<9;i++)for(int t=0;t<9;t++){int dr=abs(i/3-t/3),dc=abs(i%3-t%3);A[i][t]=(dr>1||dc>1)?0:(!dr&&!dc)?3:(!dr||!dc)?2:1;}
 for(int s=0;s<NS;s++){int v[9],x=s;for(int k=0;k<9;k++){v[k]=x&3;x>>=2;}for(int i=0;i<9;i++){int e=0,m=0;for(int k=8;k>=0;k--){int n=v[k]+A[i][k];if(n>3)m|=1<<k;e=e*4+(n>3?0:n);}nx[s][i]=e;pm[s][i]=m;}}
 long tot=0,ok=0,h[40]={0};
 for(int a=0;a<9;a++)for(int b=a+1;b<9;b++){int T=(1<<a)|(1<<b);memset(d,-1,NS);
   for(int s=0;s<NS;s++)for(int i=0;i<9;i++)if(pm[s][i]==T){d[s]=1;break;}
   for(int l=1,ch=1;ch;l++){ch=0;for(int s=0;s<NS;s++)if(d[s]<0)for(int i=0;i<9;i++)if(pm[s][i]!=T&&d[nx[s][i]]==l){d[s]=l+1;ch=1;break;}}
   for(int s=0;s<NS;s++){tot++;if(d[s]>0){ok++;h[d[s]]++;}}}
 printf("3x3 전체 판(0판 포함) × ★쌍 36가지 = %ld경우: 성공 가능 %.2f%%, 불가 %ld경우\n",tot,100.0*ok/tot,tot-ok);
 printf("최소 수 분포:");for(int k=1;k<40;k++)if(h[k])printf(" %d수 %.1f%%",k,100.0*h[k]/ok);printf("\n");}
