# 총 모델 만들기 도구 (v210): 옆모습 다각형 · 팔각 단면 · 돌림체로 덩어리를 만들고, 면마다 도트 그림(1px = 2mm)을 구워 한 장에 모음
#  좌표는 mm (x 오른쪽 · y 위 · z 총구) → 내보낼 때 m. 왼쪽·오른쪽 면은 같은 그림을 나눠 씀
import numpy as np, json, os, math
import mapbox_earcut as earcut
from PIL import Image
from embreex import rtcore_scene as rtcs
from embreex.mesh_construction import TriangleMesh
PX=2.0
A=lambda *a:np.array(a,float)
def nz(v): v=np.asarray(v,float); return v/max(1e-12,np.linalg.norm(v))
def area2(p): p=np.asarray(p,float); x,y=p[:,0],p[:,1]; return .5*np.sum(x*np.roll(y,-1)-np.roll(x,-1)*y)
def ccw(p): p=[tuple(q) for q in p]; return p if area2(p)>0 else p[::-1]
def inset(p,d):
    """반시계 다각형을 변마다 d[i]만큼 안으로 (모서리 1:1)"""
    p=np.asarray(p,float); n=len(p); out=[]
    e=np.roll(p,-1,0)-p; L=np.linalg.norm(e,axis=1,keepdims=True); e=e/np.maximum(L,1e-9); nn=np.stack([-e[:,1],e[:,0]],1)
    for i in range(n):
        a,b=(i-1)%n,i; A_=np.stack([nn[a],nn[b]]); r=np.array([nn[a]@p[i]+d[a],nn[b]@p[i]+d[b]])
        if abs(np.linalg.det(A_))<1e-4: out.append(p[i]+nn[b]*d[b]); continue
        q=np.linalg.solve(A_,r); v=q-p[i]; l=np.linalg.norm(v); m=3.5*max(d[a],d[b],1e-6); out.append(p[i]+v*min(1,m/max(l,1e-9)))
    return np.array(out)
def rnd(pts,r,n=2):
    """꼭짓점을 비스듬히 자름: pts = [(z,y) 또는 (z,y,r)]"""
    out=[]; N=len(pts)
    for i,p in enumerate(pts):
        c=np.array(p[:2],float); q=p[2] if len(p)>2 else r
        if q<=0: out.append(tuple(c)); continue
        a=np.array(pts[i-1][:2],float)-c; b=np.array(pts[(i+1)%N][:2],float)-c; la,lb=np.linalg.norm(a),np.linalg.norm(b); k=min(q,la*.45,lb*.45); s,e=c+a/la*k,c+b/lb*k
        if n==1: out+=[tuple((s+e)/2)]
        elif n==2: out+=[tuple(s),tuple(e)]
        else:
            for t in np.linspace(0,1,n): out.append(tuple((1-t)**2*s+2*t*(1-t)*c+t*t*e))
    return out
def octa(w,h,c,cx=0,cy=0,cb=None):
    """팔각 단면 (반폭 w · 반높이 h · 위 모서리 깎기 c · 아래 cb)"""
    cb=c if cb is None else cb; c=c if hasattr(c,'__len__') else (c,c); cb=cb if hasattr(cb,'__len__') else (cb,cb)
    return [(cx+w,cy-h+cb[1]),(cx+w,cy+h-c[1]),(cx+w-c[0],cy+h),(cx-w+c[0],cy+h),(cx-w,cy+h-c[1]),(cx-w,cy-h+cb[1]),(cx-w+cb[0],cy-h),(cx+w-cb[0],cy-h)]
def circ(r,n=12,cx=0,cy=0,rot=None):
    a=np.arange(n)*2*np.pi/n+(np.pi/n if rot is None else rot); return [(cx+r*np.cos(t),cy+r*np.sin(t)) for t in a]
def rotx(deg,piv=(0,0,0),mv=(0,0,0)):
    """x축 둘레로 돌림 (+ = 총구 쪽이 위로) · piv 둘레 · mv 옮김"""
    a=np.radians(deg); c,s=np.cos(a),np.sin(a); R=np.array([[1,0,0],[0,c,s],[0,-s,c]]); p=np.asarray(piv,float); M=np.eye(4); M[:3,:3]=R; M[:3,3]=p-R@p+np.asarray(mv,float); return M
