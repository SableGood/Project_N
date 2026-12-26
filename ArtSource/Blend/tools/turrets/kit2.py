"""요격 모듈 새 모델 도구 v2 — 진지한 근미래: 경사 장갑 + 회색 포신. 면마다 5cm 도트 장갑판을 구움"""
import numpy as np, zlib
class lib: _t={}   # 구운 그림 (이름 → RGBA)
PX=.05
RGB=lambda r,g,b:np.array([r,g,b])/255.
ARM={'A':RGB(203,199,190),'B':RGB(156,154,148),'C':RGB(102,105,106),'D':RGB(74,77,79)}     # 장갑: 밝은 뼈색 · 중간 · 어두운 · 건메탈 판
PNT={'s':RGB(122,125,126),'g':RGB(88,92,94),'k':RGB(60,64,67),'d':RGB(20,22,26),'w':RGB(190,186,172),'t':RGB(112,78,50),'o':RGB(205,92,24),'e':RGB(34,46,60),'q':RGB(176,104,34)}
GLW={'a':RGB(255,150,48),'c':RGB(110,230,250),'r':RGB(255,70,40)}
def rx(d): a=np.radians(d); return np.array([[1,0,0],[0,np.cos(a),-np.sin(a)],[0,np.sin(a),np.cos(a)]])
def ry(d): a=np.radians(d); return np.array([[np.cos(a),0,np.sin(a)],[0,1,0],[-np.sin(a),0,np.cos(a)]])
def rz(d): a=np.radians(d); return np.array([[np.cos(a),-np.sin(a),0],[np.sin(a),np.cos(a),0],[0,0,1]])
class Part(list):   # (점들 Nx3, 재질, 바깥쪽 법선)
    def poly(s,p,m,out):
        p=np.asarray(p,float); q=[p[0]]
        for a in p[1:]:
            if np.linalg.norm(a-q[-1])>1e-6: q.append(a)
        if np.linalg.norm(q[0]-q[-1])<1e-6: q.pop()
        if len(q)<3: return s
        q=np.array(q); n=np.zeros(3)
        for i in range(len(q)): n+=np.cross(q[i],q[(i+1)%len(q)])
        if np.linalg.norm(n)<1e-9: return s
        if n@np.asarray(out,float)<0: q=q[::-1]; n=-n
        s.append((q,m,n/np.linalg.norm(n))); return s
    def add(s,o,M=None,t=(0,0,0)):
        M=np.eye(3) if M is None else np.asarray(M,float)
        for q,m,n in o: s.append((q@M.T+np.asarray(t,float),m,n@M.T))
        return s
def mir(p):
    o=Part(); f=np.array([-1,1,1.])
    for q,m,n in p: q=q*f; o.append((q[[1,0,3,2]] if m[0]=='#' else q[::-1],m,n*f))
    return o
def both(g,p): g.add(p); g.add(mir(p)); return g
def loft(loops,ms,top=None,bot=None):   # 단면을 이어 붙인 볼록 몸통
    p=Part(); L=[np.asarray(l,float) for l in loops]; C=np.mean([l.mean(0) for l in L],0)
    for i in range(len(L)-1):
        a,b=L[i],L[i+1]; n=len(a); ax=b.mean(0)-a.mean(0); c0=(a.mean(0)+b.mean(0))/2
        for k in range(n):
            q=[a[k],a[(k+1)%n],b[(k+1)%n],b[k]]; mid=np.mean(q,0); m=ms[i]; m=m(k) if callable(m) else m
            p.poly(q,m,mid-c0)
    if top: p.poly(L[-1],top,L[-1].mean(0)-L[-2].mean(0))
    if bot: p.poly(L[0],bot,L[0].mean(0)-L[1].mean(0))
    return p
