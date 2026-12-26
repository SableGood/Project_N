"""모함 MS01: 안을 걸어 다닐 때 필요한 부품 'Deck' (승강기 문 넷 · 계단 끝 발판 · 캐터펄트 옆 디딤판). 이미 있으면 새로 만든 것으로 바꾼다
   python3 msdeck.py MS01.json   (순서: export_vessel.py → msrail.py → msdeck.py → walkmap.py)"""
import json,sys,numpy as np
S=46.875/1024          # 모함 판재 1도트 (m)
def build(j):
    mi={m['name']:i for i,m in enumerate(j['mats'])}; B={}
    def poly(mat,pts,nrm,uv):
        pts=np.array(pts,float); nrm=np.array(nrm,float); c=np.cross(pts[1]-pts[0],pts[2]-pts[0])
        idx=list(range(len(pts))); 
        if (c@nrm>0)!=SIGN: idx=idx[::-1]
        b=B.setdefault('Mat_MS_'+mat,[])
        for k in range(1,len(idx)-1):
            for q in(idx[0],idx[k],idx[k+1]): b.append([*pts[q],*nrm,*uv[q]])
    def box(mat,lo,hi,M=None,uvo=None,skip=''):
        lo=np.array(lo,float);hi=np.array(hi,float); M=M or (lambda p:np.array(p)); o0=np.array(M([0,0,0]),float)
        for ax in range(3):
            for sg,nm in((-1,'-'),(1,'+')):
                f=nm+'xyz'[ax]
                if f in skip: continue
                m=mat.get(f,mat['']) if isinstance(mat,dict) else mat
                a,b=[k for k in range(3) if k!=ax]
                if ax==0: a,b=2,1
                P=[];U=[]
                for s,t in((0,0),(1,0),(1,1),(0,1)):
                    p=np.zeros(3); p[ax]=hi[ax] if sg>0 else lo[ax]; p[a]=[lo,hi][s][a]; p[b]=[lo,hi][t][b]
                    u=(p[a]-lo[a],p[b]-lo[b]); 
                    if uvo and f in uvo: x0,y0,x1,y1=uvo[f]; u=((x0+(x1-x0)*s),(y0+(y1-y0)*t))     # 그림의 한 자리 (m)
                    P.append(M(p));U.append(u)
                n=np.zeros(3); n[ax]=sg; poly(m,P,np.array(M(n),float)-o0,U)
    def door(x,y,z,face):
        """승강기 문: (x, 바닥 y, 벽 z) · face +1 = +z 쪽을 봄"""
        M=lambda p:np.array([x+p[0]*face,y+p[1],z+p[2]*face])
        W,H,D=1.18,2.55,.34
        box('int_trim',(-W-.34,0,0),(-W,H+.34,D),M); box('int_trim',(W,0,0),(W+.34,H+.34,D),M); box('int_trim',(-W,H,0),(W,H+.34,D),M)
        px=S
        for s in(-1,1):       # 문짝: 어두운 판 + 가운데 경고 줄
            a,b=(-W,-.16) if s<0 else (.16,W)
            box('int_console',(a,.38,0),(b,H,.16),M,{'+z':((33 if s>0 else 1)*px,1*px,(63 if s>0 else 31)*px,41*px)},skip='-z')
            c,d=(-.16,-.01) if s<0 else (.01,.16)
            box('hazard',(c,.38,0),(d,H,.19),M,skip='-z')
        box('hazard',(-W,.04,0),(W,.38,.2),M,skip='-z')
        box('thruster_blue',(-.62,H+.13,D),(.62,H+.21,D+.03),M,skip='-z')   # 켜진 등
        box('int_trim',(-W-.34,0,D),(W+.34,.03,D+.95),M); box('int_grate',(-W,.03,D+.1),(W,.04,D+.85),M)
        # 오른쪽 안내 화면
        box({'':'int_trim','+z':'screen'},(W+.5,1.15,0),(W+1.0,1.65,.12),M,{'+z':(.51,.01,.99,.25)},skip='-z')
    j['_']=0
    door(0,-8.9,-40.42,-1); door(0,7.83,-67.83,1); door(7.0,-19.06,30.42,1); door(9.0,-22.91,-40.42,-1)
    # 계단 B 끝과 조병창 바닥 사이 세모 틈
    Y=-8.9; T=[(-17.67,-63.4),(-15.92,-64.87),(-14.69,-63.4)]
    poly('int_grate',[(a,Y,b) for a,b in T],(0,1,0),[(a,b) for a,b in T]); poly('int_trim',[(a,Y-.12,b) for a,b in T],(0,-1,0),[(a,b) for a,b in T])
    for (a,b),(c,d) in((T[0],T[1]),(T[1],T[2])):
        n=np.array([d-b,0,-(c-a)],float); n/=np.linalg.norm(n); 
        if n[2]>0: n=-n
        L=np.hypot(c-a,d-b); poly('int_trim',[(a,Y-.12,b),(c,Y-.12,d),(c,Y,d),(a,Y,b)],n,[(0,0),(L,0),(L,.12),(0,.12)])
    # 캐터펄트 레일 옆벽을 넘는 디딤판
    F=-19.09; top=-18.11
    for s in(-1,1):
        for x0,x1,h in((5.68,6.18,.66),(6.18,6.68,.33),(3.8,4.32,.66),(3.3,3.8,.33)):
            a,b=sorted((s*x0,s*x1)); box({'':'int_trim','+y':'int_grate'},(a,F,76),(b,F+h,78),None,skip='-y')
    del j['_']
    return B
def run(path):
    global SIGN
    j=json.load(open(path)); j['parts']=[p for p in j['parts'] if p['name']!='Deck']
    p=j['parts'][0]; v=np.array(p['v']).reshape(-1,3); t=p['subs'][0]['t'][:3]; SIGN=bool(np.cross(v[t[1]]-v[t[0]],v[t[2]]-v[t[0]])@np.array(p['n']).reshape(-1,3)[t[0]]>0)
    B=build(j); mi={m['name']:i for i,m in enumerate(j['mats'])}; A=[];subs=[];o=0
    for k,b in B.items(): subs.append({'m':mi[k],'t':list(range(o,o+len(b)))}); o+=len(b); A+=b
    A=np.array(A); j['parts'].append({'name':'Deck','pos':[0.0,0.0,0.0],'v':np.round(A[:,:3],4).ravel().tolist(),'n':np.round(A[:,3:6],3).ravel().tolist(),'uv':np.round(A[:,6:],4).ravel().tolist(),'subs':subs})
    open(path,'w').write(json.dumps(j,separators=(',',':'),ensure_ascii=False)); print('Deck 삼각형',o//3)
run(sys.argv[1])
