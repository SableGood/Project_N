# v143 기획안 무기 10종 (v145 조준기: 홀로그래픽·도트는 게임이 SIGHT_*.json을 따로 얹음 · 조준경 둘은 속이 빈 통) — 로우폴리 모델 생성 (사용자 블렌더 총과 같은 좌표·재질·JSON 형식)
#  좌표: x 오른쪽 · y 위 · z 총구, 원점 = 개머리 끝 · 총열 축 (m)
import json,math,sys,os
import numpy as np
M={'white':('metal',(.933,.945,.961),0),'ice':('metal',(.710,.796,.878),0),'mid':('metal',(.478,.522,.565),0),'dark':('metal',(.231,.255,.282),0),'cav':('dark',(.094,.110,.126),0),
'gun':('metal',(.294,.322,.361),0),'black':('metal',(.169,.188,.212),0),'steel':('metal',(.663,.690,.706),0),'poly':('poly',(.228,.251,.231),0),'rub':('poly',(.219,.247,.275),0),'orange':('poly',(.851,.435,.180),0),
'gold':('gold',(.815,.635,.208),0),'copper':('gold',(.80,.46,.22),0),'lens':('lens',(.83,.69,.27),.35),'glass':('lens',(.306,.376,.44),.25),'cyan':('glow',(.302,.961,.816),3.2),'blue':('glow',(.40,.72,1.),3.2),'amber':('glow',(1.,.62,.17),2.5),'red':('glow',(1.,.30,.23),2.5),'olive':('poly',(.36,.39,.31),0)}
def rx(p,a,o): 
    a=math.radians(a); y,z=p[1]-o[1],p[2]-o[2]; return (p[0],o[1]+y*math.cos(a)-z*math.sin(a),o[2]+y*math.sin(a)+z*math.cos(a))
def rz(p,a,o):
    a=math.radians(a); x,y=p[0]-o[0],p[1]-o[1]; return (o[0]+x*math.cos(a)-y*math.sin(a),o[1]+x*math.sin(a)+y*math.cos(a),p[2])
class Mesh:
    def __init__(s): s.f=[]            # (points, mat)
    def poly(s,pts,m,out=None):
        pts=[tuple(map(float,p)) for p in pts]; n=np.cross(np.subtract(pts[1],pts[0]),np.subtract(pts[2],pts[0]))
        if out is not None and np.dot(n,out)<0: pts=pts[::-1]
        s.f.append((pts,m)); return s
    def hull(s,A,B,m,ma=None,mb=None):  # 두 단면(같은 점 수)을 잇는 덩어리
        ca=np.mean(A,0); cb=np.mean(B,0); c=(ca+cb)/2; k=len(A)
        for i in range(k):
            j=(i+1)%k; q=[A[i],A[j],B[j],B[i]]; mid=np.mean(q,0)
            if np.linalg.norm(np.subtract(A[i],A[j]))+np.linalg.norm(np.subtract(B[i],B[j]))<1e-7: continue
            s.poly(q,m,mid-c)
        s.poly(A,ma or m,ca-cb); s.poly(B,mb or m,cb-ca); return s
    def add(s,o): s.f+=o.f; return s
    def tf(s,fn): s.f=[([fn(p) for p in ps],m) for ps,m in s.f]; return s
    def out(s,names):
        v=[];n=[];uv=[];sub={}
        for ps,m in s.f:
            nn=np.cross(np.subtract(ps[1],ps[0]),np.subtract(ps[2],ps[0])); L=np.linalg.norm(nn)
            if L<1e-12: continue
            nn=nn/L; ax=int(np.argmax(np.abs(nn))); b=len(v)
            for p in ps:
                v.append(p); n.append(nn); uv.append((p[2],p[1]) if ax==0 else (p[0],p[2]) if ax==1 else (p[0],p[1]))
            t=sub.setdefault(names.index(m),[])
            for i in range(1,len(ps)-1): t+= [b,b+i,b+i+1]
        r=lambda a,d:[round(float(x),d) for q in a for x in q]
        return {'v':r(v,4),'n':r(n,3),'uv':r(uv,4),'subs':[{'m':k,'t':t} for k,t in sorted(sub.items())]}
def oct8(cx,cy,w,h,c,z):  # 모서리 깎은 네모 단면
    w,h=w/2,h/2; c=min(c,w*.95,h*.95); return [(cx+w-c,cy-h,z),(cx+w,cy-h+c,z),(cx+w,cy+h-c,z),(cx+w-c,cy+h,z),(cx-w+c,cy+h,z),(cx-w,cy+h-c,z),(cx-w,cy-h+c,z),(cx-w+c,cy-h,z)]
