// 합친 규칙: 판을 다 비우되, '판을 비우는 마지막 탭'에서 ★ 두 칸이 같이 터져야 함. 3x3 전체 판 × 모든 ★쌍
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#define NS 262144
int A[9][9],nx[NS][9];unsigned short popm[NS][9];signed char dB[NS],dC[NS];
int main(){for(int i=0;i<9;i++)for(int t=0;t<9;t++){int dr=abs(i/3-t/3),dc=abs(i%3-t%3);A[i][t]=(dr>1||dc>1)?0:(!dr&&!dc)?3:(!dr||!dc)?2:1;}
 for(int s=0;s<NS;s++){int v[9],x=s;for(int k=0;k<9;k++){v[k]=x&3;x>>=2;}for(int i=0;i<9;i++){int e=0,pm=0;for(int k=8;k>=0;k--){int n=v[k]+A[i][k];if(n>3)pm|=1<<k;e=e*4+(n>3?0:n);}nx[s][i]=e;popm[s][i]=pm;}}
 // 기본 규칙 거리
 memset(dB,-1,NS);dB[0]=0;for(int l=0,ch=1;ch;l++){ch=0;for(int s=1;s<NS;s++)if(dB[s]<0)for(int i=0;i<9;i++)if(dB[nx[s][i]]==l){dB[s]=l+1;ch=1;break;}}
 long tot=0,solv=0,same=0,plus1=0,plus2=0,more=0;long h[30]={0};long pairsAll=0,pairsOk=0,sameLen=0,narrow=0,ub=0,uc=0;
 for(int a=0;a<9;a++)for(int b=a+1;b<9;b++){int T=(1<<a)|(1<<b);
   memset(dC,-1,NS);
   // 1수: 이번 탭으로 0이 되고, ★ 둘 다 터짐
   for(int s=1;s<NS;s++)for(int i=0;i<9;i++)if(nx[s][i]==0&&(popm[s][i]&T)==T){dC[s]=1;break;}
   for(int l=1,ch=1;ch;l++){ch=0;for(int s=1;s<NS;s++)if(dC[s]<0)for(int i=0;i<9;i++){int t=nx[s][i];if(t&&dC[t]==l){dC[s]=l+1;ch=1;break;}}}
   for(int s=1;s<NS;s++){if(dC[s]<0)continue;int fb=0,fc=0,diff=0;for(int i=0;i<9;i++){int t=nx[s][i];int ob=(dB[t]==dB[s]-1);int oc=(dC[s]==1)?(t==0&&(popm[s][i]&T)==T):(t&&dC[t]==dC[s]-1);fb+=ob;fc+=oc;if(ob!=oc)diff=1;}
     if(dC[s]==dB[s]){sameLen++;if(diff)narrow++;}if(fb==1)ub++;if(fc==1)uc++;}
   long ok=0;for(int s=1;s<NS;s++){tot++;if(dC[s]>0){ok++;solv++;h[dC[s]]++;int g=dC[s]-dB[s];if(!g)same++;else if(g==1)plus1++;else if(g==2)plus2++;else more++;}}
   pairsAll++;if(0)printf("★(%d,%d)-(%d,%d): 깰 수 있는 판 %.1f%%\n",a/3+1,a%3+1,b/3+1,b%3+1,100.0*ok/(NS-1));}
 printf("\n전체(판×★쌍 %ld개): 깰 수 있음 %.1f%%\n",tot,100.0*solv/tot);
 printf("깰 수 있는 경우, 기본 규칙 대비 최소 수: 같음 %.0f%%, +1 %.0f%%, +2 %.0f%%, +3 이상 %.0f%%\n",100.0*same/solv,100.0*plus1/solv,100.0*plus2/solv,100.0*more/solv);
 printf("최소 수가 같은 경우 중 ★ 때문에 정답 첫 수가 바뀌는 비율 %.0f%%\n",100.0*narrow/sameLen);
 printf("정답 첫 수가 딱 하나인 판: 기본 %.0f%% → 합친 규칙 %.0f%%\n",100.0*ub/tot,100.0*uc/tot);
 printf("최소 수 분포:");for(int k=1;k<30;k++)if(h[k])printf(" %d수 %.1f%%",k,100.0*h[k]/solv);printf("\n");}
