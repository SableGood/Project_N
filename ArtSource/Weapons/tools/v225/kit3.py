# 총 모델 만들기 3 (v216): 3면도(큰 옆 · 반대쪽 옆 · 비스듬히) → kit2와 같은 방식 + ① 원본 크기 그림에서 바로 뜸 ② 좌우 그림을 따로(two) ③ 그림 고치기(patch) ④ 색깔 발광(하늘 · 빨강)
import cv2,numpy as np,json,os,math
import sys; sys.path[:0]=['/home/claude/work211/kit']
import kit0; from kit0 import *; from kit0 import _seg
import refs
from shapely.geometry import Polygon,MultiPolygon,box as sbox,Point as Pt
from shapely.ops import unary_union
from shapely import affinity
from scipy import ndimage as ndi
kit0.PX=1.5
UP=3
_mc={}
def silh(n,extra=()):
    if n in _mc: return _mc[n]
    m=refs.load(n)[1].copy()
    for q in EXTRA.get(n,[]): cv2.fillPoly(m,[(np.array(q)*UP).astype(np.int32)],1)
    c,hi=cv2.findContours(m,cv2.RETR_CCOMP,cv2.CHAIN_APPROX_NONE); out=[]; hi=hi[0]
    sm=lambda q:ndi.gaussian_filter1d((q[:,0]+.5)/UP,1.6,axis=0,mode='wrap')
    for i,q in enumerate(c):
        if hi[i][3]>=0 or len(q)<12: continue
        ho=[]; j=hi[i][2]
        while j>=0:
            if cv2.contourArea(c[j])>30*UP*UP: ho.append(sm(c[j]))
            j=hi[j][0]
        p=Polygon(sm(q),ho).buffer(0)
        if p.area>25: out.append(p)
    _mc[n]=unary_union(out); return _mc[n]
EXTRA={}; USM=.45   # 선·음영을 조금 또렷하게 (도트로 줄여도 판 이음이 남게)
_cl={}
PATCH={}   # 이름 → [(다각형, 색 RGB)…] · 그림을 뜨기 전에 덧칠
def clean(n,im=None,m=None,key=None):
    """도면 그림(원본 크기): 총 바깥 · 검은 테두리는 바로 안쪽 색으로 채움 → 가장자리에서 배경·검은 줄이 안 묻음"""
    key=key or n
    if key in _cl: return _cl[key]
    if im is None: im=refs.load(n)[0].copy(); m=refs.load(n)[1].copy()
    im=im.copy(); m=m.copy()
    for q,c in PATCH.get(key,[]): cv2.fillPoly(im,[(np.array(q)*UP).astype(np.int32)],tuple(int(x) for x in c[::-1]),cv2.LINE_AA); cv2.fillPoly(m,[(np.array(q)*UP).astype(np.int32)],1)
    d=cv2.distanceTransform(m,cv2.DIST_L2,5); ok=d>=6.; rid=(d>=2.)&(d>=cv2.dilate(d,np.ones((9,9),np.uint8)))&(d<6.); ok|=rid; _,ix=ndi.distance_transform_edt(~ok,return_indices=True); q=im[ix[0],ix[1]].astype(np.float32); q=np.clip(q+USM*(q-cv2.GaussianBlur(q,(0,0),14)),0,255); _cl[key]=q; return _cl[key]
def polys(g):
    if g.is_empty: return []
    if g.geom_type=='Polygon': return [g] if g.area>.4 else []
    return [q for x in getattr(g,'geoms',[]) for q in polys(x)]
def tri2(p):
    r=[np.array(p.exterior.coords)[:-1]]+[np.array(i.coords)[:-1] for i in p.interiors]; V=np.concatenate(r); return V,earcut.triangulate_float64(V,np.cumsum([len(x) for x in r]).astype(np.uint32)).reshape(-1,3).astype(int)
def cyw(c,r,n=5,k=1.,e=0.):
    """둥근 단면: v축 c 가운데 반지름 r → [(v,반폭)…] · k = 폭 배율"""
    a=np.linspace(-90,90,n*2+1); return [(c+r*math.sin(math.radians(t)),max(e,r*k*math.cos(math.radians(t)))) for t in a]
def ocw(y0,y1,w,c0,c1=None,e=None):
    """팔각 단면: 위 y0 · 아래 y1 · 반폭 w · 모서리 깎기 c0(위) c1(아래) · e = 끝 반폭 줄임"""
    c1=c0 if c1 is None else c1; a=c0 if e is None else e; b=c1 if e is None else e; return [(y0,w-a),(y0+c0,w),(y1-c1,w),(y1,w-b)]