def octa(y,hw,zf,zb,cf=.2,cb=.2): return [(-hw,y,zb+cb),(-hw,y,zf-cf),(-hw+cf,y,zf),(hw-cf,y,zf),(hw,y,zf-cf),(hw,y,zb+cb),(hw-cb,y,zb),(-hw+cb,y,zb)]
def box(c,s,m,top=None,taper=(1,1),shift=0,front=None):
    c=np.asarray(c,float); x,y,z=np.asarray(s,float)/2; lo=np.array([(-x,-y,-z),(x,-y,-z),(x,-y,z),(-x,-y,z)]); hi=np.array([(-x*taper[0],y,-z*taper[1]+shift),(x*taper[0],y,-z*taper[1]+shift),(x*taper[0],y,z*taper[1]+shift),(-x*taper[0],y,z*taper[1]+shift)])
    mm=[m,m,front or m,m]; return loft([lo+c,hi+c],[lambda k:mm[k]],top or m,m)
AX={'y':np.eye(3),'z':np.array([[1,0,0],[0,0,-1],[0,1,0]],float),'x':np.array([[0,1,0],[-1,0,0],[0,0,1]],float)}
def circ(r,h,n,M,c): a=(np.arange(n)+.5)/n*2*np.pi; k=1/np.cos(np.pi/n); return np.stack([np.cos(a)*r*k,np.full(n,h),np.sin(a)*r*k],1)@M.T+np.asarray(c,float)
def cyl(c,r,L,m,axis='z',n=8,r2=None,cap=None): M=AX[axis]; s=1 if axis!='z' else 1; return loft([circ(r,-L/2,n,M,c),circ(r if r2 is None else r2,L/2,n,M,c)],[m],cap or m,cap or m)
FW=(AX['z']@np.array([0,1,0]))[2]   # 축 방향 부호
def tube(c,r,L,m,n=8,w=.03,r2=None,inn='d',axis='z'):   # 앞(+z)이 뚫린 관 · 뒤끝 c
    c=np.asarray(c,float); M=AX[axis]; r2=r if r2 is None else r2; f=lambda R,z:circ(R,z*FW if axis=='z' else z,n,M,c)
    p=loft([f(r,0),f(r2,L)],[m],None,m); a,b=f(r2,L),f(max(r2-w,.012),L); d=f(max(r2-w,.012),L-min(.12,L*.4)); ax=np.array([0,0,1.]) if axis=='z' else M@np.array([0,1,0.])
    for i in range(n): j=(i+1)%n; p.poly([a[i],a[j],b[j],b[i]],m,ax); p.poly([b[i],b[j],d[j],d[i]],inn,c+0-(b[i]+b[j])/2+ax*((b[i]-c)@ax))
    p.poly(d,inn,ax); return p
def barrel(p,c,r,L,sl=.4,srr=1.7,ribs=3,brake='slot',m='k'):   # 완충 덮개 · 몸통 · 띠 · 제퇴기
    c=np.asarray(c,float); p.add(tube(c,r,L,m,w=r*.42))
    if sl: p.add(cyl(c+[0,0,sl/2],r*srr,sl,'g')); p.add(cyl(c+[0,0,sl+.02],r*(srr+.18),.05,'k'))
    for i in range(ribs): p.add(cyl(c+[0,0,sl+.12+(L-sl-.34)*(i+.5)/ribs],r*1.22,.06,'g'))
    if brake=='slot':
        for z in(.22,.12): p.add(box(c+[0,0,L-z],(r*3.2,r*2.3,.06),'k'))
        p.add(tube(c+[0,0,L-.07],r*1.35,.08,'k',w=r*.6))
    elif brake=='ring': p.add(tube(c+[0,0,L-.14],r*1.45,.15,'g',w=r*.6))
    return p
# ── 도장 (데칼 = 얇은 판) ──
def dec(p,c,n,w,h,kind,up=(0,1,0)):
    n=np.asarray(n,float); n/=np.linalg.norm(n); u=np.asarray(up,float); u=u-n*(u@n); u/=np.linalg.norm(u); r=np.cross(n,u); c=np.asarray(c,float)+n*.006
    p.append((np.array([c-r*w/2-u*h/2,c+r*w/2-u*h/2,c+r*w/2+u*h/2,c-r*w/2+u*h/2]),'#'+kind,n)); return p
