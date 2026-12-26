# 도면 읽기: 안내선 지우기 · 총 모양 따기
import cv2,numpy as np
U='/mnt/user-data/uploads/'; F={'burner':'396467db','salvo':'51fb3fe6','relay':'3f76697a','torch':'f8a8fe6d','rivet':'500ce5e2','deadeye':'3c15e91a','barrage':'b6930140','duck':'5a71f06f','brute':'9b3538ba'}
L={'deadeye':[[(145,475),(169,525)],[(465,580),(436,607),(425,607)],[(495,497),(504,535),(520,592),(530,592)],[(716,532),(759,487),(768,487)],[(648,365),(670,324),(680,324)],[(459,241),(470,285)],[(235,331),(252,283)]],
'torch':[[(366,467),(403,411),(433,467)],[(462,467),(486,384)],[(661,391),(692,357)],[(836,430),(866,382)],[(277,503),(295,568)],[(503,603),(466,627)],[(742,647),(760,688)],[(984,573),(1010,612)],[(893,617),(918,653)]],
'duck':[[(294,384),(320,345)],[(704,387),(753,340)],[(812,436),(867,385)],[(297,497),(323,544)],[(477,512),(455,594)],[(630,610),(562,650)],[(953,511),(970,589)],[(835,642),(860,667)]],
'barrage':[[(252,440),(243,408)],[(385,440),(408,386)],[(682,437),(712,370)],[(243,569),(218,600)],[(430,627),(390,653)],[(825,607),(847,634)],[(740,686),(757,695)]],
'burner':[[(555,426),(523,372)],[(732,383),(755,359)],[(733,481),(822,393)],[(535,482),(488,595)],[(554,612),(502,642)],[(943,560),(970,626)],[(845,630),(877,676)]],
'salvo':[[(907,502),(940,551)],[(707,543),(818,584)],[(625,585),(592,613)],[(177,407),(222,331)],[(243,450),(265,436)],[(218,508),(253,551)],[(1169,416),(1110,331)]]}
_c={}
def load(n):
    if n in _c: return _c[n]
    im=cv2.imread(U+F[n]+'-image.png'); m=np.zeros(im.shape[:2],np.uint8)
    for ln in L.get(n,[]):
        for a,b in zip(ln[:-1],ln[1:]): cv2.line(m,a,b,255,4)
        cv2.circle(m,ln[0],6,255,-1)
    if m.any(): im=cv2.inpaint(im,m,4,cv2.INPAINT_TELEA)
    h=cv2.cvtColor(im,cv2.COLOR_BGR2HSV).astype(int); H,S,V=h[...,0],h[...,1],h[...,2]
    bg=(H>95)&(H<118)&(S>95)&(V<118)
    _c[n]=(im,(~bg).astype(np.uint8)); return _c[n]
def mask(n,box,op=3,cl=0,minhole=60):
    im,m=load(n); x0,y0,x1,y1=box; q=np.zeros_like(m); q[y0:y1,x0:x1]=m[y0:y1,x0:x1]
    q=cv2.morphologyEx(q,cv2.MORPH_OPEN,np.ones((op,op),np.uint8)); 
    if cl: q=cv2.morphologyEx(q,cv2.MORPH_CLOSE,np.ones((cl,cl),np.uint8))
    k,lb,st,_=cv2.connectedComponentsWithStats(q); i=1+np.argmax(st[1:,4]); q=(lb==i).astype(np.uint8)
    k,lb,st,_=cv2.connectedComponentsWithStats(1-q)
    for j in range(1,k):
        if st[j,4]<minhole: q[lb==j]=1
    return q
if __name__=='__main__':
    B={'deadeye':(100,305,790,715),'rivet':(78,400,880,730),'torch':(265,362,1085,668),'brute':(70,355,1016,722),'duck':(255,368,1092,676),'barrage':(92,412,952,700),'burner':(302,362,1042,690),'salvo':(370,355,992,672),'relay':(98,146,992,460)}
    T={'deadeye':(100,128,785,256),'rivet':(78,180,880,305),'torch':(265,138,1085,275),'brute':(70,178,1016,290),'duck':(255,118,1092,306),'barrage':(92,150,952,325),'burner':(302,155,1042,302),'salvo':(370,148,992,292),'relay':(98,540,992,655)}
    for n in F:
        im,_=load(n); o=im.copy()
        for b in(B[n],T[n]):
            q=mask(n,b); c,_=cv2.findContours(q,cv2.RETR_CCOMP,cv2.CHAIN_APPROX_NONE); cv2.drawContours(o,c,-1,(0,255,255),1)
        x0,y0,x1,y1=B[n]; X0,Y0,X1,Y1=T[n]; s=o[min(y0,Y0):max(y1,Y1),min(x0,X0):max(x1,X1)]; cv2.imwrite(f'/tmp/m_{n}.png',s); print(n,s.shape)
