# v043 주인공 기체 결합/분리 간섭 검사: 링 반쪽을 앞 경첩에서 ang° 벌리고 (날개 눕힌) 본체를 뒤로 dz 빼며, 본체 점이 링 삼각형 안(같은 높이 범위)에 들어가는지
#  실행: python ArtSource/Blend/tools/hero_clearance.py 0,0.3 16,20,26   (lift 목록, 각도 목록) → 처음 걸리는 dz (None = 안 걸림)
import json, os, numpy as np, sys
from matplotlib.path import Path
ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', '..'))
d=json.load(open(os.path.join(ROOT, 'Assets', 'Resources', 'Ships', 'HERO01.json')))
parts={p['name']:p for p in d['parts']}
def V(n): p=parts[n]; return np.array(p['v']).reshape(-1,3)+p['pos']
def tris(name):
    p=parts[name]; v=V(name); out=[]
    for s in p['subs']:
        for tt in np.array(s['t']).reshape(-1,3): out.append(v[list(tt)])
    return out
ringL=[n for n in parts if n.startswith('Ring_') and ('_L' in n or n.endswith('FL') or n.endswith('RL'))]
ringR=[n for n in parts if n.startswith('Ring_') and n not in ringL]
body=[n for n in parts if n not in ringL+ringR]
H=np.array([0,-0.68,7.6])
def roty(P, ang, h):
    c,s=np.cos(np.radians(ang)),np.sin(np.radians(ang)); Q=P-h
    return np.stack([Q[:,0]*c+Q[:,2]*s, Q[:,1], -Q[:,0]*s+Q[:,2]*c],1)+h
def finfold(P, side, ang):
    h=np.array([-1.0 if side=='L' else 1.0, -0.1, -4.27])
    a=np.radians(ang if side=='L' else -ang); c,s=np.cos(a),np.sin(a); Q=P-h
    return np.stack([Q[:,0]*c-Q[:,1]*s, Q[:,0]*s+Q[:,1]*c, Q[:,2]],1)+h
def dens(v, tl):
    pts=[v]
    for t in tl: pts.append(t.mean(0)[None]); pts.append(((t+np.roll(t,1,0))/2))
    return np.vstack(pts)
BP={}
for b in body:
    v=dens(V(b),tris(b))
    if b.startswith('TailFin_Blade') or b.startswith('TailFin_Hinge'): v=finfold(v,"L" if "_L" in b else "R",float(os.environ.get("FOLD","90")))
    BP[b]=v
RT=[(nm,t) for nm in ringL for t in tris(nm)]
RTR=[(nm,t) for nm in ringR for t in tris(nm)]
def collide(ang, dz, lift):
    for lst,sg in ((RT,1),(RTR,-1)):
        for nm,t in lst:
            t2=roty(t,ang*sg,H); lo,hi=t2[:,1].min(),t2[:,1].max(); pa=Path(t2[:,[0,2]])
            for b,v in BP.items():
                w=v+np.array([0,lift,-dz]); w=w[(w[:,1]>lo)&(w[:,1]<hi)]
                if len(w) and pa.contains_points(w[:,[0,2]]).any(): return (nm,b)
    return None
for lift in [float(x) for x in sys.argv[1].split(',')]:
  for ang in [float(x) for x in sys.argv[2].split(',')]:
    res=None
    for dz in np.arange(0,17.5,0.5):
        c=collide(ang,dz,lift)
        if c: res=(float(dz),c); break
    print('lift',lift,'ang',ang,'->',res)
