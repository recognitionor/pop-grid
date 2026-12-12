// 규칙 골든 테스트 벡터 생성 (페이지 JS 엔진 기준). Unity(C#) 이식 시 같은 입력 → 같은 출력이어야 함.
// node verify/golden.js > design/golden.json
const fs=require("fs");const h=fs.readFileSync(__dirname+"/../public/index.html","utf8");
global.window={};eval(h.match(/<script id="engine">([\s\S]*?)<\/script>/)[1]);const E=window.E;
let seed=12345;const R=n=>{seed=(seed*1103515245+12345)&0x7fffffff;return (seed>>>16)%n;};
const cases=[];
for(let k=0;k<400;k++){
  const N=3+R(3),s=E.mk(N),nc=N*N;
  for(let i=0;i<nc;i++){s.v[i]=R(4);}
  for(let w=0;w<R(4);w++){const c=R(nc);s.wall[c]=1;s.v[c]=0;}
  for(let x=0;x<R(3);x++){const c=R(nc);if(!s.wall[c])s.ice[c]=1;}
  let i;do{i=R(nc);}while(s.wall[i]);
  const before={N,v:s.v.slice(),ice:s.ice.slice(),wall:s.wall.slice()};
  const T=[];if(k%4===0){for(const[t]of E.targets(N,i))if(!s.wall[t]&&T.length<1+R(4)&&R(2))T.push(t);}
  const goal=T.length?E.goalTap(s,i,T):undefined;
  const popped=E.tap(s,i);
  const c={in:before,tap:i,out:{v:s.v,ice:s.ice},popped:popped.slice().sort((a,b)=>a-b),cleared:E.cleared(s)};
  if(T.length){c.T=T;c.goalTap=goal;}
  cases.push(c);
}
// 대전: 페이지 UI 스크립트의 vsTap을 그대로 꺼내 씀 (own: 0 중립, 1 분홍, 2 민트 / last: 20번째 수면 true)
const vsSrc=h.match(/function vsTap\(s,i,p,last\)\{[^\n]*\}/)[0];
const vsTap=new Function("tap","return "+vsSrc)(E.tap);
const battle=[];
for(let k=0;k<120;k++){
  const s=E.mk(5);for(let i=0;i<25;i++){s.v[i]=R(4);s.own[i]=R(3);}
  const i=R(25),p=1+R(2),last=k%3===0;
  const before={v:s.v.slice(),own:s.own.slice()};
  const popped=vsTap(s,i,p,last);
  battle.push({in:before,tap:i,player:p,last,out:{v:s.v,own:s.own},popped:popped.slice().sort((a,b)=>a-b)});
}
console.log(JSON.stringify({battleRule:"대전 탭: 터진 칸은 누른 사람 땅. 단 last(20번째 수)면 상대 땅이 터질 때 중립(0)이 됨",battle,rule:"탭: 중심+3, 상하좌우+2, 대각+1. 벽은 값을 받지 않음. 3 초과면 0이 되고 얼음도 사라짐. 클리어 = 모든 값 0이고 얼음 없음. goalTap = 터지는 칸 집합이 T와 정확히 같음",cases}));