class PPart: pass
def sd_(p): return [-1,1] if (p.x0 is None or p.both is True) else ([1] if p.both=='R' else [-1])
class BGun(kit0.Gun):
    def __init__(s,name,ref,X0,Y0,S,top=None,front=None,rear=None,gain=1.,sat=1.,emi=(),main=-1,alt=None):
        super().__init__(name); s.ref,s.X0,s.Y0,s.S=ref,X0,Y0,S; s.top=top; s.front=front; s.rear=rear; s.gain=gain; s.sat=sat; s.pp=[]; s.emi=list(emi); s.main=main; s.alt=alt; s.two_=False
    def R(s,x0,y0,x1,y1,**k): return s.Q([(x0,y0),(x1,y0),(x1,y1),(x0,y1)],**k)
    def Q(s,pts,grow=.2,tol=.7,sm=0,all=False,cut=()):
        """총 윤곽 ∩ 구역 · cut = 뺄 다각형들"""
        g=silh(s.ref).buffer(grow)
        if sm: g=g.buffer(sm).buffer(-2*sm).buffer(sm)
        g=g.simplify(tol).intersection(Polygon(pts).buffer(0))
        for c in cut: g=g.difference(c if hasattr(c,'area') else Polygon(c).buffer(0))
        ps=sorted(polys(g),key=lambda p:-p.area)
        if not ps: raise SystemExit(f'{s.name}: 빈 구역 {pts}')
        return MultiPolygon(ps) if all else ps[0]
    def P(s,pts,r=0,n=2): return Polygon(rnd([tuple(p) for p in pts],r,n) if r else [tuple(p[:2]) for p in pts]).buffer(0)
    def part_(s,G,w,ch=2.,dp=None,x0=None,both=True,rot=0,piv=(0,0),zk=None,cx=0,mat=None,top=True,dim=1.,wall=None,fill=None,sd=True,soft=False,two=None):
        """G 도면 다각형 · w 반폭 또는 [(v,반폭)…] · zk = [(u,배율)…] · rot/piv = 기운 부품의 자기 축(도) · x0 = 옆에 붙는 판의 안쪽 면(좌우 한 쌍, both=False면 왼쪽만) · cx 옮김
           mat = 도면 대신 단색 · wall = 둘레 색(sRGB) · fill = 가려진 곳 색"""
        p=PPart(); p.G=G; p.w=sorted(w) if isinstance(w,(list,tuple)) else [(-1e4,w),(1e4,w)]; p.zk=sorted(zk) if zk else [(-1e4,1.),(1e4,1.)]; p.ch=ch; p.dp=ch if dp is None else dp; p.x0=x0; p.both=both; p.rot=rot; p.piv=piv; p.cx=cx; p.mat=mat; p.part=s.part; p.dim=dim; p.top=top; p.wall=wall; p.fill=fill; p.sd=sd; p.soft=soft; p.two=(s.two_ if two is None else two) and s.alt is not None and both is True; s.pp.append(p); return p
    def loc(s,p,V): a=math.radians(p.rot); c,k=math.cos(a),math.sin(a); V=np.asarray(V,float)-p.piv; return np.stack([V[...,0]*c+V[...,1]*k,-V[...,0]*k+V[...,1]*c],-1)+p.piv
    def wld(s,p,V): a=math.radians(p.rot); c,k=math.cos(a),math.sin(a); V=np.asarray(V,float)-p.piv; return np.stack([V[...,0]*c-V[...,1]*k,V[...,0]*k+V[...,1]*c],-1)+p.piv
    def W(s,p,L): a=np.array(p.w,float); b=np.array(p.zk,float); return np.interp(L[...,1],a[:,0],a[:,1])*np.interp(L[...,0],b[:,0],b[:,1])
    kx=1.   # 도면 부품만 두께 배율 (비스듬한 그림과 비율 맞추기)
    def up(s,X,Y,x): return np.stack([np.asarray(x,float)*s.S*s.kx,(s.Y0-np.asarray(Y))*s.S,(s.X0-np.asarray(X))*s.S],-1)
    def z(s,X): return (s.X0-X)*s.S
    def y(s,Y): return (s.Y0-Y)*s.S