class Prim:
    __slots__=('faces','mat','M','part','dec','glow','ao','smooth')
class Gun:
    def __init__(s,name): s.name=name; s.prims=[]; s.part='body'; s.M=np.eye(4); s.extra=[]
    class _at:
        def __init__(s,g,M,part): s.g=g; s.Mn=M; s.pn=part
        def __enter__(s): s.o=(s.g.M,s.g.part); s.g.M=s.g.M@(np.eye(4) if s.Mn is None else s.Mn); s.g.part=s.pn or s.g.part; return s.g
        def __exit__(s,*a): s.g.M,s.g.part=s.o
    def at(s,M=None,part=None): return Gun._at(s,M,part)
    def add(s,faces,mat,dec=None,kind=None):
        p=Prim(); p.faces=faces; p.mat=mat; p.M=s.M.copy(); p.part=s.part; p.dec=list(dec or []); p.glow=kind; s.prims.append(p); return p
    # ── 옆모습 밀어내기 (z,y) ──
    def ext(s,pts,w=None,x=None,ch=1.5,dp=None,holes=(),mat=None,dec=None,both=False,kind=None,hch=None):
        """pts (z,y) · 반폭 w 또는 x=(x0,x1) · ch = 모따기 (수 · 또는 변 바깥 법선(nz,ny) → 값) · both = 좌우 한 쌍"""
        x0,x1=(-w,w) if x is None else x; dp_=dp
        rings=[ccw(pts)]+[ccw(h)[::-1] for h in holes]; F=[]; R0=[];R1=[]
        for k,r in enumerate(rings):
            r=np.asarray(r,float); e=np.roll(r,-1,0)-r; L=np.linalg.norm(e,axis=1); on=np.stack([e[:,1],-e[:,0]],1)/np.maximum(L[:,None],1e-9)
            c=ch if k==0 else (hch if hch is not None else (ch if not callable(ch) else 1.0)); d=np.array([c(a,b) if callable(c) else c for a,b in on],float); d=np.maximum(d,1e-3)
            R0.append(r); R1.append(inset(r,d))
            D=dp_ if dp_ is not None else float(np.median(d)); D=min(D,(x1-x0)*.45); n=len(r)
            for i in range(n):
                j=(i+1)%n
                if L[i]<1e-6: continue
                a,b=r[i],r[j]; F.append((0,[(x1-D,a[1],a[0]),(x1-D,b[1],b[0]),(x0+D,b[1],b[0]),(x0+D,a[1],a[0])]))
                ia,ib=R1[k][i],R1[k][j]
                if D>.02:
                    F.append((1,[(x1,ia[1],ia[0]),(x1,ib[1],ib[0]),(x1-D,b[1],b[0]),(x1-D,a[1],a[0])])); F.append((1,[(x0+D,a[1],a[0]),(x0+D,b[1],b[0]),(x0,ib[1],ib[0]),(x0,ia[1],ia[0])]))
        V=np.concatenate(R1); ends=np.cumsum([len(r) for r in R1]).astype(np.uint32); T=earcut.triangulate_float64(V,ends).reshape(-1,3)
        fs=[dict(v=np.array(f,float),bev=bool(k)) for k,f in F]
        for X in(x1,x0): fs.append(dict(v=np.stack([np.full(len(V),X),V[:,1],V[:,0]],1),t=T.astype(int),n=A(1 if X==x1 else -1,0,0),rings=[len(r) for r in R1]))
        s._orient(fs); r=s.add(fs,mat,dec,kind)
        if both: s.ext(pts,x=(-x1,-x0),ch=ch,dp=dp,holes=holes,mat=mat,dec=dec,kind=kind,hch=hch)
        return r
    def _orient(s,fs):
        for f in fs:
            v=f['v']
            if 't' not in f: f['t']=np.array([[0,i,i+1] for i in range(1,len(v)-1)]); f['rings']=[len(v)]
            if 'n' not in f:
                n=np.zeros(3)
                for i in range(len(v)): n+=np.cross(v[i],v[(i+1)%len(v)])
                f['n']=nz(n)
    # ── 단면 잇기 (x,y) · 단면은 반시계 ──
    def loft(s,secs,mat,cap0=True,cap1=True,dec=None,kind=None,smooth=False):
        secs=[(z,np.asarray(p,float)) for z,p in secs]; fs=[]; n=len(secs[0][1])
        for (z0,a),(z1,b) in zip(secs[:-1],secs[1:]):
            cs=0 if abs(z1-z0)>1e-6 else 1
            for i in range(n):
                j=(i+1)%n; q=[(a[i][0],a[i][1],z0),(a[j][0],a[j][1],z0),(b[j][0],b[j][1],z1),(b[i][0],b[i][1],z1)]
                q=np.array(q); 
                if np.linalg.norm(q[0]-q[1])<1e-6 and np.linalg.norm(q[2]-q[3])<1e-6: continue
                nq=nz(np.cross(q[1]-q[0],q[3]-q[0])) if np.linalg.norm(np.cross(q[1]-q[0],q[3]-q[0]))>1e-6 else None
                if nq is not None and abs((q[2]-q[0])@nq)>.35: fs+=[dict(v=q[[0,1,2]]),dict(v=q[[0,2,3]])]   # 뒤틀린 면은 둘로
                else: fs.append(dict(v=q))
        if cap0: z,a=secs[0]; fs.append(dict(v=np.array([(p[0],p[1],z) for p in a[::-1]]),n=A(0,0,-1)))
        if cap1: z,a=secs[-1]; fs.append(dict(v=np.array([(p[0],p[1],z) for p in a]),n=A(0,0,1)))
        s._orient(fs); 
        # 법선: 안쪽으로 접히는 면(총구 속)도 단면 진행 방향으로 저절로 맞음
        return s.add(fs,mat,dec,kind)
    def rev(s,prof,mat,n=12,c=(0,0),dec=None,cap0=True,cap1=True,kind=None,rot=None):
        """돌림체: prof = [(z,r)…] 바깥을 뒤→앞으로 (속은 되돌아오며)"""
        return s.loft([(z,circ(max(r,.05),n,c[0],c[1],rot)) for z,r in prof],mat,cap0,cap1,dec,kind)
    def tube(s,z0,z1,r,mat,n=12,c=(0,0),dec=None,ch=1.0,kind=None):
        return s.rev([(z0,r-ch),(z0+ch,r),(z1-ch,r),(z1,r-ch)] if ch>0 else [(z0,r),(z1,r)],mat,n,c,dec,kind=kind)
    def cyl(s,p0,p1,r,mat,n=10,dec=None,ch=.8,kind=None):
        """아무 방향 원기둥: 자기 좌표 z = 축"""
        p0,p1=np.asarray(p0,float),np.asarray(p1,float); d=p1-p0; L=np.linalg.norm(d); f=d/L; u=A(0,1,0) if abs(f[1])<.95 else A(0,0,1); x=nz(np.cross(u,f)); y=np.cross(f,x); M=np.eye(4); M[:3,0]=x; M[:3,1]=y; M[:3,2]=f; M[:3,3]=p0
        with s.at(M): return s.tube(0,L,r,mat,n,(0,0),dec,ch,kind)
    def bar(s,p0,p1,w,h,mat,ch=1.0,dec=None,kind=None,c=None):
        p0,p1=np.asarray(p0,float),np.asarray(p1,float); d=p1-p0; L=np.linalg.norm(d); f=d/L; u=A(0,1,0) if abs(f[1])<.95 else A(0,0,1); x=nz(np.cross(u,f)); y=np.cross(f,x); M=np.eye(4); M[:3,0]=x; M[:3,1]=y; M[:3,2]=f; M[:3,3]=p0
        with s.at(M): return s.loft([(0,octa(w,h,ch)),(L,octa(w,h,ch))],mat,dec=dec,kind=kind)
    def box(s,x0,x1,y0,y1,z0,z1,mat,ch=1.2,dec=None,both=False,kind=None):
        return s.ext([(z0,y0),(z1,y0),(z1,y1),(z0,y1)],x=(x0,x1),ch=ch,mat=mat,dec=dec,both=both,kind=kind)

