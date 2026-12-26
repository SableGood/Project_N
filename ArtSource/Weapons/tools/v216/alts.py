# 반대쪽 옆 그림을 큰 옆 그림 자리(원본 px)에 맞춰 폄 → kit3의 alt (좌우 그림 따로)
import cv2,numpy as np,refs
from scipy import ndimage as ndi
def comp(n,box):
    im,g=refs.load(n); x,y,w,h=box; k,lb,st,_=cv2.connectedComponentsWithStats(g); i=1+np.argmin([abs(s[0]-x)+abs(s[1]-y) for s in st[1:]]); m=np.zeros_like(g); m[lb==i]=1; return im,m,st[i]
def akm():
    im,m0,b0=comp('akm',(299,149,0,0)); _,m1,b1=comp('akm',(1253,1009,0,0)); H,W=m0.shape
    sx=-(b1[2])/(b0[2]); sy=b1[3]/b0[3]; M=np.float32([[sx,0,b1[0]+b1[2]-sx*b0[0]],[0,sy,b1[1]-sy*b0[1]]])   # 큰 그림 px → 작은 그림 px
    f=lambda m:cv2.GaussianBlur(m.astype(np.float32),(0,0),6)
    a=f(m0); L=cv2.cvtColor(im,cv2.COLOR_BGR2GRAY).astype(np.float32)/255
    cc,M=cv2.findTransformECC(a,f(m1),M,cv2.MOTION_AFFINE,(cv2.TERM_CRITERIA_EPS|cv2.TERM_CRITERIA_COUNT,80,1e-5),None,5); print('akm ECC',cc,M.round(4))
    Q=[(14,27),(120,130),(258,247),(355,336),(590,573),(686,666),(800,798),(918,916),(1063,1063),(1222,1218),(1290,1296),(1660,1657)]; q=np.array(Q)/.7+280; X=np.arange(W); xx=np.interp(X,q[:,0],q[:,1],left=None,right=None); YY,XX=np.meshgrid(np.arange(H),xx,indexing='ij')
    o=cv2.remap(im,np.float32(M[0,0]*XX+M[0,1]*YY+M[0,2]),np.float32(M[1,0]*XX+M[1,1]*YY+M[1,2]),cv2.INTER_CUBIC,borderMode=cv2.BORDER_REPLICATE); return o,m0
def k44():
    im,_=refs.load('k44'); z=lambda x,y:(80+x/1.5,740+y/1.5)
    P=[((616,133),(433,364)),((596,146),(478,420)),((443,133),(795,498)),((521,196),(612,641)),((444,183),(783,668)),((575,190),(525,580)),((620,127),(437,342)),((436,127),(787,457)),((436,82),(831,300)),((560,82),(545,215))]
    a=np.float32([p[0] for p in P])*3; b=np.float32([z(*p[1]) for p in P]); Hm,_=cv2.findHomography(a,b,0); e=cv2.perspectiveTransform(a[None],Hm)[0]-b; print('k44 오차 px',np.hypot(*e.T).round(1)); H,W=im.shape[:2]
    o=cv2.warpPerspective(im,Hm,(W,H),flags=cv2.INTER_CUBIC|cv2.WARP_INVERSE_MAP); o0=o.copy()
    for x in range(432*3,456*3): o[70*3:137*3,x]=o0[70*3:137*3,int(np.interp(x,[432*3,456*3],[450.6*3,456*3]))]   # 앞 덮개에 가린 앞쪽 = 옆 칸을 늘임
    o[70*3:85*3,434*3:568*3]=o[85*3:87*3,434*3:568*3].mean(0,keepdims=True)   # 조준기에 가린 윗줄
    # 조준기 왼쪽 면
    q=np.float32([(498,27),(533,27),(541.6,77),(470,77)])*3; r=np.float32([z(*v) for v in((668,46),(580,27),(549,204),(718,259))]); h2=cv2.getPerspectiveTransform(q,r); t=cv2.warpPerspective(im,h2,(W,H),flags=cv2.INTER_CUBIC|cv2.WARP_INVERSE_MAP); mk=np.zeros((H,W),np.uint8); cv2.fillPoly(mk,[(np.array([(497,24),(534.6,24),(534.6,46),(542,52),(542,78),(470,78),(470,72),(494,47)])*3).astype(int)],1); o[mk>0]=t[mk>0]
    return o,refs.load('k44')[1]
if __name__=='__main__':
    o,m=akm(); im,m0=refs.load('akm'); c=lambda q:cv2.resize(q[130:940,280:2680],None,fx=.7,fy=.7,interpolation=cv2.INTER_AREA); v=o.copy(); e=cv2.Canny(m0*255,50,100); v[e>0]=(0,0,255); cv2.imwrite('/tmp/alt_a.png',np.vstack([c(im),c(v)]))
    o,_=k44(); im,m0=refs.load('k44'); v=o.copy(); e=cv2.Canny(m0*255,50,100); v[e>0]=(0,0,255); c=lambda q:q[60:640,1250:2000]; cv2.imwrite('/tmp/alt_k.png',np.vstack([c(im),c(v)]))
