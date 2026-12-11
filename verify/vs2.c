// 막타 문제 해결안 비교: 같은 실력(두 수 앞) 대전
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#define N 5
#define NC 25
int A[NC][NC],VAR;
typedef struct{int v[NC],o[NC],lk[NC];long bank[3];}G;
static int play(G*g,int i,int p){int c=0;for(int k=0;k<NC;k++){int n=g->v[k]+A[i][k];if(n>3){g->v[k]=0;if(!(VAR==1&&g->lk[k]==3-p)){g->o[k]=p;}c++;}else g->v[k]=n;}
  if(VAR==1){for(int k=0;k<NC;k++)if(g->lk[k]==p)g->lk[k]=0; /* 내 보호는 내 턴 끝나면 해제 */ }
  return c;}
static int own(G*g,int p){int c=0;for(int k=0;k<NC;k++)c+=g->o[k]==p;return c;}
static void endTurn(G*g,int p,int*popped){if(VAR==1){for(int k=0;k<NC;k++)if(popped[k]&&g->o[k]==p)g->lk[k]=p;}if(VAR==2)g->bank[p]+=own(g,p);}
static double eval(G*g,int p){if(VAR==2)return (g->bank[p]+own(g,p))-(g->bank[3-p]+own(g,3-p));return own(g,p)-own(g,3-p);}
static void doMove(G*g,int i,int p){int before[NC];memcpy(before,g->v,sizeof before);int pp[NC];for(int k=0;k<NC;k++)pp[k]=(before[k]+A[i][k]>3);play(g,i,p);endTurn(g,p,pp);}
static int pick(G*g,int p,int left){double best=-1e9;int bi=0;
  for(int i=0;i<NC;i++){G c=*g;doMove(&c,i,p);double s=eval(&c,p);
    if(left>1){double worst=0;for(int j=0;j<NC;j++){G c2=c;doMove(&c2,j,3-p);double loss=s-eval(&c2,p);if(loss>worst)worst=loss;}s-=0.7*worst;}
    s+=(rand()%1000)*1e-6;if(s>best){best=s;bi=i;}}return bi;}
int main(int argc,char**argv){srand(5);int GM=atoi(argv[1]);
  for(int i=0;i<NC;i++)for(int t=0;t<NC;t++){int dr=abs(i/N-t/N),dc=abs(i%N-t%N);A[i][t]=(dr>1||dc>1)?0:(!dr&&!dc)?3:(!dr||!dc)?2:1;}
  const char*nm[]={"현재 규칙","뺏은 칸 1턴 보호","매 턴 내 땅 수만큼 점수 누적","13칸 먼저 차지하면 즉시 승리(최대 40수)"};
  for(VAR=0;VAR<4;VAR++){int w1=0,w2=0,dr=0,flip=0;int moves=VAR==3?40:20;double len=0;
    for(int gI=0;gI<GM;gI++){G g;memset(&g,0,sizeof g);for(int k=0;k<NC;k++)g.v[k]=rand()%3;int winner=0;int m;double prevE=0;
      for(m=0;m<moves;m++){int p=m%2+1;prevE=eval(&g,1);doMove(&g,pick(&g,p,moves-m),p);
        if(VAR==3){if(own(&g,p)>=13){winner=p;m++;break;}}}
      len+=m;
      if(!winner){double e=eval(&g,1);winner=e>0?1:e<0?2:0;
        if(VAR!=3){int b=prevE>0?1:prevE<0?2:0;if(b!=winner)flip++;}}
      if(winner==1)w1++;else if(winner==2)w2++;else dr++;}
    printf("%-34s 선공승 %4.1f%% 후공승 %4.1f%% 무 %4.1f%%",nm[VAR],100.0*w1/GM,100.0*w2/GM,100.0*dr/GM);
    if(VAR!=3)printf(" | 마지막 수로 뒤집힘 %4.1f%%",100.0*flip/GM);else printf(" | 평균 %.1f수에 끝남",len/GM);printf("\n");}
}