# ── 그림 (면마다 1px = 2mm) ──
class Mat:
    def __init__(s,c,noise=.05,edge=1.22,rough=1.,ramp=.07,grad=.06): s.c=A(*c); s.noise=noise; s.edge=edge; s.ramp=ramp; s.grad=grad; s.rough=rough
def hx(h): h=h.lstrip('#'); return tuple(int(h[i:i+2],16) for i in(0,2,4))
# 무늬: (평면, f(u,v) → (덮는 곳, 곱하기 or 색, 발광)) · 평면 s = 옆(z,y) · t = 위(z,x) · b = 아래(z,x) · f = 앞(x,y) · r = 뒤(x,y) · a = 어디나(z,y) · w = 둘레(z,각도 0~1)
class Dec:
    def __init__(s,pl,fn): s.pl=pl; s.fn=fn
def _seg(u,v,p,q):
    p,q=A(*p),A(*q); d=q-p; L2=max(d@d,1e-9); t=np.clip(((u-p[0])*d[0]+(v-p[1])*d[1])/L2,0,1); return np.hypot(u-p[0]-t*d[0],v-p[1]-t*d[1])
def line(*pts,pl='s',k=.52,hi=1.14,w=1.0):
    """홈: 어두운 1px + 아래 밝은 1px"""
    def f(u,v):
        d=np.min([_seg(u,v,a,b) for a,b in zip(pts[:-1],pts[1:])],0); e=np.min([_seg(u,v+PX,a,b) for a,b in zip(pts[:-1],pts[1:])],0); m=d<=w; h=(e<=w)&~m; o=np.ones(u.shape+(3,)); o[h]=hi; o[m]=k; return m|h,o,None,True
    return Dec(pl,f)
