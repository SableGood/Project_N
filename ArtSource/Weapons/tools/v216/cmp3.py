import sys; sys.path.insert(1,'/home/claude/work211/kit')
import view as V, numpy as np, cv2, refs
from PIL import Image,ImageOps
V.O='/home/claude/work216/out/'
# 이름: 모델 · X0 · Y0 · S · 주된 쪽(+1 오른쪽) · 큰 옆 그림 칸(작업 px) · 비스듬한 그림 칸(원본 px, 뒤집힌 그림) · 비스듬한 쪽
SP=dict(k44=('w01_k44',884.5,111.3,660/784.9,1,(92,16,892,312),(80,740,1150,730)),akm=('w06_akm',886,103.3,750/786.4,1,(92,42,892,316),(70,880,1000,580)),rs8=('w02_rs8',849,99,701/768,-1,(72,14,858,252),(1510,770,1180,540)),rail=('w03_rail',858.5,129.5,866/799.5,-1,(50,38,868,276),(1570,860,1110,620)),tool=('w04_tool',603,80.6,.66,-1,(280,18,612,364),(1865,530,760,950)),marker=('w05_marker',837,312,.69,1,(502,240,846,500),(200,680,900,780)))
def side(m,n,k=2,sun=(.75,.62,.25)):
    nm,X0,Y0,S,mn,b,_=SP[n]; W,H=int((b[2]-b[0])*k),int((b[3]-b[1])*k); ppm=k/S*1000; c=(0,(Y0-(b[1]+b[3])/2)*S/1000,(X0-(b[0]+b[2])/2)*S/1000)
    im=V.shot(m,W,H,90 if mn>0 else -90,0,ppm,c,2,(sun[0]*mn,sun[1],sun[2])); return ImageOps.mirror(im) if mn>0 else im
def three(m,W,H,yaw=-52,pit=16,z=1.,sun=(.3,.62,.72)):
    q=m['P'].reshape(-1,3); lo,hi=q.min(0),q.max(0); c=(lo+hi)/2; e=(hi-lo); a=np.radians(abs(yaw)); ppm=min(W*.95/(e[2]*abs(np.sin(a))+e[0]*abs(np.cos(a))),H*.93/(e[1]*1.02+e[2]*abs(np.cos(a))*np.sin(np.radians(pit))))*z; return V.shot(m,W,H,yaw,pit,ppm,c,3,sun)
def run(n,k=1.9):
    nm,X0,Y0,S,mn,b,t=SP[n]; m,j=V.load(nm); a=side(m,n,k); im,g=refs.load(n); r=Image.fromarray(im[b[1]*3:b[3]*3,b[0]*3:b[2]*3,::-1]).resize(a.size,Image.LANCZOS)
    A=np.array(a).astype(int); ma=(abs(A-A[2,2]).sum(2)>14); G=cv2.resize(g[b[1]*3:b[3]*3,b[0]*3:b[2]*3],a.size,interpolation=cv2.INTER_NEAREST); lb=cv2.connectedComponents(G)[1]; big=np.argmax(np.bincount(lb.ravel())[1:])+1; G=lb==big; ov=(ma&G).sum()/(ma|G).sum(); print(n,'윤곽 겹침 %.3f'%ov); d=np.zeros((*G.shape,3),np.uint8); d[ma&G]=(90,90,90); d[ma&~G]=(255,80,60); d[G&~ma]=(60,160,255); Image.fromarray(d).save(f'/tmp/d_{n}.png')
    x,y,w,h=t; q=im[y:y+h,x:x+w,::-1]; q=q[:,::-1] if mn>0 else q; w2=a.width//2; r3=Image.fromarray(q.copy()).resize((w2,int(h*w2/w)),Image.LANCZOS); h2=r3.height; a3=three(m,w2,h2)
    o=Image.new('RGB',(a.width*2,a.height+h2*1+h2)); o.paste(r,(0,0)); o.paste(a,(a.width,0)); o.paste(r3,(0,a.height)); o.paste(a3,(w2,a.height)); o.paste(three(m,w2,h2,-128,20),(a.width,a.height)); o.paste(three(m,w2,h2,128,24),(a.width+w2,a.height))
    # 반대쪽 옆 · 위
    s2=Image.fromarray(np.array(V.shot(m,a.width,h2,-90 if mn>0 else 90,0,k/S*1000*.92,((m['P'].reshape(-1,3).min(0)+m['P'].reshape(-1,3).max(0))/2),2,(-.75*mn,.62,.25)))); o.paste(s2,(0,a.height+h2)); o.paste(V.shot(m,a.width,h2,-90,75,k/S*1000*.92,((m['P'].reshape(-1,3).min(0)+m['P'].reshape(-1,3).max(0))/2),2,(-.3,.9,.2)),(a.width,a.height+h2)); o.save(f'/tmp/q_{n}.png'); return o.size
if __name__=='__main__':
    for n in sys.argv[1:]: print(run(n))
