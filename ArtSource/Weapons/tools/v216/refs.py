# 도면 읽기 (v216): 회색 바탕 3면도 → 총 마스크. 큰 옆 그림이 총구 오른쪽이면 좌우로 뒤집어 총구를 왼쪽으로 통일
import cv2,numpy as np
U='/mnt/user-data/uploads/'
F=dict(marker=('e8bd19fd',1),rail=('16af598e',0),rs8=('5996f303',0),k44=('78a34f64',1),tool=('e785b7f7',0),akm=('3b61afe8',1))
_c={}
def load(n):
    """원본 크기 그림(BGR) · 총 마스크(0/1)"""
    if n in _c: return _c[n]
    f,fl=F[n]; im=cv2.imread(U+f+'-image.png'); im=im[:,::-1].copy() if fl else im
    I=im.astype(int); V=I.max(2); S=V-I.min(2); bg=np.median(np.concatenate([I[:8].reshape(-1,3),I[-8:].reshape(-1,3)]),0)
    d=np.abs(I-bg).max(2); cand=(V>112)&(S<30); cand[:2]=cand[-2:]=True; cand[:,:2]=cand[:,-2:]=True
    cand=cv2.erode(cand.astype(np.uint8),np.ones((3,3),np.uint8)); k,lb,st,_=cv2.connectedComponentsWithStats(cand,connectivity=4); out=(lb==lb[0,0])
    for i in range(1,k):
        if i==lb[0,0] or st[i,4]<260: continue
        x,y,w,h,a=st[i]; m=lb[y:y+h,x:x+w]==i; c=np.median(I[y:y+h,x:x+w][m],0); s=I[y:y+h,x:x+w][m].std(0).max()
        if np.abs(c-bg).max()<9 and s<7: out[y:y+h,x:x+w][m]=True
    out=cv2.dilate(out.astype(np.uint8),np.ones((3,3),np.uint8)); g=1-out; g=cv2.morphologyEx(g,cv2.MORPH_OPEN,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(5,5))); k,lb,st,_=cv2.connectedComponentsWithStats(g)
    for i in range(1,k):
        if st[i,4]<6000: g[lb==i]=0
    _c[n]=(im,g); return _c[n]
if __name__=='__main__':
    ims=[]
    for n in F:
        im,g=load(n); o=im.copy(); o[g==0]=(200,60,200); k,lb,st,_=cv2.connectedComponentsWithStats(g); print(n,im.shape,[tuple(s[:4])+(s[4],) for s in st[1:]]); ims.append(cv2.resize(o,None,fx=.38,fy=.38,interpolation=cv2.INTER_AREA))
    cv2.imwrite('/tmp/rm.png',np.vstack([np.hstack(ims[i:i+2]) for i in(0,2,4)]))
