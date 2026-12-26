import sys; sys.path[:0]=['/home/claude/work216','/home/claude/work211/kit']
import cmp3 as C, view as V, old, refs, numpy as np, cv2
from PIL import Image,ImageDraw,ImageFont
F=lambda s:ImageFont.truetype('/home/claude/pn/Assets/Resources/Fonts/Galmuri14.ttf',s)
L=[('k44','카빈','WP01_k44'),('rs8','회전샷건','WP02_rs8'),('rail','레일건','WP03_rail'),('tool','절단기','WP04_tool'),('marker','플레어','WP05_marker'),('akm','AKM','WP06_akm_v2')]
W,H,HD=760,330,46; o=Image.new('RGB',(W*3+20,(H+4)*6+HD),(18,20,26)); d=ImageDraw.Draw(o)
for i,t in enumerate(('지금까지의 모델','보내 주신 도면','새 모델 (같은 방향)')): d.text((16+i*(W+10),11),t,font=F(28),fill=(236,230,214))
def fit(im,w,h): k=min(w/im.width,h/im.height); return im.resize((int(im.width*k),int(im.height*k)),Image.LANCZOS)
for r,(n,nm,on) in enumerate(L):
    y=HD+r*(H+4); q,X0,Y0,S,mn,b,t=C.SP[n]; m,_=V.load(q); mo,_=old.load(on)
    if n=='tool': 
        pass
    im,_=refs.load(n); x,yy,w,h=t; c=im[yy:yy+h,x:x+w,::-1]; c=c[:,::-1] if mn>0 else c; c=fit(Image.fromarray(c.copy()),W,H); bg=tuple(int(v) for v in np.array(c)[3,3]); d.rectangle((W+10,y,W*2+10,y+H),fill=bg); o.paste(c,(W+10+(W-c.width)//2,y+(H-c.height)//2))
    z={'tool':.98,'marker':.98}.get(n,1.); z={'k44':1.28,'akm':1.24,'rs8':1.24,'rail':1.2}.get(n,1.12); o.paste(C.three(mo,W,H,-48,16,z*(.94 if n=='tool' else 1)),(0,y)); o.paste(C.three(m,W,H,-48,16,z),(W*2+20,y)); d.text((14,y+8),nm,font=F(28),fill=(236,230,214))
o.save('/mnt/user-data/outputs/기존총_여섯_비교.png'); print(o.size)