F35={'0':'757','1':'262','2':0,'3':0}
DIG={'0':("111","101","101","101","111"),'1':("010","110","010","010","111"),'2':("111","001","111","100","111"),'3':("111","001","111","001","111"),'4':("101","101","111","001","001"),'5':("111","100","111","001","111"),'6':("111","100","111","101","111"),'7':("111","001","010","010","010"),'8':("111","101","111","101","111"),'9':("111","101","111","001","111"),'-':("000","000","111","000","000")}
def paint(kind,W,H,rs):
    a=np.zeros((H,W,4)); base=ARM['A']
    def f(c,x0=0,y0=0,x1=None,y1=None): a[y0:y1,x0:x1,:3]=c; a[y0:y1,x0:x1,3]=1
    if kind=='louver':
        f(ARM['C']*.75)
        for y in range(1,H-1): f(ARM['C']*(1.25 if y%2 else .38),1,y,W-1,y+1)
    elif kind=='fin':
        f(ARM['C']*.6)
        for x in range(0,W): f(ARM['C']*(1.3 if x%2 else .42),x,0,x+1,H)
    elif kind=='hatch':
        f(ARM['A']*.55); f(ARM['A']*.93,1,1,W-1,H-1); f(ARM['A']*1.06,1,1,W-1,2); f(ARM['C']*.6,W//2-1,H//2,W//2+1,H//2+1)
    elif kind=='hatchB': f(ARM['B']*.5); f(ARM['B']*.88,1,1,W-1,H-1); f(ARM['B']*1.08,1,1,W-1,2)
    elif kind=='hazard':
        for y in range(H):
            for x in range(W): a[y,x,:3]=RGB(196,120,38) if (x+y)//2%2 else RGB(38,38,40)
        a[...,3]=1
    elif kind=='glass': f(PNT['d']); f(PNT['e'],1,1,W-1,H-1); f(PNT['e']*2.4,1,1,min(W-1,2+W//4),2)
    elif kind=='amber': f(PNT['d']); f(PNT['q'],1,1,W-1,H-1); f(PNT['q']*1.45,1,1,min(W-1,2+W//4),2)
    elif kind=='grid':
        f(RGB(64,72,70)); 
        for x in range(0,W,2): f(RGB(46,52,52),x,0,x+1,H)
        for y in range(0,H,3): f(RGB(40,46,46),0,y,W,y+1)
    elif kind=='mesh':
        f(PNT['d']*1.2)
        for y in range(H):
            for x in range(W):
                if (x+y)%3==0 or (x-y)%3==0: a[y,x,:3]=PNT['s']*.9
    elif kind=='slit': f(PNT['d'])
    elif kind=='tick': f(PNT['o'])
    elif kind.startswith('n'):   # 번호
        x=0
        for ch in kind[1:]:
            for y,r in enumerate(DIG[ch]):
                for k,b in enumerate(r):
                    if b=='1' and y<H and x+k<W: a[y,x+k]=[*(ARM['A']*.42),1]
            x+=4
    return a
def armor(c,mask,D,rs,W,H):   # 장갑판: 위 모서리 밝게 · 아래·옆 이음새 · 넓으면 판 나눔 · 때
    a=np.zeros((H,W,3)); a[:]=c; big=min(W,H)>=5
    yy,xx=np.mgrid[0:H,0:W]
    if W>=18: k=int(W*(.36+.28*rs.random())); a[:,k]=c*.5; a[:,min(W-1,k+1)]=np.minimum(1,c*1.07)
    if H>=14: k=int(H*(.45+.15*rs.random())); a[k,:]=c*.54
    n=rs.random((H,W)); a[n>.985]*=.86; a[n<.008]=np.minimum(1,c*1.07)
    if H>=9 and W>=6:
        g=(yy>=H-3)&((xx+yy)%2==0); a[g]*=.92
    for (dist,ny) in D:   # 변마다 (도트 거리 · 변 바깥쪽의 위 성분)
        w=dist<1.0
        if ny>.5: a[w]=np.minimum(1,c*1.12)
        elif ny<-.5: a[w]=c*.46
        elif big: a[w]=c*.58
    if W>=9 and H>=7 and big:
        for x,y in((2,2),(W-3,2),(2,H-3),(W-3,H-3)): a[y,x]=c*.58
    return a
class T:
    def __init__(s,piv=(0,.78,.3)): s.base=Part(); s.yaw=Part(); s.gun=Part(); s.spin=[]; s.muz=[]; s.piv=np.array(piv,float)
CT=[0]
def flat(t,yaw=0,pitch=0,spin=0):
    """→ [(점, 재질, 법선, 고정 점(그림 자리))]"""
    Y=ry(yaw); X=rx(-pitch); o=[]
    for q,m,n in t.base: o.append((q,m,n,q,n))
    for q,m,n in t.yaw: o.append((q@Y.T,m,n@Y.T,q,n))
    for q,m,n in t.gun: o.append(((q@X.T+t.piv)@Y.T,m,n@X.T@Y.T,q,n))
    for p,pv in t.spin:
        for q,m,n in p: o.append((((q@rz(spin).T+pv)@X.T+t.piv)@Y.T,m,n@rz(spin).T@X.T@Y.T,q,n))
    return o
def bake(t,name):
    """재질마다 그림을 구워 한 장(아틀라스)에 담음 → {면 번호: (x,y,w,h,기준점,u,v)}"""
    F=flat(t); im=[]; info={}
    for i,(q,m,n,q0,n0) in enumerate(F):
        if not(m in ARM or m[0]=='#'): continue
        up=np.array([0,1,0.]) if abs(n0[1])<.92 else np.array([0,0,1.]); v=up-n0*(up@n0); v/=np.linalg.norm(v); u=np.cross(n0,v); U=q0@u; V=q0@v
        if m[0]=='#': v=q0[-1]-q0[0]; v/=np.linalg.norm(v); u=q0[1]-q0[0]; u/=np.linalg.norm(u); U=q0@u; V=q0@v
        W=max(1,int(np.ceil((U.max()-U.min())/PX-.05))); H=max(1,int(np.ceil((V.max()-V.min())/PX-.05))); rs=np.random.default_rng(zlib.crc32(np.round(q0,2).tobytes()))
        if m[0]=='#': a=paint(m[1:],W,H,rs); a=np.dstack([a[...,:3],np.where(a[...,3:]>0,1,0)])
        else:
            uu,vv=np.meshgrid(U.min()+(np.arange(W)+.5)*PX,V.max()-(np.arange(H)+.5)*PX); D=[]; k=len(q0); C=np.array([U.mean(),V.mean()])
            for e in range(k):
                p0=np.array([U[e],V[e]]);p1=np.array([U[(e+1)%k],V[(e+1)%k]]); d=p1-p0; L=np.linalg.norm(d)
                if L<.02: continue
                nn=np.array([d[1],-d[0]])/L
                if nn@(C-p0)>0: nn=-nn
                D.append((((p0[0]-uu)*nn[0]+(p0[1]-vv)*nn[1])/PX,nn[1]))
            a=np.dstack([armor(ARM[m],None,D,rs,W,H),np.ones((H,W))])
        info[i]=[len(im),W,H,U.min(),V.max(),u,v]; im.append(a)
    # 담기
    SZ=256; order=sorted(range(len(im)),key=lambda k:-im[k].shape[0]); at={}; x=y=rh=0
    for k in order:
        h,w=im[k].shape[:2]
        if x+w+1>SZ: x=0;y+=rh+1;rh=0
        at[k]=(x,y); x+=w+1; rh=max(rh,h)
    A=np.zeros((y+rh+1,SZ,4))
    for k,(x,y) in at.items(): h,w=im[k].shape[:2]; A[y:y+h,x:x+w]=im[k]
    lib._t[name]=np.ascontiguousarray((np.clip(A,0,1)*255).astype(np.uint8)); return F,info,at,A.shape[0]