def poly(pts,c=None,k=None,pl='s',out=None,emi=None,hi=None):
    """채운 다각형: c = 색 · k = 곱하기 · out = 테두리 곱하기"""
    P=np.asarray(ccw(pts),float)
    def f(u,v):
        n=len(P); ins=np.ones(u.shape,bool); d=np.full(u.shape,1e9)
        ins=np.zeros(u.shape,bool); 
        for i in range(n):
            a,b=P[i],P[(i+1)%n]; c1=(a[1]>v)!=(b[1]>v); x=a[0]+(v-a[1])/((b[1]-a[1]) if abs(b[1]-a[1])>1e-9 else 1e-9)*(b[0]-a[0]); ins^=c1&(u<x); d=np.minimum(d,_seg(u,v,a,b))
        o=np.ones(u.shape+(3,)); mul=c is None
        if c is not None: o[ins]=np.array(c,float)
        elif k is not None: o[ins]=k
        if out is not None:
            q=ins&(d<PX*.99); o[q]=(o[q] if c is not None else 1)*out if c is not None else out
        if hi is not None:   # 아래쪽 안 테두리 밝게
            q=ins&(d<PX*.99)&(v<P[:,1].mean()); o[q]=(np.array(c,float) if c is not None else np.ones(3))*hi
        e=None
        if emi is not None: e=np.zeros(u.shape+(3,)); e[ins]=np.array(emi,float)
        return ins,o,e,mul
    return Dec(pl,f)
def rect(u0,v0,u1,v1,**k): return poly([(u0,v0),(u1,v0),(u1,v1),(u0,v1)],**k)
DK=(20,22,27)
def slot(u0,v0,u1,v1,r,c=DK,pl='s',lip=1.3):
    """긴 구멍: 어두운 속 + 아래 테두리 밝게 · 위 테두리 어둡게"""
    def f(u,v):
        d=_seg(u,v,(u0,v0),(u1,v1)); m=d<=r; dn=_seg(u,v+PX,(u0,v0),(u1,v1)); up=_seg(u,v-PX,(u0,v0),(u1,v1)); lo=(dn<=r)&~m; hi=(up<=r)&~m; o=np.zeros(u.shape+(3,)); o[m]=c; o[lo]=-lip; o[hi]=-.62; return m|lo|hi,o,None,False
    return Dec(pl,f)
def dot(u0,v0,r,c=DK,pl='s',lip=1.3): return slot(u0,v0,u0+.01,v0,r,c,pl,lip)
def screw(u0,v0,r=3.2,pl='s'):
    def f(u,v):
        d=np.maximum(abs(u-u0),abs(v-v0)); e=np.hypot(u-u0,v-v0); m=e<=r+.4; i=e<=r-1.6; o=np.ones(u.shape+(3,)); o[m]=.5; o[i]=1.12; return m,o,None,True
    return Dec(pl,f)
