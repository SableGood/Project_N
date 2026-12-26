from lib2 import *
def salvo():
    g=Gun('n11_salvo'); CY=46; S=lambda a,c=20:octa(64-a,64-a,(c,c),0,CY,(c,c))
    rl=Dec('a',lambda u,v:((u>=54)&(u<=62),np.where(((u>=56)&(u<=60))[:,None],A(*RED),-.45),np.where(((u>=56)&(u<=60))[:,None],A(*RED)*.72,0.),False))
    B=[led(76,CY+26,94,CY+31,RED),led(76,CY-30,94,CY-25,RED),rl,rect(112,CY-34,146,CY-22,c=(52,58,68),out=.65)]+[line((x,CY-32),(x,CY-24),k=1.6,hi=1.) for x in(118,126,132)]+[screw(x,CY+y,3) for x in(188,216,320) for y in(-34,34)]+[line((24,CY+42),(196,CY+42),k=.8),rect(236,-16,300,2,k=.9,out=.62,pl='t')]
    FR=[led(470,CY+26,492,CY+31,RED),led(470,CY-32,492,CY-27,RED),line((344,CY-26),(354,CY-20),(520,CY-20),k=.68),line((344,-40),(520,-40),pl='t',k=.8),line((344,40),(520,40),pl='t',k=.8)]
    g.loft([(20,S(3)),(24,S(0)),(196,S(0)),(202,S(2.5)),(204,S(2.5)),(208,S(0)),(330,S(0)),(336.6,S(3))],'Q',cap0=False,cap1=False,dec=B)
    g.loft([(336,S(3)),(336.6,S(3))],'P',cap0=False,dec=[rect(-42,CY-42,42,CY+42,k=.7,out=.7,pl='f')]+[screw(a,b,3.4,pl='f') for a in(-50,50) for b in(CY-34,CY+34)])
    g.loft([(-6,S(14)),(0,S(6,18)),(16,S(4,19)),(22,S(4,19))],'P',cap1=False,dec=[band(8,10,k=.6,out=0),rect(-34,CY-34,34,CY+34,k=.8,out=.6,pl='r'),line((-34,CY),(34,CY),pl='r',k=.6),led(-14,CY+42,14,CY+45,RED,pl='r')]+[screw(a,b,3.4,pl='r') for a in(-42,42) for b in(CY-42,CY+42)])
    ty=CY+64; by=CY-64
    # 앞 묶음 = 갈아 끼우는 발사관 (재장전 때 통째로 앞으로)
    with g.at(part='mag'):
        g.loft([(337.2,S(3)),(342,S(0)),(520,S(0)),(526,S(3))],'Q',cap0=True,cap1=False,dec=FR)
        g.loft([(518,S(2)),(524,S(-3.5,21)),(548,S(-3.5,21)),(556,S(3,20)),(556,S(9,18)),(546,S(10,18))],'P',cap0=False,cap1=False,dec=[line((536,CY-40),(536,CY+40),k=.75)])
        hs=[(x,CY+y) for x in(-33,0,33) for y in(-33,0,33)]; face=S(10,18)
        g.loft([(545.5,face),(546,face)],'Q',cap0=False,cap1=True,dec=[dot(a,b,14.5,c=(26,29,36),pl='f') for a,b in hs])
        for a,b in hs: g.rev([(545.8,13.2),(545.8,15.4),(551,15.4),(552,13.6),(546.2,13.2)],'P',10,(a,b),cap0=False,cap1=False); g.rev([(546.4,10),(547.6,7.5)],'K',8,(a,b),cap0=False,cap1=True,dec=[dot(a,b,3.4,c=(128,50,48),pl='f',lip=1.)])
        post(g,500,ty+17,ty,'P')
    g.ext(rnd([(262,ty-1),(320,ty-1),(312,ty+7),(270,ty+7)],1),13,ch=2,mat='P'); ring(g,290,ty+24,ty+6,'K',13,9,9)
    # 아래 받침 · 손잡이 · 고리
    g.ext(rnd([(150,by+4),(334,by+4),(328,by-10),(160,by-10)],1),22,ch=3,mat='P',dec=[led(196,by-7,216,by-4.5,RED),line((250,by-10),(250,by+4),k=.6)])
    grip(g,206,by-6,by-116,2,'Q',w=17,d=22); trig(g,256,by-12,'R',h=27,w=5); g.ext([(226,by-8),(304,by-8),(302,by-20),(288,by-42),(246,by-42),(228,by-26)],8,ch=1.4,mat='P',holes=[[(234,by-13),(296,by-13),(283,by-36),(248,by-36),(234,by-24)]])
    g.ext(rnd([(352,by-6),(318,by-6),(314,by-20),(278,by-112),(266,by-118),(214,by-104),(184,by-112),(182,by-122),(206,by-126),(268,by-140,6),(292,by-134,6),(344,by-22,3)],0),14,ch=3,mat='P',dec=[led(326,by-20,334,by-16,RED),screw(278,by-128,3),line((298,by-92),(330,by-26),k=.72),line((226,by-122),(230,by-108),k=.6)])
    finish(g,OUT,MATS,dict(muzzle=[0,CY,558],style='cell',grip=[0,by-28,202],mp=[-30,CY-66,430],md=[0,0,1.],hold=[20,-35,20],hl=[-4,by-44,330],sight=[0,ty+24,290],eye=.13))
if __name__=='__main__': salvo()
