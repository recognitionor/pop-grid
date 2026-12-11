#include <stdio.h>
#include <string.h>
#include <stdlib.h>
typedef struct{int v[25],ice[25];}S;
int N,wall[25],A[25][25],path[10],mind;char sets[5000][12];int ns;
static void tap(S*s,int i){for(int t=0;t<N*N;t++){int a=A[i][t];if(!a||wall[t])continue;int nv=s->v[t]+a;if(nv>3){s->v[t]=0;s->ice[t]=0;}else s->v[t]=nv;}}
static int clr(S*s){for(int i=0;i<N*N;i++)if(s->v[i]||s->ice[i])return 0;return 1;}
static int cmp(const void*a,const void*b){return *(char*)a-*(char*)b;}
static void go(S*s,int d){if(clr(s)){if(d==mind){char k[12]={0};for(int j=0;j<d;j++)k[j]='A'+path[j];char o[12];memcpy(o,k,12);qsort(k,d,1,cmp);for(int j=0;j<ns;j++)if(!strcmp(sets[j],k))return;strcpy(sets[ns],k);printf("   set#%d 예시순서:",ns+1);for(int j=0;j<d;j++)printf(" (%d,%d)",path[j]/N+1,path[j]%N+1);printf("\n");ns++;}return;}if(d==mind)return;for(int i=0;i<N*N;i++){if(wall[i])continue;S c=*s;tap(&c,i);path[d]=i;go(&c,d+1);}}
int main(){int M;if(scanf("%d",&M)!=1)return 1;for(int m=0;m<M;m++){S s;if(scanf("%d %d",&N,&mind)!=2)return 1;for(int i=0;i<N*N;i++)if(scanf("%d",&s.v[i])!=1)return 1;for(int i=0;i<N*N;i++)if(scanf("%d",&s.ice[i])!=1)return 1;for(int i=0;i<N*N;i++)if(scanf("%d",&wall[i])!=1)return 1;
 for(int i=0;i<N*N;i++)for(int t=0;t<N*N;t++){int dr=abs(i/N-t/N),dc=abs(i%N-t%N);A[i][t]=(dr>1||dc>1)?0:(!dr&&!dc)?3:(!dr||!dc)?2:1;}
 ns=0;printf("stage %d:\n",m+1);go(&s,0);printf("   → 서로 다른 칸 조합 %d개\n",ns);}}
