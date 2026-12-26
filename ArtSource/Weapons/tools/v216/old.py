import sys; sys.path.insert(0,'/home/claude/work211/kit')
import json,numpy as np, view as V, lib
from view import lin,rd
from PIL import Image
D='/mnt/user-data/uploads/Project_N/Assets/Resources/Weapons/'
GT={'metal':('Player/spacesuit_metal_white_64x64.png',.2),'heat':('Player/spacesuit_metal_white_64x64.png',.2),'poly':('Player/spacesuit_silicone_white_64x64.png',.2)}
def load(n):
    j=json.load(open(D+n+'.json')); spp=np.array(j.get('spp') or (0,0,0),float); W=dict(P=[],N=[],U=[],T=[],C=[],E=[],D=[])
    for p,o in [(j['body'],0)]+([(j['mag'],0)] if j.get('mag') else [])+[(q,0) for q in (j.get('parts') or [])]:
        v=np.array(p['v']).reshape(-1,3); nn=np.array(p['n']).reshape(-1,3); uv=np.array(p['uv']).reshape(-1,2)
        for s in p['subs']:
            t=np.array(s['t'],int).reshape(-1,3); m=j['mats'][s['m']]; k=len(t)
            if not k: continue
            W['P'].append(v[t]); W['N'].append(nn[t]); g=GT.get(m['kind'])
            W['C'].append(np.repeat(lin(tuple(m['col'][:3]))[None],k,0)); W['E'].append(np.repeat((lin(tuple(m['col'][:3]))*(1. if m['kind']=='glow' else .3 if m['kind']=='lens' else 0))[None],k,0)); W['D'].append(np.full(k,np.nan))
            if g: W['U'].append(uv[t]/g[1]*64); W['T']+=[g[0]]*k
            else: W['U'].append(np.zeros((k,3,2))); W['T']+=[None]*k
    return {k:(np.concatenate(v) if k!='T' else v) for k,v in W.items()},j
if __name__=='__main__':
    ns=['WP01_k44','WP02_rs8','WP03_rail','WP04_tool','WP05_marker','WP06_akm_v2']; o=Image.new('RGB',(1500,6*330))
    for i,n in enumerate(ns):
        m,j=load(n); q=m['P'].reshape(-1,3); lo,hi=q.min(0),q.max(0); c=(lo+hi)/2; L=hi[2]-lo[2]; H=hi[1]-lo[1]
        print(n,'크기mm',((hi-lo)*1000).round(),'lo',(lo*1000).round(),'hi',(hi*1000).round()); print('  ',{k:v for k,v in j.items() if k not in('mats','body','mag','parts')},'mag',bool(j.get('mag')),[(p['name'],p['role'],[j['mats'][s['m']]['name']+':'+j['mats'][s['m']]['kind'] for s in p['subs']]) for p in j.get('parts') or []]); print('  ',[(x['name'],x['kind'],[round(a,2) for a in x['col']]) for x in j['mats']])
        ppm=min(780/L,300/H); o.paste(V.shot(m,800,325,-90,0,ppm,c,2,(-.35,.8,.5)),(0,i*330)); o.paste(V.shot(m,700,325,-52,16,ppm*.8,c,2,(-.55,.62,.62)),(800,i*330))
    o.save('/tmp/old.png')
