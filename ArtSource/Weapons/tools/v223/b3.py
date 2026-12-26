from kit3 import *
import kit0
kit0.PX=1.5
OUT='/home/claude/work223/out'
W_=Mat((206,208,206),edge=1.12); G_=Mat((138,143,150)); D_=Mat((62,67,75),edge=1.3); K_=Mat((38,41,48),edge=1.35,noise=.08)
MATS=dict(W=W_,G=G_,D=D_,K=K_,B=Mat((74,112,158),edge=1.25),O=Mat((226,122,44),edge=1.16),C=Mat((190,104,62),edge=1.25),S=Mat((112,118,126),edge=1.28),L=Mat((124,128,120),edge=1.22),Z=Mat((24,26,31),edge=1.,noise=.03),V=Mat((128,132,136),edge=1.2,noise=.02),U=Mat((92,96,102),edge=1.26,noise=.03),X=Mat((60,64,71),edge=1.32,noise=.03),Q=Mat((74,82,95),edge=1.3,noise=.02),P=Mat((44,50,60),edge=1.42,noise=.04),I=Mat((224,214,184),edge=1.05,noise=.09),R=Mat((212,66,62),edge=1.12),N=Mat((132,138,147),edge=1.18,noise=.03),Y=Mat((142,146,151),edge=1.18,noise=.02))
def lens(g,z,y,hw,hh,col,emi=.4,n=0):
    q=[(hw,y-hh),(hw,y+hh),(-hw,y+hh),(-hw,y-hh)] if not n else circ(hw,n,0,y)
    g.add([dict(v=np.array([(u,v,z) for u,v in q]),n=A(0,0,1),t=np.array([[0,i,i+1] for i in range(1,len(q)-1)]),rings=[len(q)])],'K',kind=dict(kind='lens',col=[round(x/255,3) for x in col],emi=emi))
def raised(g,G,w,h=2.4,ch=1.,both=True,**k): return g.part_(G,w+h,ch=ch,x0=w-1.2,both=both,**k)
def trigger(g,pts,w=5): return g.part_(g.P(pts),w,ch=1.2)
MATS.update(A=Mat((82,91,104),edge=1.3,noise=.02),E=Mat((52,58,68),edge=1.36,noise=.03))
def grips(g,G,w,rot,piv,ch=6.,dp=None,**k): return g.part_(G,w,rot=rot,piv=piv,ch=ch,dp=ch if dp is None else dp,soft=True,**k)
def holo_mil(g,z,yb,s=1.,m='U',m2='X'):
    """군용: 상자형 홀로그래픽 (브루트 도면의 조준기와 같은 모양) — 창 가운데 높이를 돌려줌"""
    q=lambda *P:[(z+a*s,yb+b*s) for a,b in P]
    g.ext(rnd(q((18.5,0),(12,42),(-14.5,42),(-21,31),(-37,21),(-46,15),(-46,0)),1.6*s),x=(17.3*s,21.6*s),ch=1.3,mat=m,both=True,dec=[screw(z+7*s,yb+6*s,3.*s),screw(z-31*s,yb+6*s,3.*s),slot(z-1*s,yb+22*s,z+3*s,yb+22*s,2.*s)])
    g.ext(q((11.6,37.4),(12.2,43),(-15,43),(-14.4,37.4)),17.8*s,ch=.8,mat=m); g.ext(q((17.6,0),(16.4,10.4),(-10,10.4),(-45,9),(-45,0)),17.8*s,ch=1.,mat=m2)
    for x in(-6,6): g.box((x-3.4)*s,(x+3.4)*s,yb+9*s,yb+11.4*s,z-40*s,z-33*s,m,.6)
    y=yb+24*s; lens(g,z+2*s,y,17.2*s,13.4*s,(120,205,190)); return y
