# 도면에서 총만 떼어 내기 2: 바깥에서 물 붓듯 배경을 지우고(검은 테두리에서 멈춤), 안쪽 구멍은 배경색인 곳만
import cv2,numpy as np
import bp
from bp import load,F
BOX={'deadeye':[(100,305,790,715),(100,128,785,256)],'rivet':[(78,400,880,730),(78,180,880,305)],'torch':[(265,362,1085,668),(265,138,1085,275)],'brute':[(70,355,1016,722),(70,178,1016,290)],'duck':[(255,368,1092,676),(255,118,1092,306)],'barrage':[(92,412,952,700),(92,150,952,325)],'burner':[(302,362,1042,690),(302,155,1042,302)],'salvo':[(370,355,992,672),(370,148,992,292)],'relay':[(98,146,992,460),(98,540,992,655)]}
_s={}
def gun(n,UP=3):
    """UP배 크기의 총 마스크 (옆·위·앞·뒤 모두)"""
    if n in _s: return _s[n]
    im,_=load(n); b=cv2.resize(im,None,fx=UP,fy=UP,interpolation=cv2.INTER_CUBIC); h=cv2.cvtColor(b,cv2.COLOR_BGR2HSV).astype(int); H,S,V=h[...,0],h[...,1],h[...,2]
    bg=(H>=96)&(H<=120)&(S>88)&(V<150)&(V>30); dark=(V<=40); bg=bg&~cv2.dilate(dark.astype(np.uint8),np.ones((2,2),np.uint8)).astype(bool)
    k,lb,st,ce=cv2.connectedComponentsWithStats(bg.astype(np.uint8),connectivity=4); out=np.zeros(bg.shape,np.uint8); med=[None]*k
    big=st[:,4]>25*UP*UP; big[0]=False
    for i in np.nonzero(big)[0]:
        x,y,w,hh,a=st[i]; m=lb[y:y+hh,x:x+w]==i; s=np.median(S[y:y+hh,x:x+w][m]); v=np.median(V[y:y+hh,x:x+w][m])
        if a>200000 or (s>118 and v<104): out[y:y+hh,x:x+w][m]=1
    g=1-cv2.dilate(out,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(4,4))); g=cv2.morphologyEx(g,cv2.MORPH_OPEN,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(7,7))); _s[n]=g; return g
if __name__=='__main__':
    ims=[]
    for n in F:
        im,_=load(n); b=cv2.resize(im,None,fx=2,fy=2); g=cv2.resize(gun(n),(b.shape[1],b.shape[0]),interpolation=cv2.INTER_NEAREST); o=b.copy(); o[g==0]=(200,60,200)
        x0,y0,x1,y1=BOX[n][0]; X0,Y0,X1,Y1=BOX[n][1]; s=o[2*min(y0,Y0):2*max(y1,Y1),2*min(x0,X0):2*max(x1,X1)]; ims.append(s)
    for k in range(3):
        q=ims[k*3:k*3+3]; W=max(i.shape[1] for i in q); H=max(i.shape[0] for i in q); c=np.zeros((H,W*3,3),np.uint8)
        for j,i in enumerate(q): c[:i.shape[0],j*W:j*W+i.shape[1]]=i
        cv2.imwrite(f'/tmp/mk{k}.png',cv2.resize(c,None,fx=.5,fy=.5,interpolation=cv2.INTER_AREA))
