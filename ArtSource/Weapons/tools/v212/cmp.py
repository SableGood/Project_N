# 모델을 도면과 같은 쪽·같은 크기로 그려 겹쳐 봄
import sys; import view as V, numpy as np, cv2, bp, bp2, importlib
from PIL import Image
V.O='/home/claude/work211/out/'
SP=dict(brute=('n06_brute',1010,449.5,790/935,234.5),deadeye=('n16_deadeye',690,376,.47,191.5),rivet=('n15_rivet',868,490,.8,244),torch=('n04_torch',1073,483,.885,206),duck=('n07_duckbill',1085,434,.93,213),barrage=('n12_barrage',946,482,1.035,211),burner=('n10_burner',1037,460,1.02,219),salvo=('n11_salvo',985,446,.915,220),relay=('n13_relay',985,242,.853,597))
def ortho(m,X0,Y0,S,box,top=None,k=2):
    x0,y0,x1,y1=box; W,H=(x1-x0)*k,(y1-y0)*k; ppm=k/S*1000; cx,cy=(x0+x1)/2,(y0+y1)/2
    if top is None: c=(0,(Y0-cy)*S/1000,(X0-cx)*S/1000); return V.shot(m,W,H,-90,0,ppm,c,2,(-.55,.75,.3))
    c=((top-cy)*S/1000,0,(X0-cx)*S/1000); return V.shot(m,W,H,-90,89.99,ppm,c,2,(-.2,.9,.2))
def run(n,k=2):
    nm,X0,Y0,S,tp=SP[n]; m,j=V.load(nm); b=bp2.BOX[n][0]; a=ortho(m,X0,Y0,S,b,k=k); im,_=bp.load(n); r=Image.fromarray(im[b[1]:b[3],b[0]:b[2],::-1]).resize(a.size,Image.LANCZOS)
    t=bp2.BOX[n][1]; at=ortho(m,X0,Y0,S,t,tp,k); rt=Image.fromarray(im[t[1]:t[3],t[0]:t[2],::-1]).resize(at.size,Image.LANCZOS)
    W=max(a.width,at.width); o=Image.new('RGB',(W*1,a.height*2+at.height*2+20)); y=0
    for q in(r,a,rt,at): o.paste(q,(0,y)); y+=q.height+5
    o.save(f'/tmp/c_{n}.png')
    # 윤곽 겹침 정도
    A=np.array(a).astype(int); bgc=A[2,2]; ma=(abs(A-bgc).sum(2)>14); g=cv2.resize(bp2.gun(n)[b[1]*3:b[3]*3,b[0]*3:b[2]*3],a.size,interpolation=cv2.INTER_NEAREST)>0; lb=cv2.connectedComponents(g.astype(np.uint8))[1]; big=np.argmax(np.bincount(lb.ravel())[1:])+1; g=(lb==big); print(n,'윤곽 겹침 %.3f'%((ma&g).sum()/(ma|g).sum())); d=np.zeros((*g.shape,3),np.uint8); d[ma&g]=(90,90,90); d[ma&~g]=(255,80,60); d[g&~ma]=(60,160,255); Image.fromarray(d).save(f'/tmp/d_{n}.png'); return o.size
if __name__=='__main__':
    for n in sys.argv[1:]: run(n); V.sheet(SP[n][0],f'/tmp/s_{n}.png'); a=Image.open(f'/tmp/c_{n}.png'); b=Image.open(f'/tmp/s_{n}.png'); H=a.height; b=b.crop((0,0,b.width,b.height)); o=Image.new('RGB',(a.width+b.width,max(H,b.height))); o.paste(a,(0,0)); o.paste(b,(a.width,0)); o.save(f'/tmp/q_{n}.png')
