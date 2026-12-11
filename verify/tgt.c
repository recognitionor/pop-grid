// 미션형: 표시된 두 칸을 '같은 탭에서 동시에' 터뜨리기. A=두 칸 포함 몇 칸이 터지든 OK, B=딱 그 두 칸만 터져야 OK
#include <stdio.h>
#include <stdlib.h>
int N,NC,A[25][25],T1,T2,MODE;
static int goal(int*v,int i){int p1=0,p2=0,cnt=0;for(int k=0;k<NC;k++){if(v[k]+A[i][k]>3){cnt++;if(k==T1)p1=1;if(k==T2)p2=1;}}return p1&&p2&&(MODE==0||cnt==2);}
static int dfs(int*v,int d){for(int i=0;i<NC;i++)if(goal(v,i))return 1;if(!d)return 0;int w[25];for(int i=0;i<NC;i++){for(int k=0;k<NC;k++){int n=v[k]+A[i][k];w[k]=n>3?0:n;}if(dfs(w,d-1))return 1;}return 0;}
int main(int c,char**a){N=atoi(a[1]);NC=N*N;int S=atoi(a[2]),MX=atoi(a[3]);srand(11);
 for(int i=0;i<NC;i++)for(int t=0;t<NC;t++){int dr=abs(i/N-t/N),dc=abs(i%N-t%N);A[i][t]=(dr>1||dc>1)?0:(!dr&&!dc)?3:(!dr||!dc)?2:1;}
 for(MODE=0;MODE<2;MODE++){int h[20]={0},un=0;
  for(int s=0;s<S;s++){int v[25];for(int i=0;i<NC;i++)v[i]=rand()%4;
   do{T1=rand()%NC;T2=rand()%NC;}while(T1==T2||abs(T1/N-T2/N)>2||abs(T1%N-T2%N)>2);
   int d;for(d=0;d<=MX;d++)if(dfs(v,d))break;if(d>MX)un++;else h[d+1]++;}
  printf("%s %dx%d 무작위 %d판:",MODE?"[B: 딱 두 칸만]":"[A: 두 칸 동시(다른 칸도 같이 터져도 OK)]",N,N,S);
  for(int k=1;k<=MX+1;k++)if(h[k])printf(" %d수:%d",k,h[k]);printf(" | %d수 안에 불가:%d\n",MX+1,un);}
}
