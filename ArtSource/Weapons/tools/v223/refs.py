# 도면 읽기 (v223): 남색 청사진 → 총 마스크 · 계열 색으로 다시 칠함(올리브 → 강철 회색) · 안쪽 작은 방아쇠울 지움. 좌표 = 도면 px, 저장은 3배
import cv2,numpy as np
U='/mnt/user-data/uploads/'; UP=3
F=dict(breaker='cee4f373',lancer='3cb94862',hornet='f8f02666')
# 총이 있는 칸: 옆 · 위 · 앞 · 뒤 (x0,y0,x1,y1)
BOX=dict(breaker=[(80,308,958,664),(80,146,958,254),(1090,66,1172,300),(1082,318,1160,552)],
 lancer=[(58,308,1043,602),(58,146,1043,224),(1138,84,1207,291),(1138,314,1207,524)],
 hornet=[(88,300,904,661),(88,158,904,258),(988,108,1086,459),(1158,108,1248,459)])
_c={}
def raw(n): return cv2.imread(U+F[n]+'-image.png')
def mask(b,n):
    h=cv2.cvtColor(b,cv2.COLOR_BGR2HSV).astype(int); H,S,V=h[...,0],h[...,1],h[...,2]
    bg=(H>=94)&(H<=112)&(S>105)&(V<135)&(V>26); dark=(V<=26); 
    k,lb,st,_=cv2.connectedComponentsWithStats(bg.astype(np.uint8),connectivity=4); out=np.zeros(bg.shape,np.uint8)
    for i in range(1,k):
        x,y,w,hh,a=st[i]
        if a<40*UP*UP: continue
        m=lb[y:y+hh,x:x+w]==i; s=np.median(S[y:y+hh,x:x+w][m]); v=np.median(V[y:y+hh,x:x+w][m])
        if a>200000 or (s>120 and v<110): out[y:y+hh,x:x+w][m]=1
    g=1-cv2.dilate(out,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(4,4))); g=cv2.morphologyEx(g,cv2.MORPH_OPEN,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(9,9)))
    q=np.zeros_like(g)
    for x0,y0,x1,y1 in BOX[n]:
        r=g[y0*UP:y1*UP,x0*UP:x1*UP]; k,lb,st,_=cv2.connectedComponentsWithStats(r); i=1+np.argmax(st[1:,4]); q[y0*UP:y1*UP,x0*UP:x1*UP]=(lb==i)
    return q
def load0(n):
    im=raw(n); b=cv2.resize(im,None,fx=UP,fy=UP,interpolation=cv2.INTER_CUBIC); return b,mask(b,n)
def recolor(n,b):
    import recol; return recol.go(n,b)
CUT={}; FIX={}
def load(n):
    if n in _c: return _c[n]
    b,g=load0(n)
    import edits; b,g=edits.go(n,b,g); b=recolor(n,b); _c[n]=(b,g); return _c[n]
if __name__=='__main__':
    ims=[]
    for n in F:
        b,g=load0(n); o=b.copy(); o[g==0]=(200,60,200); cv2.imwrite(f'/tmp/m_{n}.png',cv2.resize(o,None,fx=.45,fy=.45,interpolation=cv2.INTER_AREA))
