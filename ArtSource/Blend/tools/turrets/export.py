"""요격 모듈 27종 → Resources/Turret/T/<코드>.json + TurretAtlas.json (그림 한 장 · base64 PNG)
 쓰는 법: python3 export.py <Resources 폴더>  · 모델 = tur2.py · 도구 = kit2.py"""
import json,sys,os,io,base64,hashlib
from kit2 import *
from tur2 import *
import tur2 as TT
from PIL import Image
SZ=512; tiles={}; order=[]
def tile(a):
    a=np.ascontiguousarray((np.clip(a,0,1)*255).astype(np.uint8)); k=hashlib.md5(a.tobytes()+str(a.shape).encode()).hexdigest()
    if k not in tiles: tiles[k]=a; order.append(k)
    return k
def tiles_of(p):   # → [(점, 법선, 그림 열쇠, 도트 좌표) 또는 (점, 법선, None, 빛 색)]
    out=[]
    class _T: pass
    t=T(); t.base=p
    F,info,pos,AH=bake(t,'_x'); A=lib._t['_x'].astype(float)/255
    for i,(q,m,n,q0,n0) in enumerate(F):
        if m in GLW: out.append((q,n,None,GLW[m])); continue
        if i in info:
            j,W,H,u0,v1,u,v=info[i]; x,y=pos[j]; a=A[y:y+H,x:x+W].copy()
            if m[0]=='#' and m[1]=='n': z=a[...,3]==0; a[z,:3]=ARM['A']*.98; a[z,3]=1
            uu=np.clip((q0@u-u0)/PX,.03,W-.03); vv=np.clip((v1-q0@v)/PX,.03,H-.03); out.append((q,n,tile(a[...,:3]),np.stack([uu,vv],1)))
        else: a=np.ones((2,2,3))*PNT[m]; out.append((q,n,tile(a),np.full((len(q),2),1.)))
    return out
def collect(code):
    t=getattr(TT,code)(); return t,tiles_of(t.base),tiles_of(t.yaw),tiles_of(t.gun),[(pv,tiles_of(p)) for p,pv in t.spin]
D={c:collect(c) for c,_ in LIST}
# 그림 담기 (가장자리 1도트를 둘러 번짐 방지)
at={}; x=y=rh=0
for k in sorted(order,key=lambda k:(-tiles[k].shape[0],-tiles[k].shape[1])):
    h,w=tiles[k].shape[:2]
    if x+w+2>SZ: x=0;y+=rh;rh=0
    at[k]=(x+1,y+1); x+=w+2; rh=max(rh,h+2)
HT=1
while HT<y+rh: HT*=2
A=np.zeros((HT,SZ,3),np.uint8)
for k,(x,y) in at.items():
    a=tiles[k]; h,w=a.shape[:2]; A[y-1:y+h+1,x-1:x+w+1]=np.pad(a,((1,1),(1,1),(0,0)),'edge')
R4=lambda a:[float(round(v,4)) for v in np.asarray(a,float).ravel()]
def mesh(P):
    v=[];uv=[];tr=[];gl={}
    for q,n,k,d in P:
        b=len(v)//3; N=np.cross(q[1]-q[0],q[2]-q[0])
        if np.linalg.norm(N)<1e-9: N=np.cross(q[2]-q[0],q[-1]-q[0])
        flip=N@n<0; v+=R4(q); 
        if k is None: uv+=[0,0]*len(q); dst=gl.setdefault('%02x%02x%02x'%tuple((np.clip(d,0,1)*255).astype(int)),[])
        else: ox,oy=at[k]; uv+=[float(round(c,5)) for a in d for c in((ox+a[0])/SZ,1-(oy+a[1])/HT)]; dst=tr
        for i in range(1,len(q)-1): dst+=[b,b+i+1,b+i] if flip else [b,b+i,b+i+1]
    return dict(v=v,uv=uv,t=tr,g=[dict(c=c,t=t) for c,t in gl.items()])
out=sys.argv[1]+'/Turret'; os.makedirs(out+'/T',exist_ok=True); tot=0;nt=0
for c,(t,b,y_,g,sp) in D.items():
    j=dict(code=c,piv=R4(t.piv),muz=R4(np.array(t.muz)),mesh=[mesh(b),mesh(y_),mesh(g)],spin=[dict(piv=R4(pv),speed=900.,mesh=mesh(p)) for pv,p in sp])
    s=json.dumps(j,separators=(',',':')); open(f'{out}/T/{c}.json','w',newline='').write(s); tot+=len(s); nt+=sum(len(m['t'])//3 for m in j['mesh'])+sum(len(q['mesh']['t'])//3 for q in j['spin'])
bio=io.BytesIO(); Image.fromarray(A).save(bio,'PNG'); open(out+'/TurretAtlas.json','w',newline='').write(json.dumps(dict(png=base64.b64encode(bio.getvalue()).decode())))
print('그림',A.shape,len(order),'장 · 모델',tot//1024,'KB · 삼각형 평균',nt//len(D),'· PNG',len(bio.getvalue())//1024,'KB')
