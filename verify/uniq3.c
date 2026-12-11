#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#define NS 262144
int A[9][9];signed char dist[NS];int nxt[NS][9];
char sets[4000][10];int ns;int path[10];
static int cmpc(const void*a,const void*b){return *(char*)a-*(char*)b;}
void walk(int s,int d){if(dist[s]==0){char k[10]={0};for(int j=0;j<d;j++)k[j]='a'+path[j];qsort(k,d,1,cmpc);for(int j=0;j<ns;j++)if(!strcmp(sets[j],k))return;if(ns<4000)strcpy(sets[ns++],k);return;}
 for(int i=0;i<9;i++)if(dist[nxt[s][i]]==dist[s]-1){path[d]=i;walk(nxt[s][i],d+1);}}
int main(){for(int i=0;i<9;i++)for(int t=0;t<9;t++){int dr=abs(i/3-t/3),dc=abs(i%3-t%3);A[i][t]=(dr>1||dc>1)?0:(!dr&&!dc)?3:(!dr||!dc)?2:1;}
 for(int s=0;s<NS;s++){int v[9],x=s;for(int k=0;k<9;k++){v[k]=x&3;x>>=2;}for(int i=0;i<9;i++){int e=0;for(int k=8;k>=0;k--){int n=v[k]+A[i][k];e=e*4+(n>3?0:n);}nxt[s][i]=e;}dist[s]=-1;}
 dist[0]=0;int lvl=0,ch=1;while(ch){ch=0;for(int s=0;s<NS;s++)if(dist[s]<0)for(int i=0;i<9;i++)if(dist[nxt[s][i]]==lvl){dist[s]=lvl+1;ch=1;break;}lvl++;}
 long tot[10]={0},uni[10]={0};for(int s=1;s<NS;s++){ns=0;walk(s,0);tot[dist[s]]++;if(ns==1)uni[dist[s]]++;}
 for(int d=1;d<10;d++)if(tot[d])printf("%d수 판 %ld개 중 정답 조합이 딱 하나인 판: %ld개 (%.0f%%)\n",d,tot[d],uni[d],100.0*uni[d]/tot[d]);}
