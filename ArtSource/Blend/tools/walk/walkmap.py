"""모함 안 걷기 지도: MS01.json → MS01_walk.bytes (칸 0.1 m · 설 수 있는 높이 · 몸 반지름 0.3 m · 키 1.7 m만큼 비어 있는 곳만)
   python3 walkmap.py <Assets/Resources/Ships>   (gcc · numpy 필요)
   모함 모델을 다시 뽑았을 때 순서: export_vessel.py → msrail.py → msdeck.py → walkmap.py
   계단 셋은 발판 대신 비탈로 바꿔 구움 (Z · R3 = 계단 자리)"""
import json,numpy as np,ctypes as C,sys,os,struct,subprocess,tempfile
from collections import deque
HERE=os.path.dirname(os.path.abspath(__file__)); SHIPS=sys.argv[1]
so=os.path.join(tempfile.mkdtemp(),'vox.so'); subprocess.check_call(['gcc','-O3','-march=native','-shared','-fPIC','-o',so,os.path.join(HERE,'vox.c'),'-lm']); lib=C.CDLL(so)
j=json.load(open(os.path.join(SHIPS,'MS01.json')))
T=[];TN=[]
for p in j['parts']:
    if p['name'] in('GuideLight','RailGlow','HatchGlow'): continue
    v=np.array(p['v'],np.float32).reshape(-1,3)+np.array(p.get('pos') or [0,0,0],np.float32)
    for s in p['subs']:
        t=np.array(s['t']).reshape(-1,3); T.append(v[t]); TN+=[j['mats'][s['m']]['name']]*len(t)
T=np.concatenate(T).astype(np.float32)
R=.1; CLR=17; STEP=4; RAD=3; ML=12
def bake(lo,hi):
    lo=np.array(lo,np.float32); hi=np.array(hi,np.float32); n=np.ceil((hi-lo)/R).astype(int); nx,ny,nz=map(int,n)
    m=((T.max(1)>=lo).all(1))&((T.min(1)<=hi).all(1)); t=T[m]; g=np.zeros(nx*ny*nz,np.uint8); ta=np.ascontiguousarray(t.reshape(-1,9))
    fp=lambda a:a.ctypes.data_as(C.POINTER(C.c_float))
    lib.vox(len(ta),fp(ta),fp(lo),C.c_float(R),nx,ny,nz,g.ctypes.data_as(C.c_void_p))
    out=np.empty((nx,nz,ML),np.int16); c=lib.stand(nx,ny,nz,g.ctypes.data_as(C.c_void_p),CLR,STEP,RAD,ML,out.ctypes.data_as(C.c_void_p))
    return lo,(nx,ny,nz),g.reshape(nx,nz,ny),out,c
def flood(out,seed,maxstep=4):
    nx,nz,_=out.shape; lab=np.zeros(out.shape,bool); dq=deque([seed]); lab[seed]=True
    while dq:
        x,z,l=dq.popleft(); h=out[x,z,l]
        for dx,dz in((1,0),(-1,0),(0,1),(0,-1)):
            X,Z=x+dx,z+dz
            if not(0<=X<nx and 0<=Z<nz): continue
            for L in range(ML):
                q=out[X,Z,L]
                if q<0: break
                if abs(int(q)-int(h))<=maxstep and not lab[X,Z,L]: lab[X,Z,L]=True; dq.append((X,Z,L))
    return lab
def ramp(p,q,w):
    p=np.array(p,float);q=np.array(q,float);d=q-p;h=np.array([d[0],0,d[2]]);h/=np.linalg.norm(h);s=np.array([h[2],0,-h[0]])*w/2
    a,b,c,e=p-s,p+s,q+s,q-s; return np.array([[a,b,c],[a,c,e]],np.float32)
