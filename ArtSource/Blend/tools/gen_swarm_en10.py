# EN10 군집 자폭정: 장갑 코 + 짧은 몸통 + 양옆 추진 포드 (한 덩어리 메시 · 재질 6)
import json,sys,numpy as np
sys.path.insert(0,'/home/claude/work49')
mats=[dict(name='Mat_EN10_Hull_Main',kind='ExtArmor',col=[.7922,.8588,.8706],emi=0.),dict(name='Mat_EN10_Hull_Dark',kind='Manifold',col=[.5608,.6431,.6784],emi=0.),
 dict(name='Mat_EN10_Frame_Slate',kind='Bolted',col=[.3216,.3765,.4196],emi=0.),dict(name='Mat_EN10_Faction_Pink',kind='Bolted',col=[.9451,.6157,.6392],emi=0.),
 dict(name='Mat_EN10_Glow_Orange',kind='glow',col=[1.,.6196,.1725],emi=3.2),dict(name='Mat_EN10_Glow_Lens',kind='glow',col=[1.,.42,.3],emi=3.)]
V=[];N=[];U=[];S=[[] for _ in mats]
def tri(a,b,c,m,out=None):
    a,b,c=map(lambda p:np.array(p,float),(a,b,c)); n=np.cross(b-a,c-a); L=np.linalg.norm(n)
    if L<1e-9: return
    n/=L
    if out is not None and n@out<0: b,c=c,b; n=-n
    u=np.array([0,0,1.]) if abs(n[2])<.8 else np.array([1.,0,0]); u=u-n*(u@n); u/=np.linalg.norm(u); w=np.cross(n,u)
    i=len(V)
    for p in (a,b,c): V.append(p);N.append(n);U.append([p@u,p@w])
    S[m]+= [i,i+1,i+2]   # Unity: 시계 방향이 앞 → 아래에서 맞춤
def quad(a,b,c,d,m,out): tri(a,b,c,m,out);tri(a,c,d,m,out)
def loft(rings,ms,cap0=None,cap1=None,ctr=(0,0)):
    k=len(rings[0][1])
    for i in range(len(rings)-1):
        z0,r0=rings[i];z1,r1=rings[i+1]
        for j in range(k):
            a,b=r0[j],r0[(j+1)%k];c,d=r1[(j+1)%k],r1[j]
            mid=np.array([(a[0]+b[0])/2-ctr[0],(a[1]+b[1])/2-ctr[1],0]); mm=ms[i][j] if isinstance(ms[i],(list,tuple)) else ms[i]
            quad((*a,z0),(*b,z0),(*c,z1),(*d,z1),mm,mid)
    for cap,(z,r),s in ((cap0,rings[0],-1),(cap1,rings[-1],1)):
        if cap is None: continue
        for j in range(1,k-1): tri((*r[0],z),(*r[j],z),(*r[j+1],z),cap,np.array([0,0,s]))
def hexa(w,h,cx=0,cy=0,ch=.38): # 모서리 깎은 상자 단면
    x=w/2;y=h/2;c=min(x,y)*ch*1.6; return [(cx+a,cy+b) for a,b in ((x,-y+c),(x,y-c),(x-c,y),(-x+c,y),(-x,y-c),(-x,-y+c),(-x+c,-y),(x-c,-y))]
# 몸통
loft([(-1.15,hexa(.7,.5)),(-.55,hexa(.95,.62)),(.35,hexa(.95,.62))],[1,1],cap0=2)
# 분홍 띠
loft([(.18,hexa(1.12,.78)),(.38,hexa(1.12,.78))],[3],cap0=3)
# 장갑 코 (앞이 뭉툭하고 넓음)
loft([(.38,hexa(1.2,.86)),(.8,hexa(1.14,.8)),(1.18,hexa(.62,.4))],[0,0],cap0=2,cap1=2)
# 눈: 코 앞 가로 띠
loft([(1.17,hexa(.42,.13)),(1.23,hexa(.38,.1))],[5],cap1=5)
# 등지느러미
loft([(-1.0,[(.05,.2),(.05,.62),(-.05,.62),(-.05,.2)]),(-.15,[(.05,.2),(.05,.3),(-.05,.3),(-.05,.2)])],[2],cap0=2,cap1=2)
for s in (-1,1):
    # 버팀대
    loft([(-.6,[(s*.4,-.08),(s*.4,.08),(s*.85,.08),(s*.85,-.08)]),(.0,[(s*.4,-.08),(s*.4,.08),(s*.85,.08),(s*.85,-.08)])],[2],cap0=2,cap1=2,ctr=(s*.62,0))
    # 추진 포드
    loft([(-1.05,hexa(.34,.4,s*.95)),(-.8,hexa(.42,.5,s*.95)),(.25,hexa(.42,.5,s*.95)),(.55,hexa(.2,.24,s*.95))],[2,0,3],cap0=2,cap1=2,ctr=(s*.95,0))
    loft([(-1.12,hexa(.24,.28,s*.95)),(-1.05,hexa(.24,.28,s*.95))],[4],cap0=4,ctr=(s*.95,0))
loft([(-1.24,hexa(.42,.26)),(-1.15,hexa(.42,.26))],[4],cap0=4)
# 감기는 방향: EN01과 같은 규칙인지 확인해 맞춤
e=json.load(open('/home/claude/pn/Assets/Resources/Ships/EN01.json'))['parts'][0]; ev=np.array(e['v']).reshape(-1,3);en=np.array(e['n']).reshape(-1,3);t=e['subs'][0]['t'][:3]
sg=np.sign(np.cross(ev[t[1]]-ev[t[0]],ev[t[2]]-ev[t[0]])@en[t[0]]); print('EN01 방향',sg)
for q in S:
    for i in range(0,len(q),3):
        a,b,c=q[i:i+3]
        if np.sign(np.cross(V[b]-V[a],V[c]-V[a])@N[a])!=sg: q[i+1],q[i+2]=q[i+2],q[i+1]
v=np.array(V);K=1.05; v*=K
f=lambda A,d:[round(float(x),d) for x in np.asarray(A).ravel()]
sz=v.max(0)-v.min(0); print('크기',sz,'삼각형',len(V)//3)
j=dict(size=f(sz,3),mats=mats,parts=[dict(name='Body',pos=[0.,0.,0.],v=f(v,4),n=f(N,3),uv=f(np.array(U)*K,4),subs=[dict(m=i,t=q) for i,q in enumerate(S) if q])])
json.dump(j,open('/home/claude/pn/Assets/Resources/Ships/EN10.json','w'),separators=(',',':'))