class Chart: pass
def build(g):
    out=[]; S=g.S
    for p in g.pp:
        Ys=[y for y,_ in p.w if abs(y)<9e3]; Xs=[x for x,_ in p.zk if abs(x)<9e3]
        for G in polys(p.G):
            L=Polygon(g.loc(p,np.array(G.exterior.coords)),[g.loc(p,np.array(i.coords)) for i in G.interiors if Polygon(i).area>10]).buffer(0)
            for L in polys(L):
                c=p.ch; Gi=L.buffer(-c,join_style=2,mitre_limit=2.) if c>0 else L
                if Gi.is_empty or Gi.area<L.area*.10: c=min(c,.8); Gi=L.buffer(-c,join_style=2,mitre_limit=2.); 
                if Gi.is_empty: c=0; Gi=L
                x0,y0,x1,y1=L.bounds; yb=sorted({y0-1,y1+1,*[y for y in Ys if y0+.05<y<y1-.05]}); xb=sorted({x0-1,x1+1,*[x for x in Xs if x0+.05<x<x1-.05]}); T2=[];X2=[]; rgs=[]
                if c>0:
                    if p.soft: Gm=L.buffer(-c*.3,join_style=2,mitre_limit=2.); rgs=[(L.difference(Gm),(Gm,c*.3),.30,1.),(Gm.difference(Gi),(Gi,c*.7),0.,.30)]
                    else: rgs=[(L.difference(Gi),(Gi,c),0.,1.)]
                for a,b in zip(yb[:-1],yb[1:]):
                    for u,v in zip(xb[:-1],xb[1:]):
                        cell=sbox(u,a,v,b)
                        for q in polys(Gi.intersection(cell)): V,T=tri2(q); T2.append(V[T]); X2.append(g.W(p,V)[T])
                        for rg,Gn,f0,f1 in rgs:
                            for q in polys(rg.intersection(cell)):
                                V,T=tri2(q); d=np.array([min(1.,Gn[0].distance(Pt(*v))/Gn[1]) for v in V]); T2.append(V[T]); X2.append((g.W(p,V)-p.dp*(f0+(f1-f0)*d))[T])
                T2=np.concatenate(T2); X2=np.maximum(np.concatenate(X2),(p.x0+.05) if p.x0 is not None else .05); W2=g.wld(p,T2); P3=g.up(W2[...,0],W2[...,1],X2); n=np.cross(P3[:,1]-P3[:,0],P3[:,2]-P3[:,0]); ar=np.linalg.norm(n,axis=1); ok=ar>1e-3; P3,W2,n,X2=P3[ok],W2[ok],n[ok]/ar[ok,None],X2[ok]; fl=n[:,0]<0; P3[fl]=P3[fl][:,[0,2,1]]; W2[fl]=W2[fl][:,[0,2,1]]; X2[fl]=X2[fl][:,[0,2,1]]; n[fl]*=-1
                for sg_ in ((-1,1) if p.two else (None,)):
                    ch=Chart(); ch.p=p; ch.kind='side'; ch.sg=sg_; ch.P,ch.uv,ch.N=P3,np.stack([W2[...,0],W2[...,1]],-1)*S,n; ch.G=None; ch.x=X2; out.append(ch)
                for ring,ext in [(L.exterior,True)]+[(i,False) for i in L.interiors]:
                    R=np.array(ring.coords)[:-1]
                    if (area2(R)>0)!=ext: R=R[::-1]     # 도면은 y가 아래 → 이 방향이면 바깥 법선 = (dy,-dx)
                    seg=[]
                    # 각이 큰 곳에서 시작
                    e=np.roll(R,-1,0)-R; an=np.arctan2(e[:,1],e[:,0]); tn=np.abs((an-np.roll(an,1)+np.pi)%(2*np.pi)-np.pi); R=np.roll(R,-int(np.argmax(tn)),0)
                    for i in range(len(R)):
                        a,b=R[i],R[(i+1)%len(R)]; ts={0.,1.}
                        for y in Ys:
                            if (a[1]-y)*(b[1]-y)<-1e-6: ts.add((y-a[1])/(b[1]-a[1]))
                        for x in Xs:
                            if (a[0]-x)*(b[0]-x)<-1e-6: ts.add((x-a[0])/(b[0]-a[0]))
                        ts=sorted(ts); seg+=[(a+(b-a)*u,a+(b-a)*v) for u,v in zip(ts[:-1],ts[1:]) if v-u>1e-6]
                    cur=[];Le=0.; lim=480*kit0.PX/S
                    def flush():
                        nonlocal cur,Le
                        if not cur: return
                        for cc in range(1):
                            ch=Chart(); ch.p=p; ch.kind='wall'; ch.sg=None; Pp=[];UV=[];N=[]; A2=np.array([a for a,_,_,_ in cur]); B2=np.array([b for _,b,_,_ in cur]); l0=np.array([l for _,_,l,_ in cur]); l1=l0+np.array([l for *_,l in cur]); wa=np.maximum(g.W(p,A2)-(p.dp if c>0 else 0),.05); wb=np.maximum(g.W(p,B2)-(p.dp if c>0 else 0),.05); lo=(p.x0 if p.x0 is not None else None); Aw,Bw=g.wld(p,A2),g.wld(p,B2)
                            if lo is not None: wa=np.maximum(wa,lo+.05); wb=np.maximum(wb,lo+.05)
                            a0=np.full(len(wa),lo) if lo is not None else -wa; b0=np.full(len(wb),lo) if lo is not None else -wb
                            for k in range(len(A2)):
                                d=Bw[k]-Aw[k]; nn=np.array([d[1],-d[0]])/max(1e-9,np.hypot(*d)); n3=A(0,-nn[1],-nn[0])   # (X오른쪽,Y아래) → (z=-X, y=-Y)
                                q=[(Aw[k],a0[k],l0[k]),(Bw[k],b0[k],l1[k]),(Bw[k],wb[k],l1[k]),(Aw[k],wa[k],l0[k])]; P4=np.array([g.up(v[0],v[1],x) for v,x,_ in q]); U4=np.array([(l,x) for _,x,l in q])*S
                                for t in((0,1,2),(0,2,3)):
                                    t=list(t); m=np.cross(P4[t[1]]-P4[t[0]],P4[t[2]]-P4[t[0]])
                                    if np.linalg.norm(m)<1e-3: continue
                                    if m@n3<0: t=[t[0],t[2],t[1]]
                                    Pp.append(P4[t]); UV.append(U4[t]); N.append(n3)
                            if Pp: ch.P,ch.uv,ch.N=np.array(Pp),np.array(UV),np.array(N); ch.seg=(Aw,Bw,l0*S,l1*S); out.append(ch)
                        cur=[];Le=0.
                    for a,b in seg:
                        l=np.hypot(*(b-a))
                        if l<1e-4: continue
                        if Le+l>lim and cur: flush()
                        cur.append((a,b,Le,l)); Le+=l
                    flush()
    for ch in out:   # v228 부품만 키우기 (도트 크기는 그대로): p.sc = (가운데 X, 바닥 Y, 폭·높이 배율, 길이 배율)
        sc=getattr(ch.p,'sc',None)
        if sc is None: continue
        cx,cy,k,kz=sc; o=np.array([0,g.y(cy),g.z(cx)]); ch.P=o+(ch.P-o)*np.array([k,k,kz]); m_=(k+kz)/2; ch.uv=ch.uv*(np.array([kz,k]) if ch.kind=='side' else np.array([m_,k]))
        if ch.kind=='wall': Aw,Bw,l0,l1=ch.seg; ch.seg=(Aw,Bw,l0*m_,l1*m_)
    return out