def ngon(cx,cy,r,z,k=8,a0=None): a0=math.pi/k if a0 is None else a0; return [(cx+r*math.cos(a0+i*2*math.pi/k),cy+r*math.sin(a0+i*2*math.pi/k),z) for i in range(k)]
def cb(m,cx,cy,w,h,z0,z1,mat,c=.004,ma=None,mb=None,t=1.,ty=0.): return m.hull(oct8(cx,cy,w,h,c,z0),oct8(cx,cy+ty,w*t,h*t,c*t,z1),mat,ma,mb)
def cyl(m,cx,cy,r,z0,z1,mat,k=8,r1=None,ma=None,mb=None): return m.hull(ngon(cx,cy,r,z0,k),ngon(cx,cy,r1 or r,z1,k),mat,ma,mb)
def rot(fn,a,o): q=Mesh(); fn(q); return q.tf(lambda p:rx(p,a,o))
def grip(b,z,mat,cap,y=-.026,h=.088,a=18,w=.026,d=.042):  # 뒤로 기운 권총 손잡이
    q=Mesh(); q.hull([(x,y,zz) for x,_,zz in []] or [(-w/2,y,z-d/2),(w/2,y,z-d/2),(w/2,y,z+d/2),(-w/2,y,z+d/2)],[(-w/2*.92,y-h,z-d/2*.95),(w/2*.92,y-h,z-d/2*.95),(w/2*.92,y-h,z+d/2*.8),(-w/2*.92,y-h,z+d/2*.8)],mat)
    q.hull([(-w/2,y-h,z-d/2),(w/2,y-h,z-d/2),(w/2,y-h,z+d/2*.85),(-w/2,y-h,z+d/2*.85)],[(-w/2,y-h-.008,z-d/2),(w/2,y-h-.008,z-d/2),(w/2,y-h-.008,z+d/2*.85),(-w/2,y-h-.008,z+d/2*.85)],cap)
    b.add(q.tf(lambda p:rx(p,a,(0,y,z))))
def guard(b,z0,z1,y,mat,drop=.03,w=.008):  # 방아쇠울 + 방아쇠
    t=.004
    for a,c in (((z0,y),(z0+.004,y-drop)),((z0+.004,y-drop),(z1-.006,y-drop)),((z1-.006,y-drop),(z1,y))):
        (za,ya),(zb,yb)=a,c; L=math.hypot(zb-za,yb-ya); nz,ny=-(yb-ya)/L*t/2,(zb-za)/L*t/2
        A=[(-w/2,ya+ny,za+nz),(w/2,ya+ny,za+nz),(w/2,ya-ny,za-nz),(-w/2,ya-ny,za-nz)]; B=[(-w/2,yb+ny,zb+nz),(w/2,yb+ny,zb+nz),(w/2,yb-ny,zb-nz),(-w/2,yb-ny,zb-nz)]; b.hull(A,B,mat)
    m=(z0+z1)/2; b.hull([(-.003,y,m-.003),(.003,y,m-.003),(.003,y,m+.004),(-.003,y,m+.004)],[(-.003,y-drop*.72,m+.004),(.003,y-drop*.72,m+.004),(.003,y-drop*.72,m+.009),(-.003,y-drop*.72,m+.009)],'mid')
def rail(b,z0,z1,y,mat='dark',w=.018):
    cb(b,0,y,w,.006,z0,z1,mat,.001); z=z0+.006
    while z<z1-.008: cb(b,0,y+.0055,w,.005,z,z+.007,mat,.001); z+=.014
def slab(b,x,y,z0,z1,h,mat,t=.003):  # 옆판 (좌우)
    for s in (1,-1): cb(b,s*x,y,t,h,z0,z1,mat,.0008)
def vents(b,x,y,z0,n,step,h,mat='cav',l=.008):
    for i in range(n): slab(b,x,y,z0+i*step,z0+i*step+l,h,mat,.0024)
def bolts(b,x,pts,mat='mid',r=.0035):
    for y,z in pts: slab(b,x,y,z-r,z+r,r*2,mat,.0035)
def tube(b,cy,prof,m,mi='cav',me=None,k=12):  # 속이 빈 통: prof = [(z, 바깥 반지름, 안쪽 반지름)] — 안쪽 면은 안을 봄 (조준하면 들여다보임)
    for (z0,o0,i0),(z1,o1,i1) in zip(prof,prof[1:]):
        A,B,a,c=ngon(0,cy,o0,z0,k),ngon(0,cy,o1,z1,k),ngon(0,cy,i0,z0,k),ngon(0,cy,i1,z1,k)
        for i in range(k):
            j=(i+1)%k; mid=np.mean([A[i],A[j]],0)-np.array((0,cy,z0)); mid[2]=0
            if z1-z0>1e-6: b.poly([A[i],A[j],B[j],B[i]],m,mid); b.poly([a[i],a[j],c[j],c[i]],mi,-mid)
            else: b.poly([A[i],A[j],B[j],B[i]],m,(0,0,1 if o1<o0 else -1))   # 단
    for (z,o,i0),d in ((prof[0],-1),(prof[-1],1)):
        A,a=ngon(0,cy,o,z,k),ngon(0,cy,i0,z,k)
        for i in range(k): j=(i+1)%k; b.poly([A[i],A[j],a[j],a[i]],me or m,(0,0,d))