g=np.array(['int_grate' in n for n in TN]); c=T.mean(1)
Z=[((-18,-22.8,-70),(-14,-16.4,-56)),((-23.2,-16.1,-71),(-15.4,-9.1,-62.5)),((-9.5,7.9,-67.5),(-6,12.7,-60))]
kill=np.zeros(len(T),bool)
ye=T[:,:,1].max(1)-T[:,:,1].min(1); trim=np.array(['int_trim' in n for n in TN])
for lo,hi in Z: kill|=(g|(trim&(ye<.26)))&(c>np.array(lo)).all(1)&(c<np.array(hi)).all(1)
d=np.array([.643,0,.766])
b0=np.array([-21.36,-15.98,-69.32]); b1=np.array([-17.11,-9.23,-64.26])
R3=[ramp((-16.12,-22.9,-56.7),(-16.12,-16.2,-69.2),3.0), ramp(b0-d*.45+[0,-.2,0],b1+d*.32+[0,.33,0],2.6), ramp((-7.65,7.8,-66.95),(-7.65,12.8,-61.9),2.5)]
T=np.concatenate([T[~kill]]+R3).astype(np.float32)

def grid(lo,hi,seeds,K):
    lo,n,g,out,c=bake(lo,hi); lab=np.zeros(out.shape,bool); info=[]
    for nm,(x,y,z) in seeds.items():
        X,Z=int((x-lo[0])/R),int((z-lo[2])/R); h=[abs(lo[1]+(q+1)*R-y) if q>=0 else 99 for q in out[X,Z]]; L=int(np.argmin(h))
        if h[L]>.25: print('  씨앗 없음',nm,out[X,Z]); continue
        f=flood(out,(X,Z,L)); info.append((nm,int(f.sum()),round(float(lo[1]+(out[f].min()+1)*R),1),round(float(lo[1]+(out[f].max()+1)*R),1))); lab|=f
    yy=lo[1]+(out+1)*R
    lab&=~((yy<-23.05)|((yy>-8.55)&(yy<-5)))      # 벽 밑 틈 · 진열 탁자 위 물건
    nx,nz,_=out.shape; H=np.zeros((nx,nz,K),np.float32)      # 0 = 막힘
    for x in range(nx):
        for z in range(nz):
            q=out[x,z][lab[x,z]]
            if len(q)>K: q=q[:K]
            H[x,z,:len(q)]=lo[1]+(q+1)*R+100     # 100을 더해 늘 양수
    # 계단이 매끈하게: 같은 층(차이 0.25 안쪽) 이웃 평균
    A=H.copy()
    for k in range(K):
        s=np.zeros((nx,nz),np.float32); c2=np.zeros((nx,nz),np.float32); b=H[:,:,k]
        for dx in range(-2,3):
            for dz in range(-2,3):
                best=np.zeros((nx,nz),np.float32); bd=np.full((nx,nz),9.,np.float32)
                for k2 in range(K):
                    o=np.roll(np.roll(H[:,:,k2],dx,0),dz,1); d=np.where(o>0,abs(o-b),9); m=d<bd; best[m]=o[m]; bd[m]=d[m]
                m=(bd<.25*max(abs(dx),abs(dz),1))&(b>0); s+=np.where(m,best,0); c2+=m
        A[:,:,k]=np.where(b>0,s/np.maximum(c2,1),0)
    print(info,'층 수',(H>0).sum(2).max()); return lo,A
AFT=grid((-26,-24,-75),(26,20,-39.5),dict(repair=(-3,-22.9,-57),armory=(-5,-8.9,-46),br1=(-3,7.8,-61),br2=(3,12.8,-64)),5)
TUN=grid((-11,-20.5,28),(11,-10,126),dict(aisle=(7,-19.1,34)),2)
if __name__=='__main__':
    buf=b'WALK'+struct.pack('<i',2)
    for lo,A in(AFT,TUN):
        nx,nz,K=A.shape; q=np.round(A*200).astype(np.uint16); buf+=struct.pack('<ffiii',lo[0],lo[2],nx,nz,K); r=[]     # 1 = 0.5 cm
        for k in range(K):
            f=q[:,:,k].ravel(); cut=np.flatnonzero(np.diff(f))+1; s=np.concatenate([[0],cut]); e=np.concatenate([cut,[len(f)]])
            for a,b in zip(s,e):
                l=b-a
                while l>0: m=min(l,65535); r.append((f[a],m)); l-=m
        buf+=struct.pack('<i',len(r))+np.array(r,np.uint16).tobytes()
    open(os.path.join(SHIPS,'MS01_walk.bytes'),'wb').write(buf); print('크기',len(buf))
