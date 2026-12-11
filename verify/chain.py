# 독립 검산: 연쇄 규칙을 처음부터 다시 구현
import json, random
def adds(N,i,t):
    dr,dc=abs(i//N-t//N),abs(i%N-t%N)
    if dr>1 or dc>1: return 0
    return 3 if dr==dc==0 else 2 if dr==0 or dc==0 else 1
def run(N,v,wall,i):
    v=list(v); done=set(); waves=0
    for t in range(N*N):
        if not wall[t]: v[t]+=adds(N,i,t)
    while True:
        pops=[t for t in range(N*N) if t not in done and v[t]>3]
        if not pops: break
        waves+=1
        for t in pops: v[t]=0; done.add(t)
        for p in pops:
            for t in range(N*N):
                if t!=p and not wall[t] and t not in done: v[t]+=adds(N,p,t)
    return all(v[t]==0 for t in range(N*N) if not wall[t]), waves, len(done)
m=json.load(open('maps.json'))
for c in m['ch']:
    N=c['N']; res={i:run(N,c['v'],c['wall'],i) for i in range(N*N) if not c['wall'][i]}
    wins=sorted(i for i,r in res.items() if r[0])
    print(f"연쇄 {c['stage']} ({N}x{N}) 정답칸 {len(wins)}개 {[(w//N+1,w%N+1) for w in wins]} / 페이지 기록과 일치: {wins==sorted(c['win'])}",
          "| 정답 연쇄 단계:",[res[w][1] for w in wins], "| 오답 최다 터짐:",max((r[2] for i,r in res.items() if not r[0]),default=0),"/",sum(1 for x in c['wall'] if not x))
    for r in range(N): print('   '+' '.join('#' if c['wall'][r*N+k] else str(c['v'][r*N+k]) for k in range(N)))
# 무작위 5x5 판에서 '한 번에 전부' 가능한 비율
random.seed(1)
for zp in (0.1,0.2,0.3):
    ok=0;T=400;wc=[]
    for _ in range(T):
        v=[0 if random.random()<zp else random.choice([1,2,2,3,3]) for _ in range(25)]
        w=sum(run(5,v,[0]*25,i)[0] for i in range(25)); wc.append(w); ok+= w>0
    print(f"5x5 무작위(빈칸 {int(zp*100)}%): 한 방 클리어 가능한 판 {ok/T*100:.0f}%, 그런 판의 평균 정답칸 {sum(x for x in wc if x)/max(ok,1):.1f}개")
