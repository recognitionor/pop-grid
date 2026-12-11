// 3x3 판 262,144개 전부: 몇 번 만에 깰 수 있는지 (역방향 BFS)
#include <stdio.h>
#include <stdlib.h>
#define NS 262144
int A[9][9];signed char dist[NS];int nxt[NS][9];
int main(){for(int i=0;i<9;i++)for(int t=0;t<9;t++){int dr=abs(i/3-t/3),dc=abs(i%3-t%3);A[i][t]=(dr>1||dc>1)?0:(!dr&&!dc)?3:(!dr||!dc)?2:1;}
 for(int s=0;s<NS;s++){int v[9],x=s;for(int k=0;k<9;k++){v[k]=x&3;x>>=2;}for(int i=0;i<9;i++){int w[9];for(int k=0;k<9;k++){int n=v[k]+A[i][k];w[k]=n>3?0:n;}int e=0;for(int k=8;k>=0;k--)e=e*4+w[k];nxt[s][i]=e;}dist[s]=-1;}
 dist[0]=0;int lvl=0,ch=1;while(ch){ch=0;for(int s=0;s<NS;s++)if(dist[s]<0)for(int i=0;i<9;i++)if(dist[nxt[s][i]]==lvl){dist[s]=lvl+1;ch=1;break;}lvl++;}
 long h[40]={0},un=0;for(int s=1;s<NS;s++){if(dist[s]<0)un++;else h[dist[s]]++;}
 for(int d=1;d<40;d++)if(h[d])printf("%2d수: %7ld개 (%.2f%%)\n",d,h[d],100.0*h[d]/(NS-1));printf("못 깨는 판: %ld개 (%.2f%%)\n",un,100.0*un/(NS-1));
 // 가장 어려운 판 예시
 int mx=0;for(int s=0;s<NS;s++)if(dist[s]>mx)mx=dist[s];for(int s=0;s<NS;s++)if(dist[s]==mx){int x=s;printf("최장 %d수 판 예:",mx);for(int k=0;k<9;k++){if(k%3==0)printf(" /");printf(" %d",x&3);x>>=2;}printf("\n");break;}
}
