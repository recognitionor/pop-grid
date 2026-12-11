// 5x5: 전수는 불가(약 1125조 판) → 무작위 판을 빔 탐색으로 실제로 풀어 봄. 찾은 해법은 별도로 재생해 검증
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#define N 5
#define NC 25
#define BW 20000
typedef struct{unsigned char v[NC];unsigned char path[60];int len,score;unsigned long long h;}St;
int tc[NC][9],ta[NC][9],tn[NC];
static void tap(unsigned char*v,int i){for(int k=0;k<tn[i];k++){int c=tc[i][k],n=v[c]+ta[i][k];v[c]=n>3?0:n;}}
static int sc(unsigned char*v){int s=0;for(int i=0;i<NC;i++)if(v[i])s+=2+v[i];return s;}
static unsigned long long hs(unsigned char*v){unsigned long long h=0;for(int i=0;i<NC;i++)h=h*4+v[i];return h;}
static int cmp(const void*a,const void*b){return ((St*)a)->score-((St*)b)->score;}
St *A,*B;
#define HT (1<<22)
unsigned long long *seen;
int solve(unsigned char*v0,unsigned char*out){
  memset(seen,0,HT*8);int na=1;memcpy(A[0].v,v0,NC);A[0].len=0;A[0].score=sc(v0);
  for(int d=0;d<60;d++){int nb=0;
    for(int a=0;a<na;a++)for(int i=0;i<NC;i++){St s=A[a];tap(s.v,i);s.path[s.len++]=i;int z=sc(s.v);
      if(!z){memcpy(out,s.path,s.len);return s.len;}
      unsigned long long h=hs(s.v);unsigned idx=(h*0x9E3779B97F4A7C15ULL)>>42;int dup=0;for(int p=0;p<8;p++){unsigned j=(idx+p)&(HT-1);if(seen[j]==h+1){dup=1;break;}if(!seen[j]){seen[j]=h+1;break;}}
      if(dup)continue;s.score=z+(rand()&3);if(nb<BW*4)B[nb++]=s;}
    qsort(B,nb,sizeof(St),cmp);na=nb<BW?nb:BW;St*t=A;A=B;B=t;}
  return -1;}
int main(int argc,char**argv){int T=atoi(argv[1]);srand(7);
  for(int i=0;i<NC;i++){tn[i]=0;for(int t=0;t<NC;t++){int dr=abs(i/N-t/N),dc=abs(i%N-t%N);if(dr>1||dc>1)continue;tc[i][tn[i]]=t;ta[i][tn[i]]=(!dr&&!dc)?3:(!dr||!dc)?2:1;tn[i]++;}}
  A=malloc(sizeof(St)*BW*4);B=malloc(sizeof(St)*BW*4);seen=malloc(HT*8);
  int ok=0,fail=0,mx=0,hist[61]={0};
  for(int t=0;t<T;t++){unsigned char v[NC],w[NC],p[60];for(int i=0;i<NC;i++)v[i]=rand()%4;memcpy(w,v,NC);
    int L=solve(v,p);if(L<0){fail++;printf("실패 판:");for(int i=0;i<NC;i++)printf("%d",v[i]);printf("\n");continue;}
    for(int k=0;k<L;k++)tap(w,p[k]);int z=0;for(int i=0;i<NC;i++)z|=w[i];if(z){printf("검증 오류\n");return 1;}
    ok++;hist[L]++;if(L>mx)mx=L;}
  printf("5x5 무작위 %d판: 풀림 %d, 못 찾음 %d, 찾은 해법 길이 최대 %d\n",T,ok,fail,mx);for(int l=1;l<=60;l++)if(hist[l])printf("  %d수: %d\n",l,hist[l]);}