def lum(L): return L@np.array([.3,.59,.11])
def finish2(g,out,mats,meta,rays=36,aod=45.,aomin=.62,sizes=None,q=True,flat=1.):
    PX=kit0.PX; S=g.S; r=max(.6,PX/S*.40*UP); ib=cv2.GaussianBlur(clean(g.ref),(0,0),r); ib2=cv2.GaussianBlur(g.alt,(0,0),r) if g.alt is not None else ib
    def samp(X,Y,I=None): return np.concatenate([cv2.remap(ib if I is None else I,np.float32(X[i:i+30000]*UP-.5).reshape(1,-1),np.float32(Y[i:i+30000]*UP-.5).reshape(1,-1),cv2.INTER_LINEAR,borderMode=cv2.BORDER_REPLICATE)[0][:,::-1] for i in range(0,len(X),30000)])
    CH=build(g)
    def sides_of(c): return [c.sg] if c.sg is not None else sd_(c.p)
    def sg_of(c): q=sides_of(c); return q[0] if len(q)==1 else g.main
    # 양쪽 다 놓인 세상 삼각형 (가려짐 검사용)
    F=[]
    for c in CH:
        p=c.p; sides=sides_of(c)
        if c.kind=='side' or p.x0 is not None:
            for sg in sides: F.append(c.P*A(sg,1,1)+A(p.cx*S,0,0))
        else: F.append(c.P+A(p.cx*S,0,0))
    # 예전 도구로 만든 조각
    of=[]
    for p in g.prims:
        Rm=p.M[:3,:3]
        for f in p.faces:
            w=f['v']@Rm.T+p.M[:3,3]; n=Rm@f['n']; t=np.asarray(f['t']); t3=w[t]; cr=np.cross(t3[:,1]-t3[:,0],t3[:,2]-t3[:,0]); ar=np.linalg.norm(cr,axis=1); t=t[ar>1e-5]
            if not len(t): continue
            t3=w[t]; s=np.einsum('ij,j->i',np.cross(t3[:,1]-t3[:,0],t3[:,2]-t3[:,0]),n); t=np.where((s<0)[:,None],t[:,[0,2,1]],t); of.append(dict(p=p,f=f,w=w,n=n,t=t)); 
            if not (p.glow and p.glow['kind']=='lens'): F.append(w[t])
    T=np.concatenate(F).astype(np.float32); sc=rtcs.EmbreeScene(); TriangleMesh(sc,T); rng=np.random.default_rng(4)
    k=np.arange(rays)+.5; ph=np.pi*(1+5**.5)*k; zz=np.sqrt(1-k/rays); rr=np.sqrt(k/rays); H=np.stack([rr*np.cos(ph),rr*np.sin(ph),zz],1)
    def ao(P,N):
        a=np.cross(N,np.where((np.abs(N[:,2:])<.9),A(0,0,1),A(1,0,0))); a/=np.linalg.norm(a,axis=1,keepdims=True); b=np.cross(N,a); D=(H[None,:,:1]*a[:,None]+H[None,:,1:2]*b[:,None]+H[None,:,2:]*N[:,None]).reshape(-1,3).astype(np.float32); o=np.repeat(P+N*.3,rays,0).astype(np.float32); r=sc.run(o,D,query='DISTANCE'); r=np.where(np.isfinite(r)&(r>=0),r,1e9); return (np.clip(r/aod,0,1)**.7).reshape(-1,rays).mean(1)
    def vis(P,d):
        o=(P+np.asarray(d)*.6).astype(np.float32); r=sc.run(o,np.repeat(A(*d)[None],len(P),0).astype(np.float32),query='DISTANCE'); return ~(np.isfinite(r)&(r>=0)&(r<1e8))
    # 텍셀 채우기
    boxes=[]
    for c in CH: lo=c.uv.reshape(-1,2).min(0); hi=c.uv.reshape(-1,2).max(0); c.lo=np.floor(lo/PX+1e-6)*PX; c.n=np.maximum(1,np.ceil((hi-c.lo)/PX-1e-6)).astype(int)
    lo_y=T[...,1].min(); hi_y=T[...,1].max()
    def paint(c):
        nu,nv=c.n; iu,iv=np.meshgrid(np.arange(-1,nu+1),np.arange(-1,nv+1)); u=c.lo[0]+(iu+.5)*PX; v=c.lo[1]+(iv+.5)*PX; sh=u.shape; p=c.p
        # 텍셀 → 삼각형 (가장 가까운): 삼각형을 그려 번호판을 만듦
        idx=np.full(sh,-1,np.int32); K=16
        for i,t in enumerate(c.uv): q_=np.round(((t-c.lo)/PX+1-.5)*K).astype(np.int32); cv2.fillConvexPoly(idx,q_,i,lineType=8,shift=4)
        ins=idx>=0; 
        if not ins.any(): ins[sh[0]//2,sh[1]//2]=True; idx[sh[0]//2,sh[1]//2]=0
        _,ix=ndi.distance_transform_edt(~ins,return_indices=True); idf=idx[ix[0],ix[1]]; iu2,iv2=ix[1],ix[0]; uu=u[iv2,iu2]; vv=v[iv2,iu2]; tr=c.uv[idf]; e0=tr[...,1,:]-tr[...,0,:]; e1=tr[...,2,:]-tr[...,0,:]; d=np.stack([uu,vv],-1)-tr[...,0,:]; de=e0[...,0]*e1[...,1]-e0[...,1]*e1[...,0]; de=np.where(abs(de)<1e-9,1e-9,de); a=np.clip((d[...,0]*e1[...,1]-d[...,1]*e1[...,0])/de,-1e3,1e3); b=np.clip((e0[...,0]*d[...,1]-e0[...,1]*d[...,0])/de,-1e3,1e3); Pt3=c.P[idf]; P=(Pt3[...,0,:]*(1-a-b)[...,None]+Pt3[...,1,:]*a[...,None]+Pt3[...,2,:]*b[...,None]).reshape(-1,3); N=c.N[idf].reshape(-1,3)
        X=g.X0-P[:,2]/S; Y=g.Y0-P[:,1]/S; cxm=p.cx*S; sc=getattr(p,'sc',None); kk_=1. if sc is None else sc[2]
        if sc is not None: X=sc[0]+(X-sc[0])/sc[3]; Y=sc[1]+(Y-sc[1])/kk_
        M=len(P); col=np.zeros((M,3)); ok=np.zeros(M,bool)
        if p.mat is not None:
            m=mats[p.mat]; q_=np.floor(P/PX+.5).astype(int); f=1+(h3(q_[:,0]//5,q_[:,1]//4,q_[:,2]//9,1)-.5)*m.noise; col=m.c[None]*f[:,None]; ok[:]=True
        elif c.kind=='side':
            sv=sg_of(c); Pl=P*A(sv,1,1)+A(cxm,0,0); ok=vis(Pl,(sv,0,0)); col=samp(X,Y,ib2 if (sv!=g.main and (p.two or len(sides_of(c))==1)) else None).astype(float)
            # 부품 가장자리에 걸린 도면의 검은 이음줄 → 안쪽 색으로 (모서리가 얼룩지지 않게)
            de=cv2.distanceTransform(np.pad(ins,1).astype(np.uint8),cv2.DIST_L2,3)[1:-1,1:-1]; inr=(de>=2.2)|((de>=.9)&(de>=cv2.dilate(de.astype(np.float32),np.ones((3,3),np.uint8))-1e-3)&(de<2.2))
            if inr.any(): _,jx=ndi.distance_transform_edt(~inr,return_indices=True); c2=col.reshape(*sh,3); ci=c2[jx[0],jx[1]].reshape(-1,3); le,li=lum(col),lum(ci); m=(~inr.ravel())&(le<li*.80); col[m]=ci[m]*.80+col[m]*.20; m=(de.ravel()<1.7)&(~inr.ravel())&(le<li*.95); col[m]=ci[m]*.97
            if p.fill is not None: col[~ok]=p.fill; ok[:]=True
        else:
            Aw,Bw,l0,l1=c.seg; uf=uu.ravel(); kk=np.clip(np.searchsorted(l0,uf,side='right')-1,0,len(l0)-1); n2=np.stack([-N[:,2],-N[:,1]],1)   # 도면에서 바깥쪽
            base=None
            for dd in(3.2,4.4): s_=samp(X-n2[:,0]*dd,Y-n2[:,1]*dd).astype(float); base=s_ if base is None else (base+s_)*.5
            if p.wall is not None: base=np.repeat(A(*p.wall)[None],M,0)
            ny=N[:,1]; col=base*(1+.10*np.clip(ny,0,1)-.22*np.clip(-ny,0,1))[:,None]*.94; ok[:]=True; Pw=P+A(cxm,0,0)
            if g.top is not None and p.top:
                m=ny>.62; 
                if m.any(): 
                    v_=vis(Pw,(0,1,0))&m; yt=g.top-Pw[:,0]/S/kk_; t_=samp(X,yt).astype(float); col[v_]=t_[v_]
            for (vw,dz) in((g.front,1),(g.rear,-1)):
                if vw is None: continue
                xc,yc,ks,*k2=vw; ky=k2[0] if k2 else ks; m=(N[:,2]*dz)>.8
                if m.any(): v_=vis(Pw,(0,0,dz))&m; xf=xc-dz*Pw[:,0]/S/kk_*ks; yf=yc+(Y-g.Y0)*ky; t_=samp(xf,yf).astype(float); col[v_]=t_[v_]
        if not ok.all():   # 가려진 곳 = 둘레에서 번져 온 색
            if ok.any(): o2=ok.reshape(sh)&ins if (ok.reshape(sh)&ins).any() else ok.reshape(sh); _,jx=ndi.distance_transform_edt(~o2,return_indices=True); c2=col.reshape(*sh,3); f=c2[jx[0],jx[1]]; fb=cv2.GaussianBlur(np.float32(f),(0,0),6).astype(float); col=np.where(ok[:,None],col,fb.reshape(-1,3)*.86)
            else: col=col*.8
        emi=np.zeros((M,3))
        for kd,x0,y0,x1,y1,*cc in g.emi:
            if kd=='s' and c.kind=='side': m=(X>=x0)&(X<=x1)&(Y>=y0)&(Y<=y1)
            elif kd=='t' and c.kind=='wall': yt=g.top-(P[:,0]+cxm)/S; m=(N[:,1]>.6)&(X>=x0)&(X<=x1)&(yt>=y0)&(yt<=y1)
            else: continue
            cy=bool(cc) and cc[0]=='c'; hot=m&ok&((col[:,1]>150)&(col[:,1]-col[:,0]>45) if cy else (col[:,0]>150)&(col[:,0]-col[:,2]>60)); emi[hot]=np.clip(col[hot]*(A(.8,1.,.95) if cy else A(1.,.78,.76)),0,255)
        l=lum(col)[:,None]; col=l+(col-l)*g.sat
        a_=np.concatenate([ao(P[i:i+4000]*(A(sg_of(c),1,1) if c.kind=='side' else 1)+A(cxm,0,0),N[i:i+4000]*(A(sg_of(c),1,1) if c.kind=='side' else 1)) for i in range(0,M,4000)]); a2=np.float32(a_.reshape(sh)); md=cv2.medianBlur(a2,3) if min(sh)>=3 else a2; a_=np.where(a2<md-.10,md,a2).ravel(); a_=aomin+(1-aomin)*np.clip(a_*1.15,0,1); col=col*a_[:,None]*g.gain*p.dim
        sm=h3(np.floor(P[:,0]/PX).astype(int),np.floor(P[:,1]/PX).astype(int),np.floor(P[:,2]/PX).astype(int),2); col=col*(1+(sm-.5)*.035)[:,None]
        qv=np.max(col,1)/255; lv=.024; qq=np.maximum(np.round(qv/lv),1)*lv; col=np.where(emi.sum(1)[:,None]>0,col,col*(qq/np.maximum(qv,1e-4))[:,None]); return np.clip(col,0,255).reshape(*sh,3),emi.reshape(*sh,3)
    # 예전 도구 조각의 그림판
    och={}
    for q in of:
        p,f=q['p'],q['f']
        if p.glow: continue
        v=f['v']; n=f['n']; r=np.round(q['w'],2)+0.; k0=tuple(sorted(map(tuple,r))); r2=r*A(-1,1,1)+0.; k1=tuple(sorted(map(tuple,r2))); key=(p.mat,min(k0,k1),tuple(np.round(np.abs(q['n'][:1]),2)),tuple(np.round(q['n'][1:],2)+0.)); q['key']=key
        if key in och: continue
        ua=nz(A(0,0,1)-n*n[2]) if abs(n[2])<.9 else nz(A(1,0,0)-n*n[0]); va=np.cross(n,ua); va=va*(1 if (va[1]>1e-6 or (abs(va[1])<=1e-6 and va[0]>0)) else -1); uv=np.stack([v@ua,v@va],1); lo=np.floor(uv.min(0)/PX+1e-6)*PX; nn=np.maximum(1,np.ceil((uv.max(0)-lo)/PX-1e-6)).astype(int); och[key]=dict(F=q,ua=ua,va=va,lo=lo,n=nn,uv=uv,o=(n@v[0]))
    OC=list(och.values())
    import rectpack
    AL=[('c',c,int(c.n[0])+2,int(c.n[1])+2) for c in CH]+[('o',c,int(c['n'][0])+2,int(c['n'][1])+2) for c in OC]
    for WW,HH in sizes or [(512,256),(512,512),(1024,512),(1024,1024)]:
        pk=rectpack.newPacker(rotation=False,sort_algo=rectpack.SORT_LSIDE,pack_algo=rectpack.MaxRectsBssf); [pk.add_rect(a[2],a[3],i) for i,a in enumerate(AL)]; pk.add_bin(WW,HH); pk.pack(); got=pk.rect_list()
        if len(got)==len(AL): break
    else: raise SystemExit(f'{g.name}: 안 들어감 {len(got)}/{len(AL)}')
    img=np.zeros((HH,WW,3)); emi=np.zeros((HH,WW,3)); used=0
    for _,x,y,w,h,i in got:
        kd,c,_,_=AL[i]; used+=w*h
        if kd=='c': c.at=(x+1,y+1); a,b=paint(c); img[y:y+h,x:x+w]=a; emi[y:y+h,x:x+w]=b; continue
        q=c['F']; p,f=q['p'],q['f']; c['at']=(x+1,y+1); nu,nv=c['n']; iu,iv=np.meshgrid(np.arange(-1,nu+1),np.arange(-1,nv+1)); u=(c['lo'][0]+(iu+.5)*PX).ravel(); v=(c['lo'][1]+(iv+.5)*PX).ravel(); ins,bd,qu,qv=kit0._near(c['uv'],f['rings'],u,v); P=np.outer(qu,c['ua'])+np.outer(qv,c['va'])+f['n']*c['o']; m=mats[p.mat]; col,e=shade(m,p,P,f['n'],f.get('bev',False),bd); WP=P@p.M[:3,:3].T+p.M[:3,3]; a=ao(WP,np.repeat(q['n'][None],len(WP),0)); a=aomin+(1-aomin)*np.clip(a*1.15,0,1); L=col*a[:,None]
        if not f.get('bev') and min(nu,nv)>=4: L=L*np.where(bd<PX*.8,1.07,1.)[:,None]
        qv_=np.max(L,1)/255; lv=.024; qq=np.maximum(np.round(qv_/lv),1)*lv; L=np.where(e.sum(1)[:,None]>0,col,L*(qq/np.maximum(qv_,1e-4))[:,None]); img[y:y+h,x:x+w]=np.clip(L,0,255).reshape(h,w,3); emi[y:y+h,x:x+w]=e.reshape(h,w,3)
    # 빈자리는 가까운 색으로 (멀리서 축소될 때 검은 틈이 안 번지게)
    fil=np.zeros((HH,WW),bool)
    for _,x,y,w,h,i in got: fil[y:y+h,x:x+w]=True
    _,jx=ndi.distance_transform_edt(~fil,return_indices=True); img=img[jx[0],jx[1]]
    # 내보내기
    ml=[dict(name=f'{g.name}_atlas',kind='atlas',col=[1,1,1],emi=0,tex=g.name+'_atlas')]; mi={}; parts={}; tris=0
    def put(part,m,V,N,U,T_):
        nonlocal tris
        s=parts.setdefault(part,{}).setdefault(m,dict(v=[],n=[],uv=[],t=[],c=0)); s['v'].append(V/1000); s['n'].append(N); s['uv'].append(U); s['t'].append(T_+s['c']); s['c']+=len(V); tris+=len(T_)
    for c in CH:
        p=c.p; x,y=c.at; uv=c.uv; U=np.stack([(x+(uv[...,0]-c.lo[0])/PX)/WW,1-(y+(uv[...,1]-c.lo[1])/PX)/HH],-1); sides=sides_of(c)
        for sg in (sides if (c.kind=='side' or p.x0 is not None) else [1]):
            V=c.P*A(sg,1,1)+A(p.cx*S,0,0); N=np.repeat((c.N*A(sg,1,1))[:,None],3,1); U_=U
            if sg<0: V,N,U_=V[:,[0,2,1]],N[:,[0,2,1]],U[:,[0,2,1]]
            # 같은 점 합치기
            K=np.concatenate([V.reshape(-1,3).round(3),N.reshape(-1,3).round(3),U_.reshape(-1,2).round(5)],1); _,i0,inv=np.unique(K,axis=0,return_index=True,return_inverse=True); put(p.part,0,V.reshape(-1,3)[i0],N.reshape(-1,3)[i0],U_.reshape(-1,2)[i0],inv.reshape(-1,3))
    for q in of:
        p,f=q['p'],q['f']
        if p.glow:
            kk=json.dumps(p.glow)
            if kk not in mi: mi[kk]=len(ml); ml.append(dict(name=f"{g.name}_{p.glow['kind']}{len(ml)}",kind=p.glow['kind'],col=p.glow['col'],emi=p.glow.get('emi',0)))
            n=f['n']; ua=nz(A(0,0,1)-n*n[2]) if abs(n[2])<.9 else A(1,0,0); va=np.cross(n,ua); put(p.part,mi[kk],q['w'],np.repeat(q['n'][None],len(q['w']),0),np.stack([f['v']@ua,f['v']@va],1)/1000,q['t']); continue
        c=och[q['key']]; cp=c['F']
        if cp is q: uv=c['uv']
        else: a_=np.round(q['w'],2); b_=np.round(cp['w'],2); D0=np.linalg.norm(a_[:,None]-b_[None],axis=2); D1=np.linalg.norm((a_*A(-1,1,1))[:,None]-b_[None],axis=2); D=D0 if D0.min(1).max()<=D1.min(1).max() else D1; uv=c['uv'][D.argmin(1)]
        x,y=c['at']; put(p.part,0,q['w'],np.repeat(q['n'][None],len(q['w']),0),np.stack([(x+(uv[:,0]-c['lo'][0])/PX)/WW,1-(y+(uv[:,1]-c['lo'][1])/PX)/HH],1),q['t'])
    piv={a:np.array(b,float)/1000 for a,b in (meta.pop('pivots',None) or {}).items()}
    def pack(d,name=None,role=None,org=None):
        V=[];N=[];U=[];S_=[];b=0
        for m,s in sorted(d.items()): v=np.concatenate(s['v']); V.append(v-(org if org is not None else 0)); N.append(np.concatenate(s['n'])); U.append(np.concatenate(s['uv'])); S_.append(dict(m=m,t=(np.concatenate(s['t'])+b).ravel().tolist())); b+=len(v)
        r=dict(v=[round(float(x),5) for x in np.concatenate(V).ravel()],n=[round(float(x),3) for x in np.concatenate(N).ravel()],uv=[round(float(x),5) for x in np.concatenate(U).ravel()],subs=S_)
        if name: r.update(name=name,role=role)
        return r
    mk={a:([round(float(x)/1000,5) for x in b] if a in('muzzle','grip','mp','ej','hl','hold','spp','sight','pop') else b) for a,b in meta.items() if b is not None}
    j=dict(scale=1.0,**mk); j['mats']=ml; j['body']=pack(parts.pop('body'))
    if 'mag' in parts: j['mag']=pack(parts.pop('mag'))
    j['parts']=[pack(d,nm.split(':')[1],nm.split(':')[0],None) for nm,d in parts.items()]
    os.makedirs(out+'/json',exist_ok=True); os.makedirs(out+'/tex',exist_ok=True); json.dump(j,open(f'{out}/json/{g.name}.json','w'),separators=(',',':'),ensure_ascii=False); cv2.imwrite(f'{out}/tex/{g.name}_atlas.png',np.clip(img,0,255).astype(np.uint8)[...,::-1]); e=f'{out}/tex/{g.name}_atlas_emi.png'
    if emi.any(): cv2.imwrite(e,np.clip(emi,0,255).astype(np.uint8)[...,::-1])
    elif os.path.exists(e): os.remove(e)
    print(f'{g.name}: 삼각형 {tris} · 그림 {WW}×{HH} ({used/WW/HH*100:.0f}%) · 판 {len(AL)}'); return j