def riser(g,z,yb,h,s=1.):
    """도면 조준경의 받침(양옆 나사 둘)처럼 레일을 무는 높임대 → 윗면 높이"""
    q=lambda *P:[(z+a*s,yb+b) for a,b in P]
    g.ext(rnd(q((17,-5),(17,3),(12,h),(-40,h),(-45,3),(-45,-5)),1.2),15.4*s,ch=1.4,mat='X',dec=[screw(z+8*s,yb-.4,3.1*s),screw(z-35*s,yb-.4,3.1*s),slot(z-20*s,yb-1,z-8*s,yb-1,1.6)]); return yb+h
def dot_civ(g,z,yb,s=1.,body='W',acc='O'):
    """민수: 앞이 트인 오픈 도트 (얇은 아치 창 + 낮은 받침)"""
    g.ext(rnd([(z-24*s,yb),(z+13*s,yb),(z+13*s,yb+9*s),(z+4*s,yb+11*s),(z-18*s,yb+7*s),(z-24*s,yb+5*s)],1.4*s),14*s,ch=2.*s,mat=body,dec=[screw(z-15*s,yb+3.6*s,2.2*s),rect(z-3*s,yb+2*s,z+7*s,yb+6*s,c=(226,122,44),out=.6)])
    g.box(-4*s,4*s,yb+6*s,yb+10.5*s,z-19*s,z-11*s,'D',1.); g.box(13.4*s,17*s,yb+1.5*s,yb+7*s,z-10*s,z-3*s,acc,.8,both=True)
    def arch(w,h,c): return [(w,yb+8*s),(w,yb+h-c),(w-c*.45,yb+h-c*.32),(w-c,yb+h),(-w+c,yb+h),(-w+c*.45,yb+h-c*.32),(-w,yb+h-c),(-w,yb+8*s)]
    a,b=arch(16.4*s,36*s,10*s),arch(14*s,33.6*s,8.6*s)
    g.loft([(z+4*s,b),(z+3*s,a),(z+10*s,a),(z+9*s,b),(z+4*s,b)],'D',cap0=False,cap1=False)
    y=yb+21.6*s; lens(g,z+6*s,y,14*s,12*s,(212,176,70)); return y
def pop_sight(g,z,yb,s=1.,m='A',base=True):
    """경쟁 기업: 접혀 있다가 조준하면 일어서는 팝업 도트 · 축 = (z, yb+5)"""
    if base:
        g.ext(rnd([(z-30*s,yb),(z+12*s,yb),(z+12*s,yb+5*s),(z+7*s,yb+8*s),(z-6*s,yb+8*s),(z-9*s,yb+5*s),(z-30*s,yb+4*s)],1.2*s),13*s,ch=1.6*s,mat=m,dec=[screw(z-22*s,yb+2.4*s,1.9*s)])
    for sx in(-1,1): g.cyl((sx*13*s,yb+5*s,z),(sx*16.5*s,yb+5*s,z),4.2*s,'R',8)
    def F(w,h,c,y0=6.): return [(w,yb+(y0+c*.6)*s),(w,yb+h-c),(w-c,yb+h),(-w+c,yb+h),(-w,yb+h-c),(-w,yb+(y0+c*.6)*s),(-w+c*.7,yb+y0*s),(w-c*.7,yb+y0*s)]
    a,b=F(15.6*s,36*s,6*s,3.),F(12.8*s,32.6*s,4.6*s,8.4)
    with g.at(None,'pop:Pop'):
        g.loft([(z-2*s,b),(z-2.6*s,a),(z+3*s,a),(z+2.4*s,b),(z-2*s,b)],'E',cap0=False,cap1=False); g.box(-8*s,8*s,yb+35*s,yb+38*s,z-2*s,z+2.6*s,'R',.6)
        y=yb+20.6*s; lens(g,z,y,12.8*s,12.*s,(240,120,96))
    return y,[0,yb+5*s,z]
def ring_(x0,x1,c,r): return [(x0,c-r),(x1,c-r),(x1,c+r),(x0,c+r)]
def cylpart(g,x0,x1,c,r,n=5,k=1.,**kw): return g.part_(g.P(ring_(x0,x1,c,r)),cyw(c,r,n,k),ch=0,**kw)
