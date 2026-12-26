"""EN06T: 배틀크루저 옆 선체가 뜯긴 자리 (찢긴 외판 · 부러진 뼈대 · 달아오른 끝) → Resources/Ships/EN06T.json
   Ship_ = 배에 남는 단면(z 4.6) · Keel_ = 발진 통로 옆에 남는 앞쪽 뼈대 · Chunk_ = 떨어져 나간 앞 토막의 뒤 단면(z 9.3 · 그 사이 가운데 회랑은 판재로 흩어짐) / _P 외판(그을림) _F 뼈대+불씨"""
import json,random,sys,numpy as np
Z0=4.6
SHELL=[('floor',6.8,20.9,-12.6,-10.6),('roof',6.8,20.9,-2.3,1.2)]   # x0 x1 y0 y1
WALL=[('out',19.0,20.9,-10.6,-2.3),('in',6.8,8.2,-10.6,-2.3)]
class M:
    def __init__(s): s.v=[];s.n=[];s.uv=[];s.t={}
    def poly(s,P,m,uvf):
        P=[np.array(p,float) for p in P]; n=np.cross(P[1]-P[0],P[2]-P[0]); l=np.linalg.norm(n)
        if l<1e-6: return
        n/=l; b=len(s.v)
        for p in P: s.v.append(p); s.n.append(n); s.uv.append(uvf(p,n))
        for i in range(1,len(P)-1): s.t.setdefault(m,[]).extend([b,b+i,b+i+1])
def white(p,n):   # 아틀라스 왼쪽 위(밝은 외판) 24m 한 장
    a=(p[0],p[2]) if abs(n[1])>.6 else (p[2],p[1]) if abs(n[0])>.6 else (p[0],p[1]); return (.02+(a[0]/24%1)*.46, .52+(a[1]/24%1)*.46)
def darkuv(p,n):
    a=(p[0],p[2]) if abs(n[1])>.6 else (p[2],p[1]) if abs(n[0])>.6 else (p[0],p[1]); return (.52+(a[0]/12%1)*.2, .52+(a[1]/12%1)*.2)
def hexa(m,a,b,mo,mi,out):   # a,b = 네 점씩(같은 순서) · out = 바깥 면 번호(재질 mo) 나머지 mi
    c=sum(np.array(p) for p in a+b)/8
    fs=[(a[0],a[1],b[1],b[0]),(a[1],a[2],b[2],b[1]),(a[2],a[3],b[3],b[2]),(a[3],a[0],b[0],b[3]),tuple(a),tuple(b)]
    for i,f in enumerate(fs):
        f=[np.array(q,float) for q in f]; n=np.cross(f[1]-f[0],f[2]-f[0])
        if np.dot(n,sum(f)/4-c)<0: f=f[::-1]
        k=mo if i in out else mi; m.poly(f,k,white if k==0 else darkuv)
def beam(m,p,q,w,h,mat=1,tw=.8):
    p=np.array(p,float);q=np.array(q,float);d=q-p;d/=np.linalg.norm(d);u=np.cross(d,[0,0,1.]) if abs(d[2])<.9 else np.cross(d,[0,1.,0]);u/=np.linalg.norm(u);r=np.cross(d,u)
    a=[p+u*sx*w/2+r*sy*h/2 for sx,sy in((-1,-1),(1,-1),(1,1),(-1,1))]; b=[q+(u*sx*w/2+r*sy*h/2)*tw for sx,sy in((-1,-1),(1,-1),(1,1),(-1,1))]
    hexa(m,a,b,mat,mat,())
