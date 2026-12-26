# 도면에 눈금(작업 px = 원본/3) 얹어 보기: python3 grid.py 이름 x0 y0 x1 y1 [배율] [간격] → /tmp/g.png
import sys,cv2,numpy as np
from refs import load
n=sys.argv[1]; x0,y0,x1,y1=map(int,sys.argv[2:6]); k=float(sys.argv[6]) if len(sys.argv)>6 else 5; st=int(sys.argv[7]) if len(sys.argv)>7 else 10; o=sys.argv[8] if len(sys.argv)>8 else '/tmp/g.png'
im,g=load(n); c=im[y0*3:y1*3,x0*3:x1*3]; c=cv2.resize(c,None,fx=k/3,fy=k/3,interpolation=cv2.INTER_CUBIC if k>3 else cv2.INTER_AREA)
for x in range((x0//st+1)*st,x1,st):
    X=int((x-x0)*k); b=x%(st*5)==0; q=c[:,X].astype(int); c[:,X]=np.clip(q*(.45 if b else .8)+np.array([60,0,120])*(.55 if b else .2),0,255)
    if b or st*k>=38: cv2.putText(c,str(x),(X+2,11),0,.38,(0,0,200),1,cv2.LINE_AA)
for y in range((y0//st+1)*st,y1,st):
    Y=int((y-y0)*k); b=y%(st*5)==0; q=c[Y].astype(int); c[Y]=np.clip(q*(.45 if b else .8)+np.array([60,0,120])*(.55 if b else .2),0,255)
    if b or st*k>=38: cv2.putText(c,str(y),(2,Y-2),0,.38,(0,0,200),1,cv2.LINE_AA)
cv2.imwrite(o,c); print(c.shape)
