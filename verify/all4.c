// 4x4 판 4,294,967,296개 전부: 역방향 BFS로 '0판까지 최소 몇 번'을 계산
#include <stdio.h>
#include <stdlib.h>
#include <stdint.h>
#include <string.h>
#include <time.h>
#define N 4
#define NC 16
#define NS (1ULL<<32)
#define W (NS/64)
static uint64_t *vis,*cur,*nxt;
int tc[NC][9],ta[NC][9],tn[NC];
static inline void setnext(uint32_t s){uint64_t b=1ULL<<(s&63);uint64_t w=s>>6;if(vis[w]&b)return;if(!(nxt[w]&b))__atomic_fetch_or(&nxt[w],b,__ATOMIC_RELAXED);}
static void expand(uint32_t t,int i){
  // 영향 칸별 가능한 이전 값 목록
  int c[9],opt[9][3],no[9],n=tn[i];
  for(int k=0;k<n;k++){int cell=tc[i][k],a=ta[i][k],f=(t>>(2*cell))&3;c[k]=cell;
    if(f==0){no[k]=a;for(int j=0;j<a;j++)opt[k][j]=4-a+j;} else if(f>=a){no[k]=1;opt[k][0]=f-a;} else return;}
  uint32_t base=t;for(int k=0;k<n;k++)base&=~(3u<<(2*c[k]));
  int idx[9]={0};
  while(1){uint32_t s=base;for(int k=0;k<n;k++)s|=(uint32_t)opt[k][idx[k]]<<(2*c[k]);setnext(s);
    int k=0;while(k<n){if(++idx[k]<no[k])break;idx[k]=0;k++;}if(k==n)break;}
}
int main(){
  for(int i=0;i<NC;i++){tn[i]=0;for(int t=0;t<NC;t++){int dr=abs(i/N-t/N),dc=abs(i%N-t%N);if(dr>1||dc>1)continue;tc[i][tn[i]]=t;ta[i][tn[i]]=(!dr&&!dc)?3:(!dr||!dc)?2:1;tn[i]++;}}
  vis=calloc(W,8);cur=calloc(W,8);nxt=calloc(W,8);if(!vis||!cur||!nxt){puts("mem");return 1;}
  cur[0]=1;vis[0]=1;uint64_t total=1;time_t t0=time(0);
  for(int lvl=1;;lvl++){
    #pragma omp parallel for schedule(dynamic,4096)
    for(uint64_t w=0;w<W;w++){uint64_t x=cur[w];while(x){int b=__builtin_ctzll(x);x&=x-1;uint32_t t=(uint32_t)((w<<6)|b);for(int i=0;i<NC;i++)expand(t,i);}}
    uint64_t cnt=0;
    #pragma omp parallel for reduction(+:cnt)
    for(uint64_t w=0;w<W;w++){uint64_t x=nxt[w]&~vis[w];nxt[w]=x;vis[w]|=x;cnt+=__builtin_popcountll(x);}
    if(!cnt)break;total+=cnt;printf("%2d수: %llu판 (누적 %.4f%%) [%lds]\n",lvl,(unsigned long long)cnt,100.0*total/NS,(long)(time(0)-t0));fflush(stdout);
    uint64_t*tmp=cur;cur=nxt;nxt=tmp;memset(nxt,0,W*8);
  }
  printf("못 깨는 판: %llu개\n",(unsigned long long)(NS-total));
  // 못 깨는 판 예시 몇 개
  int shown=0;for(uint64_t w=0;w<W&&shown<5;w++){uint64_t x=~vis[w];while(x&&shown<5){int b=__builtin_ctzll(x);x&=x-1;uint32_t s=(uint32_t)((w<<6)|b);printf("예:");for(int k=0;k<NC;k++){if(k%4==0)printf(" /");printf(" %d",(s>>(2*k))&3);}printf("\n");shown++;}}
}