def many(fs): return list(fs)
def slants(u0,v0,n,du,h,tilt,r=1.6,pl='s',c=DK): return [slot(u0+i*du,v0,u0+i*du+tilt,v0+h,r,c,pl) for i in range(n)]
def ribs(u0,u1,step,pl='s',v0=-1e9,v1=1e9,k=.62,hi=1.12,ax=0,w=1.0):
    def f(u,v):
        q,o_=(u,v) if ax==0 else (v,u); m=(q>=u0)&(q<=u1)&(o_>=v0)&(o_<=v1); t=np.mod(q-u0,step); o=np.ones(u.shape+(3,)); a=m&(t<PX*w); b=m&(t>=PX*w)&(t<PX*(w+1)); o[a]=k; o[b]=hi; return a|b,o,None,True
    return Dec(pl,f)
def stripes(u0,v0,u1,v1,step,c1,c2,slope=1.,pl='s'):
    def f(u,v):
        m=(u>=u0)&(u<=u1)&(v>=v0)&(v<=v1); t=np.mod(u-(v-v0)*slope-u0,step)<step*.5; o=np.zeros(u.shape+(3,)); o[m&t]=c1; o[m&~t]=c2; return m,o,None,False
    return Dec(pl,f)
def led(u0,v0,u1,v1,c,emi=.72,pl='s'):
    """빛나는 줄: 가운데 밝고 가장자리 그 색 · 둘레 어두운 홈"""
    c=np.array(c,float); emi=c*emi
    def f(u,v):
        g=(u>=u0-PX)&(u<=u1+PX)&(v>=v0-PX)&(v<=v1+PX); m=(u>=u0)&(u<=u1)&(v>=v0)&(v<=v1); o=np.zeros(u.shape+(3,)); o[g]=-.45; o[m]=c; e=np.zeros(u.shape+(3,)); e[m]=emi; return g,o,e,False
    return Dec(pl,f)
def pled(pts,c,w=1.6,pl='s'):
    c=np.array(c,float)
    def f(u,v):
        d=np.min([_seg(u,v,a,b) for a,b in zip(pts[:-1],pts[1:])],0); g=d<=w+PX; m=d<=w; o=np.zeros(u.shape+(3,)); o[g]=-.45; o[m]=c; e=np.zeros(u.shape+(3,)); e[m]=c; return g,o,e,False
    return Dec(pl,f)
def band(z0,z1,c=None,k=None,out=.55):
    """둘레 띠 (z 구간)"""
    def f(u,v):
        m=(u>=z0)&(u<=z1); o=np.ones(u.shape+(3,)); 
        if c is not None: o[m]=c
        else: o[m]=k
        if out: g=((u>=z0-PX)&(u<z0))|((u>z1)&(u<=z1+PX)); o[g]=out if c is None else -out; m=m|g
        return m,o,None,c is None
    return Dec('a',f)
def h3(a,b,c,s=0):
    x=(a.astype(np.int64)*73856093)^(b.astype(np.int64)*19349663)^(c.astype(np.int64)*83492791)^(s*2654435761); x=(x^(x>>13))*1274126177&0xffffffff; x^=x>>16; return (x&0xffff)/65535.
