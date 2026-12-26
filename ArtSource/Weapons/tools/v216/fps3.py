import sys; sys.path[:0]=['/home/claude/work216','/home/claude/work211/kit']
import view as V; V.O='/home/claude/work216/out/'
import numpy as np, fpv as F
from PIL import Image

def split(m,zn=.05,it=5):
    """가까운 면에 걸친 삼각형을 잘게 나눔 (그리는 도구가 걸친 삼각형을 통째로 버려 구멍처럼 보이던 것)"""
    m=dict(m); K=['P','N','U']; 
    for _ in range(it):
        z=m['P'][...,2]; c=(z.min(1)<zn)&(z.max(1)>zn)
        if not c.any(): break
        i=np.nonzero(c)[0]; k=np.nonzero(~c)[0]; q={}
        for a in K: v=m[a][i]; ab,bc,ca=(v[:,0]+v[:,1])/2,(v[:,1]+v[:,2])/2,(v[:,2]+v[:,0])/2; q[a]=np.concatenate([m[a][k]]+[np.stack(t,1) for t in((v[:,0],ab,ca),(ab,v[:,1],bc),(ca,bc,v[:,2]),(ab,bc,ca))])
        for a in m:
            if a in K: continue
            q[a]=[m[a][x] for x in k]+[m[a][x] for x in i]*4 if a=='T' else np.concatenate([m[a][k]]+[m[a][i]]*4)
        m=q
    return m
_p=F.persp
F.persp=lambda ms,W,H,fov,**k:_p([split(m) for m in ms],W,H,fov,**k)
F.O=V.O; F.suit(); Z=dict(w01_k44=.55,w02_rs8=.68,w03_rail=.34,w04_tool=.7,w05_marker=.6,w06_akm=1.)
def go(ns,o='/tmp/fps.png'):
    im=Image.new('RGB',(640*2,360*len(ns)))
    for i,n in enumerate(ns): im.paste(F.fin(F.fpview(n),1),(0,i*360)); im.paste(F.fin(F.fpview(n,1.,zoom=Z[n]),1),(640,i*360))
    im.save(o)
if __name__=='__main__': go(sys.argv[1:] or list(Z))
