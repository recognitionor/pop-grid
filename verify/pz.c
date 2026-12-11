// 독립 검산기: 각 맵에서 길이 L로 처음 클리어되는 (순서 있는) 해법 수와 첫 수 후보를 센다
#include <stdio.h>
#include <string.h>
typedef struct{int v[25],ice[25];}S;
int N,wall[25];long long cnt[10];int firstOK[25];
static int adds(int i,int t){int r1=i/N,c1=i%N,r2=t/N,c2=t%N,dr=r1-r2,dc=c1-c2;if(dr<0)dr=-dr;if(dc<0)dc=-dc;if(dr>1||dc>1)return 0;if(!dr&&!dc)return 3;if(!dr||!dc)return 2;return 1;}
int A[25][25];
static void tap(S*s,int i){for(int t=0;t<N*N;t++){int a=A[i][t];if(!a||wall[t])continue;int nv=s->v[t]+a;if(nv>3){s->v[t]=0;s->ice[t]=0;}else s->v[t]=nv;}}
static int clr(S*s){for(int i=0;i<N*N;i++)if(s->v[i]||s->ice[i])return 0;return 1;}
int first;
static void go(S*s,int d,int maxd){if(clr(s)){cnt[d]++;firstOK[first]=1;return;}if(d==maxd)return;for(int i=0;i<N*N;i++){if(wall[i])continue;S c=*s;tap(&c,i);if(d==0)first=i;go(&c,d+1,maxd);}}
int main(){int M;scanf("%d",&M);for(int m=0;m<M;m++){int par;S s;scanf("%d %d",&N,&par);for(int i=0;i<N*N;i++)scanf("%d",&s.v[i]);for(int i=0;i<N*N;i++)scanf("%d",&s.ice[i]);for(int i=0;i<N*N;i++)scanf("%d",&wall[i]);
 for(int i=0;i<N*N;i++)for(int t=0;t<N*N;t++)A[i][t]=adds(i,t);
 memset(cnt,0,sizeof cnt);memset(firstOK,0,sizeof firstOK);int lim=par+2;go(&s,0,lim);
 int mn=-1;for(int d=0;d<=lim;d++)if(cnt[d]&&mn<0)mn=d;int f=0;for(int i=0;i<25;i++)f+=firstOK[i];
 printf("stage %d N=%d par(page)=%d min(verify)=%d",m+1,N,par,mn);for(int d=1;d<=lim;d++)printf(" L%d=%lld",d,cnt[d]);printf(" firstMoves=%d\n",f);fflush(stdout);}}