def edges(rng,pl,fr,sgn,z0,lmin,lmax,ember):
    """찢긴 외판 조각: 껍데기 네 장을 폭 1.5~3.6m 줄로 잘라 길이를 다르게 · 끝은 비스듬히 · 바깥으로 휨"""
    for nm,x0,x1,y0,y1 in SHELL+WALL:
        flat=nm in('floor','roof'); a0,a1=(x0,x1) if flat else (y0,y1); a=a0; lo,hi=(y0,y1) if flat else (x0,x1); outs= 1 if nm in('roof','out') else -1
        prev=None
        while a<a1-.3:
            w=min(rng.uniform(1.4,3.6),a1-a); L=rng.uniform(lmin,lmax)*(rng.random()<.8 and 1 or .35); s=rng.uniform(.15,.55)*w; bend=outs*rng.uniform(-.3,1.)*L*.22; th=rng.uniform(.35,.7)
            mid=(lo+hi)/2; h=(hi-lo)
            def pt(u,v,z,b=0,t=1): 
                q=mid+(v-.5)*h*t+b; return (u,q,z) if flat else (q,u,z)
            A=[pt(a,0,z0-.4*sgn),pt(a+w,0,z0-.4*sgn),pt(a+w,1,z0-.4*sgn),pt(a,1,z0-.4*sgn)]
            z1=z0+sgn*L*rng.uniform(.45,.7); B=[pt(a+.05,0,z1,bend*.35,th),pt(a+w-.05,0,z1,bend*.35,th),pt(a+w-.05,1,z1,bend*.35,th),pt(a+.05,1,z1,bend*.35,th)]
            # 바깥 면: roof=위(v1) floor=아래(v0) out=+x(v1)
            of={'roof':(2,),'floor':(0,),'out':(2,),'in':(0,)}[nm]
            hexa(pl,A,B,0,2,of)
            l,r=(s,0) if rng.random()<.5 else (0,s); z2=z0+sgn*L
            C=[pt(a+.1+l,.0,z2,bend,th*.45),pt(a+w-.1-r,0,z2,bend,th*.45),pt(a+w-.1-r,1,z2,bend,th*.45),pt(a+.1+l,1,z2,bend,th*.45)]
            hexa(pl,B,C,0,2,of)
            if ember and rng.random()<.3:   # 달아오른 끝 (가는 띠)
                D=[tuple(np.array(c)+np.array((0,0,sgn*rng.uniform(.1,.24)))) for c in C]; hexa(fr,C,D,3,3,())
            a+=w
def build(seed=5):
    rng=random.Random(seed); G={}
    # 배에 남는 단면
    P,F=M(),M(); edges(rng,P,F,1,Z0,1.6,8.5,True)
    # 가로 격벽 (구멍 난 어두운 벽) + 갑판 하나 + 배관
    for y0,y1,x0,x1 in((-10.6,-6.9,8.2,13.2),(-10.6,-8.2,13.2,19.),(-6.3,-2.3,8.2,10.8),(-5.2,-2.3,15.4,19.),(-7.4,-2.3,12.4,13.6)):
        hexa(F,[(x0,y0,2.6),(x1,y0,2.6),(x1,y1,2.6),(x0,y1,2.6)],[(x0,y0,3.),(x1,y0,3.),(x1,y1,3.),(x0,y1,3.)],2,2,())
    hexa(F,[(8.2,-6.9,-.5),(19,-6.9,-.5),(19,-6.4,-.5),(8.2,-6.4,-.5)],[(9.,-7.1,6.8),(17,-7.4,5.2),(17,-7.,5.2),(9.,-6.7,6.8)],2,2,())
    for x,y,l in((9.6,-4.2,6.),(11.4,-9.2,8.2),(15.8,-5.8,4.6),(17.6,-9.4,6.4),(14.2,-3.6,3.6)): beam(F,(x,y,1.),(x+rng.uniform(-.8,1.),y+rng.uniform(-1.2,.6),Z0+l),.42,.42,1,.8)
    G['Ship']=(P,F)
    # 발진 통로 옆 앞쪽 뼈대
    P,F=M(),M(); z=Z0
    while z<45:      # 바닥 외판이 통로 가장자리에 들쭉날쭉 남음
        w=rng.uniform(1.8,4.2); far=max(.4,1-(z-Z0)/46); x=6.8+rng.uniform(.8,4.6)*(.45+.8*far); xb=6.8+rng.uniform(.8,4.6)*(.45+.8*far); dy=rng.uniform(-.9,.1)
        A=[(6.7,-12.4,z),(6.7,-12.4,min(46,z+w)),(6.7,-10.7,min(46,z+w)),(6.7,-10.7,z)]; B=[(x,-12.2+dy,z+.1),(xb,-12.2+dy,min(46,z+w)-.1),(xb,-11.5+dy,min(46,z+w)-.1),(x,-11.5+dy,z+.1)]
        hexa(P,A,B,0,2,(0,))
        if rng.random()<.3: hexa(F,B,[tuple(np.array(b)+(.16,0,0)) for b in B],3,3,())
        z+=w*rng.choice((1,1,1,1.35))
    z=Z0+3.2
    while z<44:      # 갈비뼈: 아래에서 바깥으로 나갔다가 위로 굽어 오름 · 부러진 길이가 저마다 다름
        k=1-(z-Z0)/52; H=rng.uniform(.25,1.)*k; x1=rng.uniform(10.,15.)*(.72+.28*k); th=.62
        p0=(6.9,-11.9,z); p1=(x1,-12.1,z+rng.uniform(-.2,.2)); beam(F,p0,p1,1.0,.6,1,1.)
        if H>.3:
            p2=(7.4+rng.uniform(-.1,.3),-10.8,z); top=-10.8+8.8*H; beam(F,p2,(7.5+rng.uniform(-.2,1.4)*H,top,z+rng.uniform(-1.,1.)*H),.95,.7,1,.75)
            if H>.62: beam(F,(7.6,top-.2,z),(7.6+rng.uniform(2.,6.),top+rng.uniform(-1.2,.9),z+rng.uniform(-1.2,1.2)),.8,.6,1,.6)
        z+=rng.uniform(3.4,5.2)
    for y,a,b in((-9.,Z0,27.),(-6.2,Z0,17.5),(-3.4,Z0,11.5)): beam(F,(7.35,y,a),(7.6,y-.5,b),.5,.5,1,.8)   # 세로 뼈대
    G['Keel']=(P,F)
    # 떨어져 나간 토막의 뒤 단면
    Z1=9.3; P,F=M(),M(); edges(rng,P,F,-1,Z1,1.2,5.5,True)
    for y0,y1,x0,x1 in((-10.6,-7.6,8.2,15.),(-5.4,-2.3,10.,19.),(-10.6,-2.3,16.4,19.)):
        hexa(F,[(x0,y0,11.),(x1,y0,11.),(x1,y1,11.),(x0,y1,11.)],[(x0,y0,11.4),(x1,y0,11.4),(x1,y1,11.4),(x0,y1,11.4)],2,2,())
    for x,y,l in((10.,-5.,4.2),(13.6,-8.8,5.),(17.,-4.4,3.4)): beam(F,(x,y,12.),(x+rng.uniform(-.8,.8),y+rng.uniform(-.8,.6),Z1-l),.42,.42,1,.8)
    G['Chunk']=(P,F); return G
