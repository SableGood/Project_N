from g_rivet import *
def rail(g,z0,z1,y,hw=10,h=8,step=11,mat='K',slope=0.):
    """홈 파인 윗레일: 바닥판 + 이"""
    g.ext([(z0,y),(z1,y),(z1,y+h*.45),(z0,y+h*.45)],hw*.72,ch=.0001,dp=.01,mat=mat)
    p=[(z0,y+h*.4)]; n=int((z1-z0)/step); st=(z1-z0)/n; p=[(z0,y+h*.4),(z1,y+h*.4)]
    for i in range(n-1,-1,-1):
        a=z0+i*st; p+=[(a+st*.80,y+h*.4) if i<n-1 else None,(a+st*.80,y+h),(a+st*.20,y+h),(a+st*.20,y+h*.4) if i>0 else None]
    q=[(z0,y+h*.4),(z1-st*.2,y+h*.4)]+[x for x in p[2:] if x is not None][0:]
    out=[]; 
    for x in q:
        if not out or abs(out[-1][0]-x[0])+abs(out[-1][1]-x[1])>1e-6: out.append(x)
    # 첫 점과 겹치면 뺌
    if abs(out[0][0]-out[-1][0])<1e-6 and abs(out[0][1]-out[-1][1])<1e-6: out.pop()
    # 이마다 상자로 (단순 · 겹침 없음)
    for i in range(n):
        a=z0+(i+.18)*st; b=z0+(i+.82)*st; w=hw; g.loft([(a,[(w*.8,y+h*.4),(w,y+h*.72),(w*.82,y+h),(-w*.82,y+h),(-w,y+h*.72),(-w*.8,y+h*.4)]),(b,[(w*.8,y+h*.4),(w,y+h*.72),(w*.82,y+h),(-w*.82,y+h),(-w,y+h*.72),(-w*.8,y+h*.4)])],mat,cap0=True,cap1=True)
def ring(g,z,y,yb,mat='K',r=11,ri=7.6,th=8):
    """고리 가늠자: 구멍 가운데 (z, y) · yb = 받침 바닥"""
    n=10; g.rev([(z-th/2,ri),(z-th/2,r),(z+th/2,r),(z+th/2,ri),(z-th/2,ri)],mat,n,(0,y),cap0=False,cap1=False); g.ext(rnd([(z-th*1.3,yb),(z+th*1.5,yb),(z+th*.6,y-ri-1),(z-th*.6,y-ri-1)],0),7.5,ch=1.2,mat=mat,dec=[screw(z+1,yb+6,2.2)])
def post(g,z,y,yb,mat='K',dotc=None):
    """가늠쇠: 끝 높이 y"""
    g.ext([(z-14,yb),(z+13,yb),(z+7,y-5),(z+3,y),(z-3,y),(z-6,y-5)],2.6,ch=.7,mat=mat); g.ext([(z-18,yb-1),(z+18,yb-1),(z+15,yb+5),(z-15,yb+5)],8,ch=1.2,mat=mat)
    if dotc: g.box(-1.6,1.6,y-3.4,y+.4,z-3.6,z-2.6,dotc,.0001)
def holo(g,z,y,yb,mat='S',lens=(120,205,190),hw=19,hh=17,L=44):
    """상자 조준기: 창 가운데 (z,y) · 앞뒤가 뚫린 틀"""
    F=lambda a,b,e:octa(a,b,e,0,y)
    g.loft([(z-9,F(hw-5,hh-5,2)),(z-10,F(hw-1,hh-1,5)),(z-7,F(hw+1.5,hh+1.5,6)),(z+7,F(hw+1.5,hh+1.5,6)),(z+10,F(hw-1,hh-1,5)),(z+9,F(hw-5,hh-5,2)),(z-9,F(hw-5,hh-5,2))],mat,cap0=False,cap1=False)
    b=y-hh+2; g.ext(rnd([(z-L*.62,yb),(z+L*.42,yb),(z+L*.42,b-1),(z+9,b+3),(z-9,b+3),(z-L*.62,b-3)],3),hw-2,ch=2.2,mat=mat,dec=[screw(z-L*.4,yb+(b-yb)*.5,3.4),screw(z+L*.25,yb+(b-yb)*.5,2.6),slot(z-8,yb+(b-yb)*.5,z+2,yb+(b-yb)*.5,1.6)])
    g.ext([(z-L*.62+2,b-4),(z-8,b+1),(z-8,y+hh*.25),(z-L*.35,b+6)],x=(hw-4.5,hw-.5),ch=1,mat=mat,both=True)
    a,c=hw-4.9,hh-4.9; q=[(a,y-c),(a,y+c),(-a,y+c),(-a,y-c)]; g.add([dict(v=np.array([(u,v,z+3) for u,v in q]),n=A(0,0,1),t=np.array([[0,1,2],[0,2,3]]),rings=[4])],'K',kind=dict(kind='lens',col=[round(x/255,3) for x in lens],emi=.4))
def port(g,z0,z1,y0,y1,x,mat='K',bolt='S',yb=None,name='Bolt'):
    """배출구: 오른쪽만 · 어두운 구멍 + 움직이는 노리쇠"""
    g.ext(rnd([(z0,y0),(z1,y0),(z1,y1),(z0,y1)],3),x=(x-3,x+.35),ch=.0001,dp=.01,mat='Z',dec=[rect(z0,y1-2.2,z1,y1,k=.5),rect(z0,y0,z1,y0+2,c=(150,154,160))])
    with g.at(part='bolt:'+name): g.ext([(z0+22+3,y0+3),(z1-2,y0+3),(z1-2,y1-3),(z0+22+3,y1-3)],x=(x-3,x+.9),ch=.5,mat=bolt,dec=[line((z0+34,y0),(z0+34,y1)),line((z0+38,y0),(z0+38,y1))])
MATS.update(Z=Mat((24,26,31),edge=1.,noise=.03),V=Mat((128,132,136),edge=1.2,noise=.02),U=Mat((92,96,102),edge=1.26,noise=.03),X=Mat((60,64,71),edge=1.32,noise=.03),Q=Mat((74,82,95),edge=1.3,noise=.02),P=Mat((44,50,60),edge=1.42,noise=.04),I=Mat((224,214,184),edge=1.05,noise=.09),R=Mat((212,66,62),edge=1.12),N=Mat((132,138,147),edge=1.18,noise=.03),T=Mat((98,98,78),edge=1.2,noise=.07),Y=Mat((142,146,151),edge=1.18,noise=.02))
RED=(222,62,58)
