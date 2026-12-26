# v145 공용 조준기: 사용자 블렌더 총에서 조준기만 떼어 냄 (K-44 = 홀로그래픽 · C-2 마커 = 도트) → Resources/Weapons/SIGHT_*.json
#  원점 = 바닥 가운데. 이름이 '_frame'인 재질은 게임이 총 색에 맞춰 바꿈 (ViewModels.Sights)
import sys,json,os,numpy as np
SRC=os.environ.get('GUN_SRC','/mnt/user-data/uploads/Project_N/Assets/Resources/Weapons/')
def cut(f,lo,hi,frame,out):
    j=json.load(open(SRC+f)); b=j['body']; V=np.array(b['v']).reshape(-1,3); N=np.array(b['n']).reshape(-1,3); UV=np.array(b['uv']).reshape(-1,2)
    ok=((V>=np.array(lo)-1e-5)&(V<=np.array(hi)+1e-5)).all(1); subs=[]; use=[]
    for s in b['subs']:
        t=np.array(s['t']).reshape(-1,3); t=t[ok[t].all(1)]
        if len(t): subs.append((s['m'],t)); use.append(t.ravel())
    ids=np.unique(np.concatenate(use)); remap={int(i):n for n,i in enumerate(ids)}; v=V[ids]; o=np.array([0,v[:,1].min(),(v[:,2].min()+v[:,2].max())/2]); v=v-o
    mats=[]; js=[]
    for m,t in subs:
        q=dict(j['mats'][m]); q['name']='Mat_SIGHT_'+('frame' if m==frame else 'lens' if q['kind']=='lens' else str(m)); mats.append(q); js.append({'m':len(mats)-1,'t':[remap[int(i)] for i in t.ravel()]})
    r=lambda a,d:[round(float(x),d) for x in np.asarray(a).ravel()]
    d={'scale':1.0,'mats':mats,'body':{'v':r(v,5),'n':r(N[ids],3),'uv':r(UV[ids],4),'subs':js}}
    json.dump(d,open(out,'w'),separators=(',',':')); print(os.path.basename(out),len(ids),'점',v.min(0).round(4),v.max(0).round(4),[(m['name'],m['kind']) for m in mats],os.path.getsize(out)//1024,'KB')
O=sys.argv[1]
cut('WP01_k44.json',(-.02,.030,.262),(.02,.07,.345),4,O+'/SIGHT_holo.json')
cut('WP05_marker.json',(-.014,.0128,.0185),(.014,.036,.0625),5,O+'/SIGHT_dot.json')
