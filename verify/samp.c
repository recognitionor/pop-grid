#include <stdio.h>
#include <stdlib.h>
int N,A[25][25];
static int clr(int*v){for(int i=0;i<N*N;i++)if(v[i])return 0;return 1;}
static int dfs(int*v,int d){if(clr(v))return 1;if(!d)return 0;int w[25];for(int i=0;i<N*N;i++){for(int t=0;t<N*N;t++){int n=v[t]+A[i][t];w[t]=n>3?0:n;}if(dfs(w,d-1))return 1;}return 0;}
int main(int c,char**a){N=atoi(a[1]);int S=atoi(a[2]),MX=atoi(a[3]);srand(7);
 for(int i=0;i<N*N;i++)for(int t=0;t<N*N;t++){int dr=abs(i/N-t/N),dc=abs(i%N-t%N);A[i][t]=(dr>1||dc>1)?0:(!dr&&!dc)?3:(!dr||!dc)?2:1;}
 int h[20]={0},un=0;for(int s=0;s<S;s++){int v[25];for(int i=0;i<N*N;i++)v[i]=rand()%4;int d;for(d=0;d<=MX;d++)if(dfs(v,d))break;if(d>MX)un++;else h[d]++;}
 printf("%dx%d 무작위 %d판 (0~3 균등):\n",N,N,S);for(int d=0;d<=MX;d++)if(h[d])printf("  %d수: %d판\n",d,h[d]);printf("  %d수 안에 안 풀림: %d판\n",MX,un);}
