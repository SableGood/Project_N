# 계열 색 맞추기: 군용 = 건메탈(브루트 · 배러지 도면의 회색) · 경쟁 기업 = 슬레이트(버너 · 릴레이 · 살보)
import cv2,numpy as np
def go(n,b):
    f=b.astype(np.float32); L=f@np.float32([.114,.587,.299]); h=cv2.cvtColor(b,cv2.COLOR_BGR2HSV); H,S=h[...,0].astype(int),h[...,1].astype(int)
    if n in('breaker','lancer'):
        X=[0,30,60,80,100,125,150,175,205,255]; Y=[0,30,58,76,98,136,164,194,220,248]   # 올리브 몸통 ~135-150 → 138-148, 밝은 모서리는 더 밝게
        L2=np.interp(L,X,Y).astype(np.float32); cold=np.float32([1.055,1.008,.965]); warm=np.float32([.985,1.002,1.0]); t=np.clip((L-78)/40,0,1)[...,None]
        ol=np.clip((np.clip(1-np.abs(H-30)/18.,0,1)*3),0,1)*np.clip((S-14)/18.,0,1); ol=cv2.GaussianBlur(ol.astype(np.float32),(0,0),1.5)[...,None]
        a=L2[...,None]*(cold*t+warm*(1-t)); g=(L[...,None]+(f-L[...,None])*.62)*np.float32([1.025,1.,.985]); return np.clip(a*ol+g*(1-ol),0,255).astype(np.uint8)
    red=((H<=9)|(H>=172))&(S>70); r=cv2.GaussianBlur(red.astype(np.float32),(0,0),1.2)[...,None]
    X=[0,30,60,85,110,150,180,215,255]; Y=[0,27,47,65,82,118,146,184,225]; L2=np.interp(L,X,Y).astype(np.float32)[...,None]; ch=(f-L[...,None])*.62*(L2/np.maximum(L[...,None],1)); g=L2+ch+np.float32([1.5,0,-1.])
    lr=L[...,None]; q=lr+(f-lr)*1.32+np.float32([-4,-6,10]); return np.clip(q*r+g*(1-r),0,255).astype(np.uint8)