def shade(m,prim,p,n,bev,bd):
    """자기 좌표 p · 법선 n · 가장자리까지 px → 색(0~255) · 발광"""
    c=np.repeat(m.c[None],len(p),0).copy(); q=np.floor(p/PX+.5).astype(int)
    big=h3(q[:,0]//5,q[:,1]//4,q[:,2]//9,1); sm=h3(q[:,0],q[:,1],q[:,2],2); f=1+(big-.5)*m.noise+(sm-.5)*m.noise*.9*(sm>.86)
    c=c*f[:,None]
    if bev: c=c*m.edge*(1-.09*(h3(q[:,0]//3,q[:,1]//3,q[:,2]//3,5)>.8))[:,None]
    emi=np.zeros_like(c); an=np.abs(n)
    for d in prim.dec:
        if d.pl=='s': ok=an[0]>.5; u,v=p[:,2],p[:,1]
        elif d.pl=='t': ok=n[1]>.5; u,v=p[:,2],p[:,0]
        elif d.pl=='b': ok=n[1]<-.5; u,v=p[:,2],p[:,0]
        elif d.pl=='f': ok=n[2]>.5; u,v=p[:,0],p[:,1]
        elif d.pl=='r': ok=n[2]<-.5; u,v=p[:,0],p[:,1]
        else: ok=True; u,v=p[:,2],p[:,1]
        if not ok: continue
        k,o,e,mul=d.fn(u,v)
        if mul: c[k]=c[k]*o[k]
        else:
            neg=k&(o[:,0]<0); pos=k&~neg; c[neg]=c[neg]*-o[neg]; c[pos]=o[pos]*(1+(sm[pos,None]-.5)*.04)
        if e is not None: g=e.sum(1)>0; emi[g]=e[g]; 
        if e is not None: emi[k&~g]=0
    return c,emi

# ── 굽기 · 내보내기 ──
import rectpack
def _near(P,rings,u,v):
    """점이 다각형 밖이면 가장 가까운 테두리 점(조금 안쪽)으로 · 가장자리 거리"""
    ins=np.zeros(u.shape,bool); bd=np.full(u.shape,1e9); bu=u.copy(); bv=v.copy(); s=0
    for r in rings:
        R=P[s:s+r]; s+=r
        for i in range(r):
            a,b=R[i],R[(i+1)%r]; c1=(a[1]>v)!=(b[1]>v); dy=b[1]-a[1]; x=a[0]+(v-a[1])/(dy if abs(dy)>1e-9 else 1e-9)*(b[0]-a[0]); ins^=c1&(u<x)
            d=b-a; t=np.clip(((u-a[0])*d[0]+(v-a[1])*d[1])/max(d@d,1e-9),.02,.98); qx,qy=a[0]+t*d[0],a[1]+t*d[1]; e=np.hypot(u-qx,v-qy); m=e<bd; bd=np.where(m,e,bd); bu=np.where(m,qx,bu); bv=np.where(m,qy,bv)
    return ins,bd,np.where(ins,u,bu),np.where(ins,v,bv)
def bake(g,out,mats,meta,size=None,rays=40,aod=55.,seed=4,aomin=.40):
    """mats: 이름→Mat · meta: JSON 값들(m) · 특별 재질은 prim.glow = dict(kind,col,emi)"""
    faces=[]
    for p in g.prims:
        R=p.M[:3,:3]
        for f in p.faces:
            w=f['v']@R.T+p.M[:3,3]; n=R@f['n']; t=np.asarray(f['t']); q=w[t]; ar=np.linalg.norm(np.cross(q[:,1]-q[:,0],q[:,2]-q[:,0]),axis=1); t=t[ar>1e-5]
            if not len(t): continue
            q=w[t]; s=np.einsum('ij,j->i',np.cross(q[:,1]-q[:,0],q[:,2]-q[:,0]),n); t=np.where((s<0)[:,None],t[:,[0,2,1]],t); faces.append(dict(p=p,f=f,w=w,n=n,t=t))
    # 가려짐 (AO): 몸통 = 몸통끼리 · 탄창 등 = 모두
    tr=np.concatenate([F['w'][F['t']] for F in faces if F['p'].part in('body',) or not F['p'].glow]).astype(np.float32); own=[F for F in faces if F['p'].part!='mag']; tb=np.concatenate([F['w'][F['t']] for F in own]).astype(np.float32)
    def sc(T): s=rtcs.EmbreeScene(); TriangleMesh(s,T); return s
    SA,SB=sc(tr),sc(tb); rng=np.random.default_rng(seed)
    k=np.arange(rays)+.5; ph=np.pi*(1+5**.5)*k; z=np.sqrt(1-k/rays); rr=np.sqrt(k/rays); H=np.stack([rr*np.cos(ph),rr*np.sin(ph),z],1)
    def ao(P,n,S):
        a=nz(np.cross(n,(0,0,1) if abs(n[2])<.9 else (1,0,0))); b=np.cross(n,a); D=(H[:,:1]*a+H[:,1:2]*b+H[:,2:]*n).astype(np.float32); m=len(P); o=(np.repeat(P+n*.25,rays,0)).astype(np.float32); d=np.tile(D,(m,1)); r=S.run(o,d,query='DISTANCE'); r=np.where(np.isfinite(r)&(r>=0),r,1e9); return (np.clip(r/aod,0,1)**.8).reshape(m,rays).mean(1)
    charts={}; use=[]
    for F in faces:
        p,f=F['p'],F['f']
        if p.glow: use.append(None); continue
        v=f['v']; n=f['n']; r=np.round(F['w'],2)+0.; k0=tuple(sorted(map(tuple,r))); r2=r*A(-1,1,1)+0.; k1=tuple(sorted(map(tuple,r2))); key=(p.mat,min(k0,k1),tuple(np.round(np.abs(F['n'][:1]),2)),tuple(np.round(F['n'][1:],2)+0.))
        if abs(n[2])<.9: ua=nz(A(0,0,1)-n*n[2])
        else: ua=nz(A(1,0,0)-n*n[0])
        va=np.cross(n,ua); va=va*(1 if (va[1]>1e-6 or (abs(va[1])<=1e-6 and va[0]>0)) else -1)
        if key not in charts:
            uv=np.stack([v@ua,v@va],1); lo=np.floor(uv.min(0)/PX+1e-6)*PX; nn=np.maximum(1,np.ceil((uv.max(0)-lo)/PX-1e-6)).astype(int); charts[key]=dict(F=F,ua=ua,va=va,lo=lo,n=nn,uv=uv,o=(n@v[0]),flip=k0>k1)
        use.append((key,)) 
    C=list(charts.values()); sizes=[size] if size else [(256,256),(512,256),(512,512),(1024,512),(1024,1024)]
    for W,HH in sizes:
        pk=rectpack.newPacker(rotation=False,sort_algo=rectpack.SORT_LSIDE,pack_algo=rectpack.MaxRectsBssf); [pk.add_rect(int(c['n'][0])+2,int(c['n'][1])+2,i) for i,c in enumerate(C)]; pk.add_bin(W,HH); pk.pack(); got=pk.rect_list()
        if len(got)==len(C): break
    else: raise SystemExit(f'{g.name}: 안 들어감 {len(got)}/{len(C)}')
    img=np.zeros((HH,W,3)); emi=np.zeros((HH,W,3)); used=0
    for _,x,y,w,h,i in got:
        c=C[i]; F=c['F']; p,f=F['p'],F['f']; c['at']=(x+1,y+1); nu,nv=c['n']; iu,iv=np.meshgrid(np.arange(-1,nu+1),np.arange(-1,nv+1)); u=(c['lo'][0]+(iu+.5)*PX).ravel(); v=(c['lo'][1]+(iv+.5)*PX).ravel(); used+=w*h
        ins,bd,qu,qv=_near(c['uv'],f['rings'],u,v); P=np.outer(qu,c['ua'])+np.outer(qv,c['va'])+f['n']*c['o']; Pr=np.outer(np.clip(u,c['lo'][0],c['lo'][0]+nu*PX),c['ua'])+np.outer(np.clip(v,c['lo'][1],c['lo'][1]+nv*PX),c['va'])+f['n']*c['o']
        m=mats[p.mat]; col,e=shade(m,p,np.where(ins[:,None],Pr,P),f['n'],f.get('bev',False),bd)
        WP=P@p.M[:3,:3].T+p.M[:3,3]; a=ao(WP,F['n'],SA if p.part!='body' else SB); a=aomin+(1-aomin)*np.clip(a*1.12,0,1)
        if not f.get('bev') and min(nu,nv)>=4: a=a*np.where(bd<PX*.8,1.07,1.)
        y01=(WP[:,1]-g.lo)/(g.hi-g.lo); a=a*(1-m.grad*(1-y01)*1.6)
        L=col*a[:,None]; q=np.max(L,1)/255; lv=.024; qq=np.maximum(np.round(q/lv),1)*lv; L=L*(qq/np.maximum(q,1e-4))[:,None]; L=np.where(e.sum(1)[:,None]>0,col,L)
        img[y:y+h,x:x+w]=L.reshape(h,w,3); emi[y:y+h,x:x+w]=e.reshape(h,w,3)
    # 내보내기 (v는 위가 1)
    ml=[dict(name=f'{g.name}_atlas',kind='atlas',col=[1,1,1],emi=0,tex=g.name+'_atlas')]; mi={}; parts={}; tris=0
    for F,us in zip(faces,use):
        p,f=F['p'],F['f']; d=parts.setdefault(p.part,{}); 
        if us is None:
            k=json.dumps(p.glow); 
            if k not in mi: mi[k]=len(ml); ml.append(dict(name=f"{g.name}_{p.glow['kind']}{len(ml)}",kind=p.glow['kind'],col=p.glow['col'],emi=p.glow.get('emi',0)))
            m=mi[k]; n=f['n']; ua=nz(A(0,0,1)-n*n[2]) if abs(n[2])<.9 else A(1,0,0); va=np.cross(n,ua); uv=np.stack([f['v']@ua,f['v']@va],1)/1000
        else:
            c=charts[us[0]]; m=0; v=f['v']; cp=c['F']
            if cp is F: uv=c['uv']
            else:   # 거울: 세상 자리로 짝을 찾음
                a_=np.round(F['w'],2); b_=np.round(cp['w'],2); w0=a_; D0=np.linalg.norm(w0[:,None]-b_[None],axis=2); D1=np.linalg.norm((w0*A(-1,1,1))[:,None]-b_[None],axis=2); D=D0 if D0.min(1).max()<=D1.min(1).max() else D1; uv=c['uv'][D.argmin(1)]
            x,y=c['at']; uv=np.stack([(x+(uv[:,0]-c['lo'][0])/PX)/W,1-(y+(uv[:,1]-c['lo'][1])/PX)/HH],1)
        s=d.setdefault(m,dict(v=[],n=[],uv=[],t=[],c=0)); s['v'].append(F['w']/1000); s['n'].append(np.repeat(F['n'][None],len(F['w']),0)); s['uv'].append(uv); s['t'].append(F['t']+s['c']); s['c']+=len(F['w']); tris+=len(F['t'])
    def pack(d,name=None,role=None,org=None):
        V=[];N=[];U=[];S=[];b=0
        for m,s in sorted(d.items()):
            v=np.concatenate(s['v']); V.append(v-(org if org is not None else 0)); N.append(np.concatenate(s['n'])); U.append(np.concatenate(s['uv'])); S.append(dict(m=m,t=(np.concatenate(s['t'])+b).ravel().tolist())); b+=len(v)
        r=dict(v=[round(float(x),5) for x in np.concatenate(V).ravel()],n=[round(float(x),4) for x in np.concatenate(N).ravel()],uv=[round(float(x),6) for x in np.concatenate(U).ravel()],subs=S)
        if name: r.update(name=name,role=role)
        return r
    j=dict(scale=1.0,**{k:v for k,v in meta.items()}); j['mats']=ml; j['body']=pack(parts.pop('body'))
    if 'mag' in parts: j['mag']=pack(parts.pop('mag'))
    j['parts']=[pack(d,nm.split(':')[1],nm.split(':')[0],np.array(meta['spp']) if nm.startswith('spin') else None) for nm,d in parts.items()]
    os.makedirs(out+'/json',exist_ok=True); os.makedirs(out+'/tex',exist_ok=True); json.dump(j,open(f'{out}/json/{g.name}.json','w'),separators=(',',':'),ensure_ascii=False)
    Image.fromarray(np.clip(img,0,255).astype(np.uint8)).save(f'{out}/tex/{g.name}_atlas.png')
    if emi.any(): Image.fromarray(np.clip(emi,0,255).astype(np.uint8)).save(f'{out}/tex/{g.name}_atlas_emi.png')
    elif os.path.exists(f'{out}/tex/{g.name}_atlas_emi.png'): os.remove(f'{out}/tex/{g.name}_atlas_emi.png')
    print(f'{g.name}: 삼각형 {tris} · 그림 {W}×{HH} ({used/W/HH*100:.0f}%) · 판 {len(C)}'); return j
def finish(g,out,mats,meta,**k):
    y=np.concatenate([(f['v']@p.M[:3,:3].T+p.M[:3,3])[:,1] for p in g.prims for f in p.faces]); g.lo,g.hi=y.min(),y.max(); return bake(g,out,mats,{a:([round(float(x)/1000,5) for x in b] if b is not None and a in('muzzle','grip','mp','ej','hl','hold','spp','sight') else b) for a,b in meta.items() if b is not None},**k)
