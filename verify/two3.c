// 변형 규칙: '한 번 누를 때 정확히 2칸이 터지는 수'만 허용. 3x3 전수 + 4x4 표본
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
int N,NC,A[16][16];
static int step(int*v,int i,int*w){int p=0;for(int k=0;k<NC;k++){int n=v[k]+A[i][k];if(n>3){w[k]=0;p++;}else w[k]=n;}return p;}
int main(){
 for(int pass=0;pass<1;pass++){N=3;NC=9;
  for(int i=0;i<NC;i++)for(int t=0;t<NC;t++){int dr=abs(i/N-t/N),dc=abs(i%N-t%N);A[i][t]=(dr>1||dc>1)?0:(!dr&&!dc)?3:(!dr||!dc)?2:1;}
  int NS=1<<18;signed char*d=malloc(NS);int(*nx)[9]=malloc(sizeof(int)*9*NS);signed char(*ok)[9]=malloc(9*NS);
  for(int s=0;s<NS;s++){int v[9],x=s,w[9];for(int k=0;k<9;k++){v[k]=x&3;x>>=2;}for(int i=0;i<9;i++){int p=step(v,i,w);int e=0;for(int k=8;k>=0;k--)e=e*4+w[k];nx[s][i]=e;ok[s][i]=(p==2);}d[s]=-1;}
  d[0]=0;int l=0,ch=1;while(ch){ch=0;for(int s=0;s<NS;s++)if(d[s]<0)for(int i=0;i<9;i++)if(ok[s][i]&&d[nx[s][i]]==l){d[s]=l+1;ch=1;break;}l++;}
  long h[40]={0},un=0;for(int s=1;s<NS;s++){if(d[s]<0)un++;else h[d[s]]++;}
  printf("[정확히 2칸] 3x3 전체 262143판: 깰 수 있는 판 %ld (%.2f%%), 못 깨는 판 %ld\n",NS-1-un,100.0*(NS-1-un)/(NS-1),un);
  for(int k=1;k<40;k++)if(h[k])printf("  %d수: %ld\n",k,h[k]);
  // 비교: '2칸 이하만' (0~2칸)
  for(int s=0;s<NS;s++){int v[9],x=s,w[9];for(int k=0;k<9;k++){v[k]=x&3;x>>=2;}for(int i=0;i<9;i++){int p=step(v,i,w);ok[s][i]=(p<=2);}d[s]=-1;}
  d[0]=0;l=0;ch=1;while(ch){ch=0;for(int s=0;s<NS;s++)if(d[s]<0)for(int i=0;i<9;i++)if(ok[s][i]&&d[nx[s][i]]==l){d[s]=l+1;ch=1;break;}l++;}
  un=0;memset(h,0,sizeof h);for(int s=1;s<NS;s++){if(d[s]<0)un++;else h[d[s]]++;}
  printf("[2칸 이하] 3x3: 깰 수 있는 판 %.2f%%, 최장 ",100.0*(NS-1-un)/(NS-1));int mx=0;for(int k=0;k<40;k++)if(h[k])mx=k;printf("%d수\n",mx);
  // 단 한 칸도 안 터지는 수 허용 여부 통계: 판당 '정확히 2칸' 수가 몇 개나 있나
  long tot=0,zero=0;for(int s=1;s<NS;s++){int c=0;for(int i=0;i<9;i++){int v[9],x=s,w[9];for(int k=0;k<9;k++){v[k]=x&3;x>>=2;}if(step(v,i,w)==2)c++;}tot+=c;if(!c)zero++;}
  printf("판당 '정확히 2칸' 수 평균 %.2f개, 그런 수가 하나도 없는 판 %.1f%%\n",(double)tot/(NS-1),100.0*zero/(NS-1));
 }}
