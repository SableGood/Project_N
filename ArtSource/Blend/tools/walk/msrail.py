"""모함 MS01: 계단이 닿는 자리를 가로막은 난간·들보를 끊는다 (export_vessel.py 로 다시 뽑았으면 이걸 한 번 돌린다)
   python3 msrail.py MS01.json  — 이미 끊겨 있으면 아무 일도 안 한다"""
import json,sys,numpy as np
# (재질 이름 조각, 상자 최소, 상자 최대, 자를 축, 비울 구간)
CUTS=[(('int_trim','hazard'),(-24.5,-8.95,-63.5),(-11.4,-7.2,-63.25),0,(-18.2,-14.75)),
      (('int_trim','hazard'),(-11.6,12.75,-61.7),(-4.2,14.2,-61.45),0,(-9.05,-6.26)),
      (('int_trim',),(-24.5,-11.2,-72),(-11.8,-10.3,-41),2,(-80,-63.4))]
def clip(poly,ax,val,sign):
    out=[]
    for i in range(len(poly)):
        a,b=poly[i],poly[(i+1)%len(poly)]; da=(a[ax]-val)*sign; db=(b[ax]-val)*sign
        if da>=0: out.append(a)
        if (da>=0)!=(db>=0): out.append(a+(b-a)*(da/(da-db)))
    return out
def run(path):
    j=json.load(open(path)); done=0
    for p in j['parts']:
        o=np.array(p.get('pos') or [0,0,0],float); v=np.array(p['v'],float).reshape(-1,3); n=np.array(p['n'],float).reshape(-1,3); uv=np.array(p['uv'],float).reshape(-1,2)
        A=np.concatenate([v+o,n,uv],1); add=[]
        for s in p['subs']:
            nm=j['mats'][s['m']]['name']; t=np.array(s['t']).reshape(-1,3); keep=np.ones(len(t),bool); new=[]
            for mats,lo,hi,ax,(g0,g1) in CUTS:
                if not any(m in nm for m in mats): continue
                P=A[t][:,:,:3]; inb=(P.min(1)>=np.array(lo)).all(1)&(P.max(1)<=np.array(hi)).all(1)&(P[:,:,ax].max(1)>g0+1e-3)&(P[:,:,ax].min(1)<g1-1e-3)&keep
                caps={}
                for i in np.where(inb)[0]:
                    keep[i]=False; done+=1
                    for val,sg in((g0,-1),(g1,1)):
                        q=clip([A[k] for k in t[i]],ax,val,sg)
                        for k in range(1,len(q)-1): new.append([q[0],q[k],q[k+1]])
                        c=[e for e in q if abs(e[ax]-val)<1e-6]
                        if len(c)==2 and len(q)>2: caps.setdefault((val,sg,round(float(P[i][:,1].mean()/.6))),[]).extend(c)
                for (val,sg,_),c in caps.items():      # 잘린 면을 막는 마개
                    c=np.array(c); u,w=[k for k in range(3) if k!=ax]; a0,a1,b0,b1=c[:,u].min(),c[:,u].max(),c[:,w].min(),c[:,w].max()
                    if a1-a0<1e-3 or b1-b0<1e-3 or a1-a0>1.2 or b1-b0>1.2: continue
                    N=np.zeros(3); N[ax]=-sg; r=c[np.argmin(c[:,u]+c[:,w])]; R=c[np.argmax(c[:,u]+c[:,w])]
                    def mk(a,b,fu,fw):
                        e=np.zeros(8); e[ax]=val; e[u]=a; e[w]=b; e[3:6]=N; e[6]=r[6]+(R[6]-r[6])*fu; e[7]=r[7]+(R[7]-r[7])*fw; return e
                    q=[mk(a0,b0,0,0),mk(a1,b0,1,0),mk(a1,b1,1,1),mk(a0,b1,0,1)]
                    nn=np.cross(q[1][:3]-q[0][:3],q[2][:3]-q[0][:3])
                    if nn@N<0: q=q[::-1]
                    # 모델의 감는 방향을 따른다
                    T0=A[t[0]]; ref=np.cross(T0[1][:3]-T0[0][:3],T0[2][:3]-T0[0][:3])@T0[0][3:6]
                    if ref<0: q=q[::-1]
                    new+= [[q[0],q[1],q[2]],[q[0],q[2],q[3]]]
            if keep.all(): continue
            base=len(A)+sum(len(a) for a in add); flat=np.array(new).reshape(-1,8); add.append(flat)
            s['t']=np.concatenate([t[keep].ravel(),np.arange(base,base+len(flat))]).astype(int).tolist()
        if add:
            A=np.concatenate([A]+add); used=np.unique(np.concatenate([s['t'] for s in p['subs']])); mp=-np.ones(len(A),int); mp[used]=np.arange(len(used))
            for s in p['subs']: s['t']=mp[np.array(s['t'])].tolist()
            A=A[used]; p['v']=np.round(A[:,:3]-o,4).ravel().tolist(); p['n']=np.round(A[:,3:6],4).ravel().tolist(); p['uv']=np.round(A[:,6:],5).ravel().tolist()
            print(p['name'],'정점',len(v),'→',len(A))
    print('자른 삼각형',done)
    if done: open(path,'w').write(json.dumps(j,separators=(',',':'),ensure_ascii=False))
run(sys.argv[1])