def write(code,body,mag=None,parts=(),**k):
    ms=[]
    for g in [body]+([mag] if mag else [])+[p[2] for p in parts]:
        for _,m in g.f:
            if m not in ms: ms.append(m)
    j={'scale':1.0,'style':k.get('style','mag')}
    for q in ('muzzle','grip','mp','md','hl','hold','ej','spp'):
        if q in k: j[q]=[round(float(x),4) for x in k[q]]
    for q in ('sight','scope'):
        if q in k: j[q]=[round(float(x),4) for x in k[q]]
    if 'eye' in k: j['eye']=k['eye']
    j['body']=body.out(ms)
    if mag: j['mag']=mag.out(ms)
    j['parts']=[dict(name=n,role=r,**g.out(ms)) for n,r,g in parts]
    j['mats']=[{'name':'Mat_'+code+'_'+m,'kind':M[m][0],'col':[round(c,4) for c in M[m][1]],'emi':M[m][2]} for m in ms]
    d=sys.argv[1] if len(sys.argv)>1 else '.'; f=os.path.join(d,code+'.json'); json.dump(j,open(f,'w'),separators=(',',':')); n=sum(len(p['subs'][i]['t'])//3 for p in [j['body']]+([j['mag']] if mag else [])+j['parts'] for i in range(len(p['subs']))); print(code,n,'면',os.path.getsize(f)//1024,'KB')
G=(0,-.036,.215)
# ── WP07 F-8 플레셰트 산탄포: 넓적한 총구(가로 줄 구멍) · 큰 옆판 · 앞손잡이 ──
b=Mesh()
cb(b,0,-.012,.034,.062,.0,.02,'rub',.006); cb(b,0,-.006,.028,.044,.02,.13,'white',.008); cb(b,0,-.026,.018,.012,.03,.12,'dark',.003); vents(b,.0145,-.004,.045,4,.018,.018,'ice',.010)
cb(b,0,.0,.046,.068,.13,.40,'white',.010); slab(b,.0235,.004,.16,.30,.034,'ice'); slab(b,.0245,.004,.175,.285,.018,'dark'); bolts(b,.0245,[(.026,.15),(-.024,.15),(.026,.385),(-.024,.385)])
cb(b,0,-.012,.052,.040,.40,.50,'dark',.008); vents(b,.0265,-.010,.412,5,.017,.024,'cav',.009)
cb(b,0,.018,.040,.020,.40,.56,'mid',.005)
cb(b,0,-.004,.092,.040,.50,.545,'white',.010,t=1.08); cb(b,0,-.004,.100,.044,.545,.61,'ice',.008); cb(b,0,-.004,.084,.013,.606,.612,'cav',.002)   # 넓은 총구
for x in (-.03,-.01,.01,.03): cb(b,x,-.004,.003,.018,.600,.615,'mid',.0008)
for s in (1,-1): cb(b,s*.044,.022,.008,.010,.55,.60,'orange',.002)
rail(b,.17,.38,.037); 
grip(b,.205,'dark','orange'); guard(b,.225,.275,-.034,'dark'); 
b.add(rot(lambda q:cb(q,0,-.062,.022,.070,.445,.475,'dark',.006),-8,(0,-.03,.46)))
m=Mesh(); cb(m,0,-.075,.034,.090,.292,.352,'mid',.006); cb(m,0,-.118,.038,.010,.288,.356,'orange',.003); slab(m,.0175,-.07,.302,.342,.012,'cav')
bolt=Mesh(); cb(bolt,.026,.018,.010,.010,.30,.33,'orange',.002)
write('WP07',b,m,[('bolt','bolt',bolt)],style='mag',muzzle=(0,-.004,.615),grip=G,mp=(0,-.034,.322),md=(0,-1,.05),hl=(-.004,-.075,.462),ej=(.026,.018,.33))
# ── WP08 G-12 자이로젯: 옆으로 숨구멍 뚫린 긴 총열 덮개 · 조준경 · 주황 로켓 탄창 ──
b=Mesh()
cb(b,0,-.018,.026,.072,.0,.016,'rub',.005); cb(b,0,-.014,.022,.040,.016,.12,'white',.007,t=.9); cb(b,0,.008,.016,.010,.03,.11,'ice',.003)
cb(b,0,-.002,.036,.054,.12,.36,'white',.009); slab(b,.0185,-.004,.14,.25,.026,'ice'); vents(b,.019,.012,.262,5,.017,.010,'cav'); bolts(b,.019,[(-.018,.135),(-.018,.345),(.014,.135)])
cyl(b,0,.0,.019,.36,.66,'ice',8); 
for i in range(8):
    z=.385+i*.034
    for a in range(4):
        q=Mesh(); cb(q,0,.0185,.010,.003,z,z+.016,'cav',.001); b.add(q.tf(lambda p,a=a:rz(p,a*90+45,(0,0,0))))
for z in (.36,.50,.645): cyl(b,0,0,.0225,z,z+.014,'white',8)
cyl(b,0,0,.012,.66,.72,'dark',8); cyl(b,0,0,.0165,.70,.735,'mid',8,mb='cav')
cb(b,0,-.026,.020,.012,.37,.52,'dark',.003)
rail(b,.15,.34,.028); tube(b,.070,[(.185,.0185,.0150),(.205,.0185,.0150),(.2051,.0165,.0150),(.240,.0165,.0150),(.2401,.0250,.0210),(.290,.0250,.0215)],'white',me='dark'); cb(b,0,.043,.016,.024,.200,.280,'dark',.003); cb(b,0,.090,.008,.008,.212,.228,'orange',.002); cb(b,.021,.070,.010,.010,.212,.228,'mid',.002)
grip(b,.195,'dark','white'); guard(b,.215,.262,-.028,'dark')
m=Mesh(); m.add(rot(lambda q:(cb(q,0,-.066,.024,.082,.282,.326,'orange',.004),cb(q,0,-.108,.027,.008,.279,.329,'dark',.002),[slab(q,.0125,-.045-.016*i,.288,.32,.006,'cav') for i in range(4)]),-6,(0,-.028,.30)))
bolt=Mesh(); cb(bolt,.021,.012,.010,.008,.30,.325,'gold',.002); led=Mesh(); slab(led,.0192,-.004,.150,.158,.008,'amber')
write('WP08',b,m,[('bolt','bolt',bolt),('LED','glow',led)],style='mag',sight=(0,.070,.185),eye=.075,scope=(.0215,.105),muzzle=(0,0,.735),grip=(0,-.032,.205),mp=(0,-.028,.304),md=(0,-.99,-.1),hl=(-.004,-.042,.45),ej=(.02,.012,.32))
# ── WP09 M99-N 대물: 굵은 총열 + 큰 제퇴기 · 큰 조준경 · 볼트 손잡이 · 접힌 양각대 ──
b=Mesh()
cb(b,0,-.020,.030,.092,.0,.022,'rub',.006); cb(b,0,-.010,.026,.052,.022,.17,'olive',.008,t=.92); cb(b,0,.026,.022,.018,.05,.15,'rub',.006); cb(b,0,-.045,.014,.014,.03,.13,'black',.004)
cb(b,0,-.002,.040,.056,.17,.44,'gun',.009); slab(b,.0205,-.006,.19,.42,.022,'black'); bolts(b,.0215,[(-.006,.20),(-.006,.41),(.018,.18),(.018,.43)],'steel')
cb(b,0,-.020,.036,.030,.44,.60,'olive',.008); vents(b,.0185,-.018,.455,6,.022,.010,'black',.012)
cyl(b,0,.004,.0135,.44,.86,'black',8); 
for i in range(5): cyl(b,0,.004,.0155,.62+i*.035,.632+i*.035,'gun',8)
cb(b,0,.004,.040,.034,.855,.945,'gun',.006,mb='cav'); 
for z in (.868,.893,.918): slab(b,.0205,.004,z,z+.014,.022,'cav')
rail(b,.19,.42,.029,'black'); tube(b,.082,[(.165,.0225,.0180),(.205,.0225,.0180),(.2051,.0190,.0165),(.330,.0190,.0170),(.350,.0275,.0235),(.415,.0275,.0240)],'black',me='gun'); tube(b,.082,[(.262,.0215,.0190),(.298,.0215,.0190)],'steel'); cb(b,0,.106,.016,.012,.270,.290,'black',.003); cb(b,.025,.082,.012,.016,.270,.290,'black',.003)
for z in (.225,.312): cb(b,0,.050,.018,.034,z,z+.018,'steel',.003)
for s in (1,-1): b.add(rot(lambda q,s=s:(cyl(q,s*.018,-.038,.0055,.46,.62,'steel',6),cb(q,s*.018,-.038,.014,.014,.615,.632,'rub',.003)),2,(0,-.038,.46)))
grip(b,.225,'olive','black',y=-.028); guard(b,.246,.294,-.029,'black')
m=Mesh(); cb(m,0,-.058,.028,.066,.318,.392,'black',.004); cb(m,0,-.093,.031,.008,.314,.396,'steel',.002); slab(m,.0145,-.055,.33,.38,.008,'gold')
bolt=Mesh(); cb(bolt,0,.012,.030,.024,.235,.30,'steel',.005); cb(bolt,.030,.006,.030,.008,.262,.272,'steel',.002); cyl(bolt,.048,.002,.0085,.258,.276,'black',6)
write('WP09',b,m,[('bolt','bolt',bolt)],style='rock',sight=(0,.082,.165),eye=.06,scope=(.0240,.250),muzzle=(0,.004,.945),grip=(0,-.034,.235),mp=(0,-.03,.355),md=(0,-1,.0),hl=(-.004,-.046,.52),ej=(.022,.014,.30))
# ── WP10 P-12 플라즈마: 갈라진 앞 집게 사이에서 빛나는 약실 · 관 · 뒤쪽 셀 ──
b=Mesh()
cb(b,0,-.010,.034,.070,.0,.02,'rub',.006); cb(b,0,-.004,.030,.046,.02,.10,'dark',.007)
cb(b,0,.002,.056,.076,.10,.31,'white',.014); slab(b,.0285,.0,.125,.285,.030,'ice'); bolts(b,.0295,[(.026,.12),(-.024,.12),(.026,.295),(-.024,.295)]); vents(b,.029,.0,.15,4,.03,.012,'cav',.018)
for y,h in ((.036,.020),(-.034,.018)):
    cb(b,0,y,.044,h,.31,.50,'white',.006,t=.8,ty=-.004 if y>0 else .004); cb(b,0,y*.88,.034,.008,.33,.48,'dark',.002)
for s in (1,-1): cb(b,s*.028,0,.008,.030,.31,.40,'mid',.002); cb(b,s*.026,.0,.006,.012,.40,.49,'copper',.001)
cyl(b,0,0,.017,.31,.335,'mid',8); cyl(b,0,0,.023,.485,.515,'ice',8,mb='cav')
for s in (1,-1):   # 관
    P=[(s*.022,-.034,.13),(s*.030,-.052,.17),(s*.030,-.054,.27),(s*.022,-.036,.33)]
    for p,q in zip(P,P[1:]): 
        A=[(p[0]+.005*math.cos(t),p[1]+.005*math.sin(t),p[2]) for t in (0,2.1,4.2)]; B=[(q[0]+.005*math.cos(t),q[1]+.005*math.sin(t),q[2]) for t in (0,2.1,4.2)]; b.hull(A,B,'orange')
rail(b,.13,.28,.043); 
grip(b,.175,'dark','white',y=-.034); guard(b,.195,.240,-.036,'dark')
glow=Mesh(); cyl(glow,0,0,.014,.335,.485,'cyan',8); slab(glow,.0296,.0,.262,.274,.012,'cyan')
m=Mesh(); cyl(m,0,-.062,.022,.252,.340,'mid',8); cyl(m,0,-.062,.0245,.262,.274,'cyan',8); cyl(m,0,-.062,.0245,.318,.330,'cyan',8); cb(m,0,-.040,.020,.016,.262,.330,'dark',.003)
write('WP10',b,m,[('Core','glow',glow)],style='cell',muzzle=(0,0,.515),grip=(0,-.040,.185),mp=(0,-.036,.296),md=(0,-.9,.1),hl=(-.004,-.056,.41))
# ── WP11 M-6 스웜 포드: 여섯 관 상자 · 옆 조준기 · 아래 손잡이 둘 ──
b=Mesh()
cb(b,0,.030,.128,.096,.10,.42,'white',.014,ma='dark',mb='dark'); cb(b,0,.030,.134,.102,.13,.16,'ice',.014); cb(b,0,.030,.134,.102,.36,.39,'ice',.014)
slab(b,.0650,.030,.18,.34,.050,'dark'); slab(b,.0662,.030,.19,.33,.010,'orange')
for x in (-.038,0,.038):
    for y in (.012,.050): cyl(b,x,y,.0165,.412,.428,'mid',8,mb='cav')
cb(b,0,.030,.090,.070,.06,.10,'dark',.012); 
for x in (-.026,.026): cyl(b,x,.030,.014,.045,.062,'mid',8,ma='cav')
cb(b,0,-.030,.030,.030,.13,.40,'dark',.006); cb(b,0,-.022,.022,.040,.0,.13,'dark',.006); cb(b,0,-.022,.030,.076,.0,.016,'rub',.006)
cb(b,0,.080,.060,.006,.18,.34,'mid',.002)
grip(b,.185,'dark','orange',y=-.044,h=.080); guard(b,.205,.25,-.045,'dark'); b.add(rot(lambda q:cb(q,0,-.080,.024,.072,.345,.375,'dark',.006),-6,(0,-.044,.36)))
m=Mesh()
for x in (-.038,0,.038):
    for y in (.012,.050): cyl(m,x,y,.0125,.395,.424,'orange',6,r1=.004)
led=Mesh(); slab(led,.0668,.062,.20,.212,.008,'amber'); slab(led,.0668,.062,.222,.234,.008,'amber')
write('WP11',b,m,[('LED','glow',led)],style='cell',muzzle=(0,.030,.43),grip=(0,-.050,.195),mp=(0,.030,.40),md=(0,0,1),hl=(-.004,-.090,.358),hold=(.02,-.035,.02))
# ── WP12 M240-V: 긴 몸통 · 총열 + 가스관 · 운반 손잡이 · 왼쪽 탄통과 탄띠 · 양각대 ──
b=Mesh()
cb(b,0,-.014,.030,.090,.0,.02,'rub',.006); cb(b,0,-.004,.026,.034,.02,.15,'poly',.007); cb(b,0,-.038,.018,.018,.03,.13,'poly',.005,ty=.012)
cb(b,0,-.004,.046,.066,.15,.46,'gun',.007); cb(b,0,.034,.042,.014,.20,.40,'black',.004); slab(b,.0235,-.010,.17,.44,.012,'black'); bolts(b,.0245,[(.014,.165),(-.024,.165),(.014,.445),(-.024,.445)],'steel'); vents(b,.0238,.014,.24,6,.024,.010,'cav',.013)
cyl(b,0,.010,.0125,.46,.86,'black',8); cyl(b,0,-.018,.0095,.46,.70,'steel',8); cb(b,0,-.004,.026,.050,.69,.715,'gun',.004)
for i in range(6): cyl(b,0,.010,.0165,.48+i*.032,.49+i*.032,'gun',8)
cyl(b,0,.010,.0175,.84,.90,'gun',8,mb='cav'); 
for a in range(4): q=Mesh(); cb(q,0,.027,.008,.003,.852,.885,'cav',.001); b.add(q.tf(lambda p,a=a:rz(p,a*90,(0,.010,0))))
cb(b,0,.029,.006,.014,.80,.812,'steel',.001)
q=Mesh()
for z in (.47,.56): cb(q,0,.038,.008,.040,z,z+.010,'steel',.002)
cb(q,0,.062,.018,.012,.465,.575,'poly',.004); b.add(q.tf(lambda p:rz(p,62,(0,.010,0))))
for s in (1,-1): b.add(rot(lambda q,s=s:(cyl(q,s*.016,-.034,.005,.52,.70,'steel',6),cb(q,s*.016,-.034,.014,.012,.695,.712,'rub',.003)),3,(0,-.034,.52)))
grip(b,.215,'poly','black',y=-.034); guard(b,.236,.284,-.036,'black')
m=Mesh(); cb(m,-.046,-.052,.052,.086,.30,.41,'olive',.006); cb(m,-.046,-.007,.056,.008,.296,.414,'black',.002); slab_=[cb(m,-.073,-.052,.003,.040,.32,.39,'black',.001)]
for i in range(6):
    t=i/5; x=-.052+.040*t; y=.004+.024*math.sin(t*math.pi*.62); cyl(m,x,y,.0055,.325,.375,'gold',6); cyl(m,x,y,.0035,.375,.392,'copper',6,r1=.001)
bolt=Mesh(); cb(bolt,.030,.004,.014,.010,.385,.405,'steel',.002)
write('WP12',b,m,[('bolt','bolt',bolt)],style='rock',muzzle=(0,.010,.90),grip=(0,-.040,.225),mp=(-.046,-.012,.355),md=(-.35,-.93,0),hl=(-.004,-.046,.56),ej=(.025,-.012,.40))
# ── WP13 E-5 아크 방전기: 앞으로 뻗은 갈퀴 셋 · 구리 코일 · 가운데 방전구 ──
b=Mesh()
cb(b,0,-.010,.030,.066,.0,.018,'rub',.006); cb(b,0,-.004,.026,.036,.018,.10,'dark',.007); cb(b,0,-.0,.044,.064,.10,.29,'white',.011); slab(b,.0225,.0,.12,.27,.024,'ice'); vents(b,.0232,.0,.135,6,.021,.012,'cav',.010); bolts(b,.0232,[(.022,.112),(-.020,.112),(.022,.28),(-.020,.28)])
cyl(b,0,0,.027,.29,.315,'dark',8); 
for i in range(5): cyl(b,0,0,.024,.318+i*.013,.326+i*.013,'copper',10); cyl(b,0,0,.018,.326+i*.013,.331+i*.013,'dark',8)
cyl(b,0,0,.028,.384,.402,'white',8)
for a in (90,210,330):
    q=Mesh(); cb(q,0,.024,.010,.010,.40,.49,'mid',.002); q.hull(oct8(0,.024,.010,.010,.002,.49),oct8(0,.013,.006,.006,.001,.545),'steel'); cb(q,0,.030,.012,.004,.41,.47,'orange',.001); b.add(q.tf(lambda p,a=a:rz(p,a-90,(0,0,0))))
rail(b,.13,.26,.036); cb(b,0,-.036,.022,.018,.24,.38,'dark',.004)
grip(b,.165,'dark','orange',y=-.030); guard(b,.185,.23,-.032,'dark')
glow=Mesh(); cyl(glow,0,0,.006,.402,.424,'blue',6,r1=.014); cyl(glow,0,0,.014,.424,.440,'blue',6,r1=.005); slab(glow,.0234,.022,.20,.23,.006,'blue')
m=Mesh(); cb(m,0,-.066,.032,.058,.250,.312,'ice',.005); cb(m,0,-.096,.035,.008,.246,.316,'dark',.002); slab(m,.0165,-.062,.262,.300,.008,'blue')
write('WP13',b,m,[('Arc','glow',glow)],style='mag',muzzle=(0,0,.50),grip=(0,-.036,.175),mp=(0,-.04,.281),md=(0,-1,.05),hl=(-.004,-.05,.35))
# ── WP14 AKS-74V: 짧은 총열 + 원뿔 소염기 · 접이 개머리 · 주황 탄창 ──
b=Mesh()
for y in (.012,-.026): b.hull([(-.004,y+.004,.0),(.004,y+.004,.0),(.004,y-.004,.0),(-.004,y-.004,.0)],[(-.004,.006+(y-.012)*.35+.004,.17),(.004,.006+(y-.012)*.35+.004,.17),(.004,.006+(y-.012)*.35-.004,.17),(-.004,.006+(y-.012)*.35-.004,.17)],'black')
cb(b,0,-.007,.012,.056,.0,.012,'black',.003); cb(b,0,-.004,.034,.048,.17,.37,'gun',.005); cb(b,0,.024,.030,.014,.19,.36,'black',.006); vents(b,.0155,.024,.21,5,.026,.004,'gun',.014); slab(b,.0175,-.012,.19,.27,.006,'steel'); bolts(b,.0178,[(-.02,.185),(.008,.185),(-.018,.355)],'steel',.0028)
cb(b,0,-.012,.036,.030,.37,.455,'poly',.007); cb(b,0,.018,.030,.022,.37,.455,'poly',.007); vents(b,.0183,-.010,.385,4,.017,.006,'black',.009)
cyl(b,0,.0,.009,.455,.505,'black',8); cyl(b,0,.0,.012,.50,.52,'steel',8); cyl(b,0,.0,.011,.52,.575,'gun',8,r1=.0205,mb='cav'); cb(b,0,.014,.010,.018,.462,.482,'gun',.002)
grip(b,.215,'poly','black',y=-.026,h=.082,a=20); guard(b,.236,.282,-.028,'black',.026)
m=Mesh()
for i in range(5):
    t0,t1=i/5,(i+1)/5; f=lambda t:(-.028-.108*t,.312+.036*t*t+.006*t)
    (y0,z0),(y1,z1)=f(t0),f(t1); A=[(-.0115,y0,z0-.020),(.0115,y0,z0-.020),(.0115,y0,z0+.022),(-.0115,y0,z0+.022)]; B=[(-.0115,y1,z1-.020+.002*i),(.0115,y1,z1-.020+.002*i),(.0115,y1,z1+.022),(-.0115,y1,z1+.022)]; m.hull(A,B,'orange'); slab(m,.012,(y0+y1)/2,(z0+z1)/2-.012,(z0+z1)/2+.014,.006,'orange',.002)
cb(m,0,-.139,.026,.007,.330,.380,'black',.002)
bolt=Mesh(); cb(bolt,.018,.010,.004,.012,.30,.345,'steel',.001); cb(bolt,.027,.010,.018,.007,.335,.343,'steel',.0015)
write('WP14',b,m,[('bolt','bolt',bolt)],style='rock',muzzle=(0,0,.575),grip=(0,-.030,.225),mp=(0,-.024,.315),md=(0,-.97,.24),hl=(-.004,-.034,.415),ej=(.018,.012,.335))
# ── WP15 R-01 리벳 피스톨: 네모난 앞코 · 뒤쪽 공기통 · 주황 안전 고리 ──
b=Mesh()
cb(b,0,.004,.032,.046,.02,.165,'white',.007); slab(b,.0162,.006,.045,.135,.018,'ice'); cb(b,0,.031,.018,.010,.03,.15,'dark',.003); cb(b,0,.0,.026,.034,.165,.215,'mid',.005); cb(b,0,.0,.034,.040,.205,.232,'orange',.005,mb='cav'); cyl(b,0,0,.0075,.225,.246,'steel',8,mb='cav')
cyl(b,0,-.004,.017,-.055,.02,'ice',8); cyl(b,0,-.004,.0185,-.05,-.04,'dark',8); cyl(b,0,-.004,.0185,-.002,.008,'dark',8); cyl(b,0,-.004,.008,-.068,-.055,'gold',6)
vents(b,.0165,-.012,.10,3,.013,.010,'cav',.007); bolts(b,.0168,[(.020,.032),(.020,.153),(-.012,.032)],'mid',.0025)
grip(b,.045,'dark','white',y=-.016,h=.086,a=12,w=.027,d=.044); guard(b,.066,.112,-.018,'dark',.028)
m=Mesh(); m.add(rot(lambda q:(cb(q,0,-.070,.018,.084,.034,.058,'mid',.003),cb(q,0,-.114,.028,.010,.024,.068,'orange',.003)),12,(0,-.016,.045)))
bolt=Mesh(); cb(bolt,0,.012,.034,.012,.150,.166,'steel',.002); led=Mesh(); slab(led,.0170,.006,.050,.058,.006,'amber')
write('WP15',b,m,[('bolt','bolt',bolt),('LED','glow',led)],style='pistol',muzzle=(0,0,.246),grip=(0,-.0237,.050),mp=(0,-.07,.046),md=(0,-.978,-.208),hold=(-.05,.03,.1),ej=(.016,.02,.12))
# ── WP16 RH-357 리볼버: 통풍 갈빗대 총열 · 여섯 약실 · 나무 대신 주황빛 손잡이 ──
b=Mesh()
cyl(b,0,.012,.0105,.115,.262,'steel',8,mb='cav'); cb(b,0,-.004,.013,.018,.115,.225,'gun',.003,t=.85); cb(b,0,.029,.008,.007,.105,.258,'gun',.001)
for z in (.125,.152,.179,.206,.233): cb(b,0,.0235,.006,.006,z,z+.012,'gun',.001)
cb(b,0,.034,.004,.008,.244,.256,'orange',.001)
cb(b,0,.030,.022,.010,.03,.115,'gun',.003); cb(b,0,-.022,.022,.010,.03,.118,'gun',.003); cb(b,0,.004,.024,.052,.020,.044,'gun',.005); cb(b,0,.004,.020,.052,.104,.118,'gun',.004)
b.add(rot(lambda q:cb(q,0,.030,.008,.026,.008,.018,'steel',.002),-28,(0,.02,.02)))
q=Mesh(); q.hull([(-.012,-.004,.012),(.012,-.004,.012),(.012,-.018,.050),(-.012,-.018,.050)],[(-.013,-.050,.000),(.013,-.050,.000),(.013,-.052,.033),(-.013,-.052,.033)],'orange'); q.hull([(-.013,-.050,.000),(.013,-.050,.000),(.013,-.052,.033),(-.013,-.052,.033)],[(-.0145,-.090,-.016),(.0145,-.090,-.016),(.0145,-.086,.025),(-.0145,-.086,.025)],'orange'); q.hull([(-.015,-.090,-.017),(.015,-.090,-.017),(.015,-.086,.026),(-.015,-.086,.026)],[(-.015,-.096,-.017),(.015,-.096,-.017),(.015,-.092,.026),(-.015,-.092,.026)],'black'); b.add(q); bolts(b,.0132,[(-.052,.016)],'gold',.004)
guard(b,.048,.098,-.026,'gun',.028)
m=Mesh(); cyl(m,0,.004,.0215,.048,.102,'steel',12)
for i in range(6):
    a=i*math.pi/3+math.pi/6; x,y=.0135*math.cos(a),.004+.0135*math.sin(a); cyl(m,x,y,.0055,.045,.049,'gold',6); cyl(m,x,y,.0055,.101,.1035,'cav',6)
    a2=i*math.pi/3; x,y=.0205*math.cos(a2),.004+.0205*math.sin(a2); w=Mesh(); cb(w,.0207,0,.004,.007,.066,.1035,'gun',.001); m.add(w.tf(lambda p,a2=a2:(p[0]*math.cos(a2)-p[1]*math.sin(a2),.004+p[0]*math.sin(a2)+p[1]*math.cos(a2),p[2])))
write('WP16',b,m,[],style='drum',muzzle=(0,.012,.262),grip=(0,-.022,.028),mp=(0,.004,.075),md=(-1,-.15,0),hold=(-.05,.03,.1),hl=(-.024,-.075,.022))
