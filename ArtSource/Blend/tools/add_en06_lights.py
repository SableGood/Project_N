# 배틀크루저에 창문·항행등을 덧붙임 (덩치를 알 수 있는 기준: 창 하나 ≈ 0.9m) — 같은 이름이 있으면 지우고 다시
import json,random,numpy as np
P='/home/claude/pn/Assets/Resources/Ships/EN06.json'; j=json.load(open(P)); random.seed(7)
j['parts']=[p for p in j['parts'] if 'GlowWin' not in p['name'] and not p['name'].startswith('Nav_')]
names=[m['name'] for m in j['mats']]
def mat(n,c,e):
    if n not in names: j['mats'].append(dict(name=n,kind='glow',col=c,emi=e)); names.append(n)
    return names.index(n)
warm=mat('Mat_EN06_Window_Warm',[1.,.82,.5],1.6); cold=mat('Mat_EN06_Window_Cold',[.62,.86,1.],1.3); red=mat('Mat_EN06_Nav_Red',[1.,.22,.16],3.); white=mat('Mat_EN06_Nav_White',[.9,.95,1.],3.)
# EN06 삼각형 감기 방향
e=next(p for p in j['parts'] if p['name']=='Bow_Core_R'); ev=np.array(e['v']).reshape(-1,3);en=np.array(e['n']).reshape(-1,3);t=e['subs'][0]['t'][:3]; sg=np.sign(np.cross(ev[t[1]]-ev[t[0]],ev[t[2]]-ev[t[0]])@en[t[0]])
class B:
    def __init__(s): s.v=[];s.n=[];s.u=[];s.t={}
    def quad(s,c,n,u,w,h,m):
        c,n,u=map(lambda a:np.array(a,float),(c,n,u)); r=np.cross(n,u); i=len(s.v)
        q=[c-u*w/2-r*h/2,c+u*w/2-r*h/2,c+u*w/2+r*h/2,c-u*w/2+r*h/2]
        for p in q: s.v.append(p);s.n.append(n);s.u.append([0,0])
        a=[0,1,2,0,2,3] if np.sign(np.cross(q[1]-q[0],q[2]-q[0])@n)==sg else [0,2,1,0,3,2]
        s.t.setdefault(m,[]).extend(i+k for k in a)
    def out(s,name):
        f=lambda A,d:[round(float(x),d) for x in np.asarray(A).ravel()]
        return dict(name=name,pos=[0.,0.,0.],v=f(s.v,3),n=f(s.n,3),uv=f(s.u,2),subs=[dict(m=m,t=t) for m,t in s.t.items()])
# 삼각형 모음 → 옆에서 쏜 빛이 처음 닿는 겉면
T=[];
for p in j['parts']:
    v=np.array(p['v']).reshape(-1,3)+np.array(p['pos'])
    for s in p['subs']: T.append(v[np.array(s['t']).reshape(-1,3)])
T=np.concatenate(T); a,b,c=T[:,0],T[:,1],T[:,2]; e1,e2=b-a,c-a; NN=np.cross(e1,e2); NN/=np.linalg.norm(NN,axis=1)[:,None]+1e-9
def hit(o,d):
    o=np.array(o,float);d=np.array(d,float);h=np.cross(d,e2);det=(e1*h).sum(1);ok=abs(det)>1e-9;f=np.where(ok,1/np.where(ok,det,1),0);s=o-a;u=f*(s*h).sum(1);q=np.cross(s,e1);vv=f*(q@d);t=f*(e2*q).sum(1)
    m=ok&(u>=0)&(vv>=0)&(u+vv<=1)&(t>1e-3)
    if not m.any(): return None
    i=np.where(m)[0][t[m].argmin()]; n=NN[i]; n=n if n@d<0 else -n
    return o+d*t[i],n
def row(bl,s,y,z0,z1,step=1.7,lit=.68,w=.95,h=.42):
    k=0
    z=z0
    while z<z1:
        r=hit((s*60,y,z),(-s,0,0))
        if r and abs(r[1][0])>.86 and random.random()<lit:
            p,n=r; bl.quad(p+n*.05,n,(0,0,1),w,h,cold if random.random()<.22 else warm)
        z+=step
R={1:'R',-1:'L'}
for s in (1,-1):
    f=B()
    for y,z0,z1 in ((-4.6,26,54),(-6.6,44,53),(-8.8,27,53)): row(f,s,y,z0,z1)
    for y,z0,z1 in ((-4.4,-6,9),(-8.6,-6,9)): row(f,s,y,z0,z1)
    for y,z0,z1 in ((-4.4,-38,-24),(-6.6,-38,-25),(-8.8,-38,-24)): row(f,s,y,z0,z1)
    j['parts'].append(f.out(f'Flank_GlowWin_{R[s]}_1'))
    g=B()
    for y in (-2.6,-5.4,-8.2): row(g,s,y,-49.5,-41)
    j['parts'].append(g.out(f'Stern_GlowWin_{R[s]}_1'))
br=B()
for s in (1,-1):
    for y in (2.4,4.8,6.2): row(br,s,y,-37,-13,step=1.5,lit=.75,w=.8,h=.36)
j['parts'].append(br.out('Bridge_GlowWin'))
# 항행등: 뱃머리 · 옆구리 끝 · 함교 돛대 · 꼬리 (빨강 = 좌현 · 흰색 = 우현/위)
nv=B()
def lamp(p,m,r=.9):
    for n,u in (((1,0,0),(0,0,1)),((-1,0,0),(0,0,1)),((0,1,0),(1,0,0)),((0,-1,0),(1,0,0)),((0,0,1),(1,0,0)),((0,0,-1),(1,0,0))): nv.quad(np.array(p)+np.array(n)*r/2,n,u,r,r,m)
for s in (1,-1):
    m=white if s>0 else red
    lamp((s*21.4,-3,55.5),m); lamp((s*28.4,-9.6,-14.6),m,1.); lamp((s*25.6,-9.6,17.8),m,1.); lamp((s*24.6,1.2,-49),m,1.); lamp((s*13.9,-13.2,52),red,.9); lamp((s*15.5,-13.2,-49),red,.9)
lamp((3.1,19.3,-28.9),red,.8); lamp((-3.1,19.3,-28.9),red,.8); lamp((0,1.8,-51),red,1.)
j['parts'].append(nv.out('Nav_Glow'))
json.dump(j,open(P,'w'),separators=(',',':')); print(len(j['parts']),sum(len(p['v'])//12 for p in j['parts'] if 'GlowWin' in p['name'] or p['name']=='Nav_Glow'),'사각형')
