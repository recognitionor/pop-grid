// 막타(후공) 이점 줄이는 규칙 후보 비교
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#define N 5
#define NC 25
int A[NC][NC],VAR,MOVES;
typedef struct{int v[NC],o[NC],m;}G;   // m = 지금까지 둔 수
static int mover(int m){ if(VAR==4){ return m==0?1:(m%2==1?1:2);} // 4: 분홍이 첫 턴에 2번 연속
  return m%2+1;}
static void doMove(G*g,int i){int p=mover(g->m);int last=(g->m==MOVES-1);
  for(int k=0;k<NC;k++){int n=g->v[k]+A[i][k];if(n>3){g->v[k]=0;int o=g->o[k];
     if(VAR==1&&o==3-p)g->o[k]=0;                 // 1: 상대 칸을 터뜨리면 중립으로(내 것 아님)
     else if(VAR==2&&last&&o==3-p){}               // 2: 마지막 수는 상대 칸을 못 뺏음
     else if(VAR==3&&last)g->o[k]=0;               // 3: 마지막 수로 터진 칸은 아무의 것도 아님
     else if(VAR==5&&last&&o==3-p)g->o[k]=0;      // 5: 마지막 수만 '뺏기' 대신 '지우기'
     else g->o[k]=p;}else g->v[k]=n;}
  g->m++;}
static int score(G*g,int p){int c=0;for(int k=0;k<NC;k++)c+=g->o[k]==p;return c;}
static double ev(G*g,int p){return score(g,p)-score(g,3-p);}
static int pick(G*g){int p=mover(g->m);double best=-1e9;int bi=0;
  for(int i=0;i<NC;i++){G c=*g;doMove(&c,i);double s=ev(&c,p);
    if(c.m<MOVES){int q=mover(c.m);double worst=1e9;
      for(int j=0;j<NC;j++){G c2=c;doMove(&c2,j);double v=ev(&c2,p);if(v<worst)worst=v;}
      s=0.3*s+0.7*worst; (void)q;}
    s+=(rand()%1000)*1e-6;if(s>best){best=s;bi=i;}}return bi;}
int main(int argc,char**argv){srand(9);int GM=atoi(argv[1]);
  for(int i=0;i<NC;i++)for(int t=0;t<NC;t++){int dr=abs(i/N-t/N),dc=abs(i%N-t%N);A[i][t]=(dr>1||dc>1)?0:(!dr&&!dc)?3:(!dr||!dc)?2:1;}
  const char*nm[]={"현재 규칙","상대 칸을 터뜨리면 중립으로 (뺏기 대신 지우기)","마지막 수는 상대 칸을 못 뺏음","마지막 수로 터진 칸은 무효(중립)","분홍이 첫 턴에 2번 연속 (총 21수)","마지막 수만 상대 칸을 뺏지 않고 중립으로"};
  for(VAR=0;VAR<6;VAR++){MOVES=VAR==4?21:20;int w1=0,w2=0,dr=0,flip=0;
    for(int gI=0;gI<GM;gI++){G g;memset(&g,0,sizeof g);for(int k=0;k<NC;k++)g.v[k]=rand()%3;double prev=0;
      while(g.m<MOVES){if(g.m==MOVES-1)prev=ev(&g,1);doMove(&g,pick(&g));}
      double e=ev(&g,1);int w=e>0?1:e<0?2:0;int b=prev>0?1:prev<0?2:0;if(b!=w)flip++;
      if(w==1)w1++;else if(w==2)w2++;else dr++;}
    printf("%-38s 분홍(선공) %4.1f%%  민트(후공) %4.1f%%  무 %4.1f%% | 마지막 수로 뒤집힘 %4.1f%%\n",nm[VAR],100.0*w1/GM,100.0*w2/GM,100.0*dr/GM,100.0*flip/GM);}
}
