// 2인 대전 시뮬레이션: 페이지와 같은 규칙 (5x5, 초기값 0~2, 각자 10수, 분홍 선공)
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#define N 5
#define NC 25
int A[NC][NC];
typedef struct{int v[NC],o[NC];}G;
static int rnd(int n){return rand()%n;}
static int play(G*g,int i,int p){int c=0;for(int k=0;k<NC;k++){int n=g->v[k]+A[i][k];if(n>3){g->v[k]=0;g->o[k]=p;c++;}else g->v[k]=n;}return c;}
static int diff(G*g,int p){int d=0;for(int k=0;k<NC;k++){if(g->o[k]==p)d++;else if(g->o[k]==3-p)d--;}return d;}
// 에이전트: 0=무작위, 1=탐욕(한 수), 2=두 수 앞(페이지 AI 방식), 3=두 수 앞(완전 미니맥스)
static int pick(G*g,int p,int type,int left){
  if(type==0)return rnd(NC);
  double best=-1e9;int bi=0;
  for(int i=0;i<NC;i++){G c=*g;play(&c,i,p);double s=diff(&c,p);
    if(type>=2&&left>1){double worst=type==2?0:1e9;
      for(int j=0;j<NC;j++){G c2=*g;c2=c;play(&c2,j,3-p);double d2=diff(&c2,p);
        if(type==2){double loss=s-d2;if(loss>worst)worst=loss;}else if(d2<worst)worst=d2;}
      s=type==2?s-0.7*worst:worst;}
    s+=(rand()%1000)*1e-6;if(s>best){best=s;bi=i;}}
  return bi;}
typedef struct{int w1,w2,dr,flip;double margin,lastSwing,leadCh;}R;
static R match(int t1,int t2,int games,int komi,int moves){
  R r={0};
  for(int gI=0;gI<games;gI++){G g;memset(&g,0,sizeof g);for(int k=0;k<NC;k++)g.v[k]=rnd(3);
    int lastLead=0;
    for(int m=0;m<moves;m++){int p=(m%2)+1;int before=diff(&g,1);
      play(&g,pick(&g,p,p==1?t1:t2,moves-m),p);
      int d=diff(&g,1);if(m==moves-1){r.lastSwing+=abs(d-before);int b=before+komi,a=d+komi;if((b>0&&a<=0)||(b<0&&a>=0)||(b==0&&a!=0))r.flip++;}
      int lead=d>0?1:d<0?-1:0;if(lead&&lastLead&&lead!=lastLead)r.leadCh++;if(lead)lastLead=lead;}
    int d=diff(&g,1)+komi;if(d>0)r.w1++;else if(d<0)r.w2++;else r.dr++;r.margin+=d;}
  r.margin/=games;r.lastSwing/=games;r.leadCh/=games;return r;}
int main(int argc,char**argv){srand(3);
  for(int i=0;i<NC;i++)for(int t=0;t<NC;t++){int dr=abs(i/N-t/N),dc=abs(i%N-t%N);A[i][t]=(dr>1||dc>1)?0:(!dr&&!dc)?3:(!dr||!dc)?2:1;}
  const char*nm[]={"무작위","탐욕","페이지AI","미니맥스2"};
  int G0=atoi(argv[1]);
  int t=2;R r;
  printf("[현재] 각자 10수, 보정 없음\n");
  for(int k=0;k<=4;k++){r=match(t,t,G0,k,20);printf("  선공 보너스 %d칸: 선공승 %4.1f%% 후공승 %4.1f%% 무 %4.1f%% | 마지막 수로 결과 뒤집힘 %4.1f%%\n",k,100.0*r.w1/G0,100.0*r.w2/G0,100.0*r.dr/G0,100.0*r.flip/G0);}
  r=match(3,3,G0/2,0,20);printf("[검산] 미니맥스끼리 %d판: 선공승 %4.1f%% 후공승 %4.1f%%\n",G0/2,200.0*r.w1/G0,200.0*r.w2/G0);
  for(int mv=19;mv<=21;mv+=2){r=match(t,t,G0,0,mv);printf("[총 %d수: 분홍 %d수, 민트 %d수] 선공승 %4.1f%% 후공승 %4.1f%% 무 %4.1f%% | 마지막 수로 뒤집힘 %4.1f%%\n",mv,(mv+1)/2,mv/2,100.0*r.w1/G0,100.0*r.w2/G0,100.0*r.dr/G0,100.0*r.flip/G0);}
  for(int mv=10;mv<=30;mv+=10){r=match(t,t,G0,0,mv);printf("[총 %d수, 각자 %d수] 선공승 %4.1f%% 후공승 %4.1f%% | 마지막 수로 뒤집힘 %4.1f%%\n",mv,mv/2,100.0*r.w1/G0,100.0*r.w2/G0,100.0*r.flip/G0);}
  r=match(1,2,G0,0,20);printf("[실력차] 탐욕(선공) vs 페이지AI(후공): 선공승 %4.1f%%\n",100.0*r.w1/G0);
  r=match(0,2,G0,0,20);printf("[실력차] 무작위(선공) vs 페이지AI(후공): 선공승 %4.1f%%\n",100.0*r.w1/G0);
  r=match(2,0,G0,0,20);printf("[실력차] 페이지AI(선공) vs 무작위(후공): 선공승 %4.1f%%\n",100.0*r.w1/G0);
}
