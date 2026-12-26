"""함재기 텍스처를 정거장 판재로 (v150): 색 견본 아틀라스 → 재질 색 + craftPanel 판 무늬 · 1도트 = 5cm (UV = 미터 상자 투영)
   python3 craft_unify.py <Assets/Resources 폴더> HERO01 F04 F10   (모델을 다시 내보냈을 때 · 이미 바뀐 파일은 건너뜀)
   모양·부품 이름·자리는 그대로 두고 재질과 UV만 바꿈"""
import json,os,sys,numpy as np
from PIL import Image
RES=sys.argv[1] if len(sys.argv)>1 else '.'
_t={}
def path(n): p=os.path.join(RES,n); return p if os.path.exists(p) else None
def tex(n):
    if n not in _t: p=path(n); _t[n]=np.array(Image.open(p).convert('RGBA')) if p else None
    return _t[n]
from collections import defaultdict
def hx(h): return [int(h[i:i+2],16)/255 for i in(1,3,5)]
CREAM=[0.985,0.968,0.91]
def g(k): return [round(k*c,4) for c in CREAM]
CLS={'white':('craftPanel',g(1.0)),'mid':('craftPanel',g(.62)),'gray':('craftPanel',g(.52)),'slate':('craftPanel',[.40,.42,.43]),'gun':('craftPanel',[.30,.31,.32]),'dark':('craftPanel',[.24,.245,.255]),
 'orange':('paint',hx('#da5d0f')),'red':('paint',hx('#c0412c')),'haz':('Hazard',[1,1,1]),'cav':('dark',[.059,.067,.078]),'glow':('glow',None)}
def samp(tx,uv,t):
    h,w=tx.shape[:2]; B=np.array([[1/3,1/3,1/3],[.6,.2,.2],[.2,.6,.2],[.2,.2,.6],[.8,.1,.1],[.1,.8,.1],[.1,.1,.8],[.45,.45,.1],[.1,.45,.45],[.45,.1,.45]])
    q=np.einsum('bk,tkc->tbc',B,uv[t]); x=np.clip((q[...,0]*w).astype(int),0,w-1); y=np.clip(h-1-(q[...,1]*h).astype(int),0,h-1); return tx[y,x][...,:3].astype(float)/255
def classify(c):
    mx=c.max(-1); mn=c.min(-1); s=(mx-mn)/np.maximum(mx,1e-4); r,gg,b=c[...,0],c[...,1],c[...,2]
    o=np.full(c.shape[:-1],'gray',object)
    o[(mx>.74)]='white'; o[(mx<=.74)&(mx>.58)]='mid'; o[(mx<=.58)&(mx>.42)]='gray'; o[(mx<=.42)&(mx>.3)]='slate'; o[(mx<=.3)&(mx>.12)]='gun'; o[mx<=.12]='cav'
    o[(s>.55)&(mx>.45)&(r>gg)]='orange'; o[(s>.45)&(mx>.6)&(gg>r*.62)&(r>b)&(s<.8)]='mid'
    return o
def boxuv(P,N):
    ax=np.abs(N).argmax(1); u=np.empty((len(P),3,2)); sg=np.sign(N[np.arange(len(N)),ax])
    for k,(a,b) in {0:(2,1),1:(0,2),2:(0,1)}.items():
        m=ax==k; u[m]=P[m][:,:,[a,b]]
    return u
def unify(code,emi=None,accent='orange'):
    j=json.load(open(path('Ships/%s.json'%code))); parts=[]; mats=[];mi={}
    def M(k,col,name):
        key=(k,tuple(np.round(col,4)));
        if key not in mi: mi[key]=len(mats); mats.append(dict(name=name,kind=k,col=[round(float(x),4) for x in col],emi=3.0 if k=="glow" else 0.0))
        return mi[key]
    for p in j['parts']:
        v=np.asarray(p['v'],float).reshape(-1,3); n=np.asarray(p['n'],float).reshape(-1,3); uv=np.asarray(p['uv'],float).reshape(-1,2); pos=np.asarray(p.get('pos') or [0,0,0])
        nv=[];nn=[];nu=[];subs=defaultdict(list); base=0
        for s in p['subs']:
            t=np.asarray(s['t']).reshape(-1,3); m=j['mats'][s['m']]
            P=v[t]; F=np.cross(P[:,1]-P[:,0],P[:,2]-P[:,0]); A=np.linalg.norm(F,axis=1)/2; F/=np.maximum(np.linalg.norm(F,axis=1),1e-12)[:,None]
            sgn=np.sign((F*n[t].mean(1)).sum(1)); F*=np.where(sgn==0,1,sgn)[:,None]
            if m['kind']!='atlas': ids=[M(m['kind'],m['col'],m['name'])]*len(t)
            else:
                tx=tex('Ships/Tex/%s.png'%m['tex']); em=tex('Ships/Tex/%s_emi.png'%m['tex']); c=samp(tx,uv,t); k=classify(c)
                # planar connected faces -> area vote
                key=[tuple(np.round(np.r_[F[i],F[i]@P[i,0]],2)) for i in range(len(t))]
                ec=samp(em,uv,t) if em is not None else None
                vote=defaultdict(lambda:defaultdict(float))
                for i in range(len(t)):
                    for q in k[i]: vote[key[i]][q]+=A[i]
                ids=[]
                for i in range(len(t)):
                    if ec is not None and (ec[i].max(-1)>.35).mean()>.5: col=c[i].mean(0); ids.append(M('glow',col,'Mat_%s_Glow'%code)); continue
                    w=defaultdict(float); 
                    for q in k[i]: w[q]+=1
                    b=max(w,key=w.get)
                    if w[b]<9: vv=vote[key[i]]; b=max(vv,key=vv.get)
                    if b=='orange': b=accent
                    if code=='HERO01' and np.abs(c[i].mean(0)-np.array([38,50,63])/255).max()<.05 and m['tex']=='hero_atlas': ids.append(M('glass',[.2478,.2934,.3318],'Mat_HERO01_Glass')); continue
                    kd,cl=CLS[b]; ids.append(M(kd,cl,'Mat_%s_%s'%(code,b.capitalize())))
            U=boxuv(P+pos,F)
            for i,q in enumerate(ids): subs[q]+=[base+i*3,base+i*3+1,base+i*3+2]
            nv.append(P.reshape(-1,3)); nn.append(n[t].reshape(-1,3)); nu.append(U.reshape(-1,2)); base+=len(t)*3
        r=lambda a,d:[round(float(x),d) for x in np.concatenate(a).ravel()]
        o=dict(p); o['v']=r(nv,4);o['n']=r(nn,4);o['uv']=r(nu,4);o['subs']=[dict(m=k,t=t) for k,t in subs.items()]; parts.append(o)
    out=dict(j); out['mats']=mats; out['parts']=parts; return out
if __name__=='__main__':
    for c in sys.argv[2:]:
        p=path('Ships/%s.json'%c); j=json.load(open(p))
        if not any(m['kind']=='atlas' for m in j['mats']): print(c,'이미 판재'); continue
        o=unify(c,accent='red' if c=='F10' else 'orange'); json.dump(o,open(p,'w'),separators=(',',':')); print(c,[(m['name'],m['kind']) for m in o['mats']])