MATS=[dict(name='Mat_EN06_Battlecruiser_Atlas',kind='atlas',tex='en06_atlas',col=[.9063]*3,emi=0.),dict(name='Mat_EN06T_Frame',kind='dark',tex='',col=[.2,.205,.215],emi=0.),
      dict(name='Mat_EN06_Battlecruiser_Atlas',kind='atlas',tex='en06_atlas',col=[.9063]*3,emi=0.),dict(name='Mat_EN06T_Ember',kind='glow',tex='',col=[1.,.45,.12],emi=1.)]
def main(out):
    G=build(); parts=[]
    for nm,(P,F) in G.items():
        for tag,m in(('P',P),('F',F)):
            for sd,sx in(('R',1),('L',-1)):
                v=np.array(m.v)*[sx,1,1]; n=np.array(m.n)*[sx,1,1]; c=(v.min(0)+v.max(0))/2; subs=[]
                for k,t in sorted(m.t.items()):
                    t=np.array(t).reshape(-1,3); t=t if sx>0 else t[:,::-1]
                    subs.append(dict(m=k,t=[int(a) for a in t.reshape(-1)]))
                parts.append(dict(name=f'{nm}_{sd}_{tag}',role='',pos=[round(float(a),3) for a in c],v=[round(float(a),3) for a in (v-c).reshape(-1)],n=[round(float(a),3) for a in n.reshape(-1)],uv=[round(float(a),4) for a in np.array(m.uv).reshape(-1)],subs=subs))
    json.dump(dict(size=[61.2,38.1,114.1],mats=MATS,parts=parts),open(out,'w'),separators=(',',':')); print(out,len(parts),sum(len(p['v'])//3 for p in parts))
if __name__=='__main__': main(sys.argv[1] if len(sys.argv)>1 else 'Assets/Resources/Ships/EN06T.json')
