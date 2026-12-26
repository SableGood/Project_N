import sys; sys.path.insert(0,'.'); import cmp3 as C, view as V
from PIL import Image
V.O=C.V.O
def big(n,views,W=1500,H=900,o='/tmp/big.png'):
    m,j=V.load(n); im=Image.new('RGB',(W,H*len(views)))
    for i,(yaw,pit,z,cx) in enumerate(views):
        import numpy as np; q=m['P'].reshape(-1,3); lo,hi=q.min(0),q.max(0); c=(lo+hi)/2; c[2]=lo[2]+(hi[2]-lo[2])*cx; e=hi-lo; a=np.radians(abs(yaw)); ppm=W*.95/(e[2]*abs(np.sin(a))+e[0]*abs(np.cos(a)))*z; im.paste(V.shot(m,W,H,yaw,pit,ppm,c,2,(.3,.62,.72)),(0,i*H))
    im.save(o)
if __name__=='__main__': big(sys.argv[1],[tuple(float(x) for x in a.split(',')) for a in sys.argv[2:]])
