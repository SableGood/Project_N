"""트리톤 붕괴 연출 소리 (v222 · 합성) + 배틀크루저 빔포 (v219)
   python3 gen_roche_sounds.py <Assets/Resources/Sound>
   Roche/warn = 낮은 경보 세 번 · Roche/a = 트리톤이 떠오름(땅울림·얼음이 앓는 소리·먼 균열) · Roche/b = 갈라지는 땅 위(지진·암반이 쪼개짐) · Roche/c = 대륙판이 쪼개짐(큰 충격·끌리는 암반·낮은 화음)
   Ship/lance_1~3 = 배 밑 빔포 한 줄기
   유리·금속처럼 들리는 높은 울림을 피하려고 모든 층을 3kHz 아래로 누르고, 균열은 울림(사인) 없이 소음 덩이 + 낮은 쿵으로만 만듦"""
import sys,wave,subprocess,os,numpy as np
SR=44100; out=sys.argv[1]; rng=np.random.default_rng(222)
def T(s): return np.arange(int(SR*s))/SR
def band(x,lo,hi,o=4):
    f=np.fft.rfft(x); q=np.fft.rfftfreq(len(x),1/SR); f*=1/np.sqrt(1+(lo/np.maximum(q,.5))**(2*o))/np.sqrt(1+(q/hi)**(2*o)); return np.fft.irfft(f,len(x))
def noise(n,lo,hi,o=4): x=band(rng.standard_normal(n),lo,hi,o); return x/(x.std()+1e-9)
def slow(n,hz,lo=0.,hi=1.):   # 느리게 출렁이는 0~1
    k=max(4,int(n/SR*hz)+4); y=rng.random(k); x=np.linspace(0,k-1.001,n); i=x.astype(int); f=x-i; f=f*f*(3-2*f); return lo+(hi-lo)*(y[i]*(1-f)+y[np.minimum(i+1,k-1)]*f)
def ss(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def put(st,x,at,pan=0.,g=1.):
    i=int(at*SR); m=min(len(x),st.shape[1]-i)
    if m<=0: return
    a=(pan+1)*np.pi/4; st[0,i:i+m]+=x[:m]*np.cos(a)*g; st[1,i:i+m]+=x[:m]*np.sin(a)*g
def sweep(t,f0,f1,tau): f=f1+(f0-f1)*np.exp(-t/tau); return np.sin(2*np.pi*np.cumsum(f)/SR)
def crack(sz):   # 암반이 쪼개짐: 소음 덩이 둘셋 + 낮은 쿵 (sz 0~1)
    t=T(.35+.6*sz); n=len(t); y=np.zeros(n); hi=1700-900*sz
    for k in range(rng.integers(2,5)):
        at=rng.uniform(0,.05+.07*sz)*(k>0); u=np.maximum(t-at,0); y+=noise(n,110-50*sz,hi,2)*np.exp(-u/(.018+.05*sz*rng.uniform(.6,1.3)))*np.minimum(1,u/.0012)*(t>=at)*rng.uniform(.5,1)
    return y*.5+sweep(t,120-40*sz,44-12*sz,.05+.05*sz)*np.exp(-t/(.09+.22*sz))*(1.1+sz)
def grind(s,r0,r1,lo,hi):   # 끌리는 암반: 걸렸다 풀렸다 하는 소음 (초당 r번)
    t=T(s); n=len(t); r=np.linspace(r0,r1,n)*slow(n,3,.75,1.25); ph=np.cumsum(r)/SR%1; return noise(n,lo,hi,3)*(np.exp(-ph*5)*(1-np.exp(-ph*60)))*slow(n,2,.4,1)
def boom(s=1.2,f0=92,f1=33): t=T(s); return sweep(t,f0,f1,.12)*np.exp(-t/(.32*s))+noise(len(t),40,420,2)*np.exp(-t/(.12*s))*.35
def groan(s,f):   # 얼음 지각이 앓는 소리: 미끄러지는 낮은 배음 (홀수가 셈) · 천천히 부풀었다 사라짐
    t=T(s); n=len(t); u=t/s; fr=f*(1+.16*np.sin(np.pi*u*1.3)-.12*u)*slow(n,4,.985,1.015); ph=2*np.pi*np.cumsum(fr)/SR
    y=sum(a*np.sin(k*ph+rng.uniform(0,6)) for k,a in((1,1.),(2,.35),(3,.5),(4,.16),(5,.22),(7,.08))); return np.tanh(y*(.8+.5*slow(n,7)))*np.sin(np.pi*u**.8)**1.6
def verb(st,s=3.2,hi=900,mix=.35):
    n=st.shape[1]; t=T(s); o=st.copy()
    for c in range(2):
        ir=band(rng.standard_normal(len(t)),40,hi,2)*np.exp(-t/(s*.28)); ir[:int(.02*SR)]*=.2; ir/=np.sqrt((ir**2).sum()); m=n+len(ir); f=np.fft.irfft(np.fft.rfft(st[c],m)*np.fft.rfft(ir,m),m)[:n]; o[c]=st[c]*(1-mix*.4)+f*mix
    return o
def finish(st,peak,hi=3000,drive=1.4,fi=.01,fo=.05,mid=0.):   # mid = 250~1400Hz를 이만큼 더 (작은 스피커에서도 들리게)
    n=st.shape[1]
    for c in range(2): st[c]=band(st[c]+mid*band(st[c],250,1400,1),20,hi,2)
    st/=np.abs(st).max(); st=np.tanh(st*drive)/np.tanh(drive); e=np.minimum(1,T(n/SR+1)[:n]/fi)*np.minimum(1,(n-np.arange(n))/SR/fo); return st*e*peak
def save(name,st):
    p=f'{out}/{name}.wav'; os.makedirs(os.path.dirname(p),exist_ok=True); st=np.atleast_2d(st)
    with wave.open(p,'wb') as w: w.setnchannels(st.shape[0]); w.setsampwidth(2); w.setframerate(SR); w.writeframes((np.clip(st.T,-1,1)*32767).astype('<i2').tobytes())
    return p
def ogg(name,st):   # 긴 것은 ogg로
    p=save(name,st); subprocess.run(['ffmpeg','-y','-loglevel','error','-i',p,'-c:a','libvorbis','-q:a','6',p[:-4]+'.ogg'],check=True); os.remove(p)
def rumble(n,lo,hi,am): return np.stack([noise(n,lo,hi)*slow(n,am,.35,1.) for _ in range(2)])
def pad(t,fs,hi):   # 어두운 화음 (살짝 어긋난 톱니를 낮게 누름)
    o=np.zeros((2,len(t)))
    for f,a in fs:
        for c in range(2):
            for d in(-.0035,.0028): p=(f*(1+d+rng.uniform(-.0008,.0008))*t+rng.random())%1; o[c]+=(2*p-1)*a
    return np.stack([band(o[c],25,hi,2) for c in range(2)])
# ── 경보: 낮은 뿔나팔 세 번 (끝으로 갈수록 땅울림이 올라옴)
t=T(2.5); n=len(t); st=np.zeros((2,n))
for k in range(3):
    u=T(.56); e=np.minimum(1,u/.045)*np.minimum(1,(.56-u)/.12); y=band(sum((2*((f*u*(1+.004*k))%1)-1)*a for f,a in((98,1.),(98.7,.8),(116.5,.7),(147,.35))),60,620,2)*e; put(st,y,.08+k*.72,0,1.)
st=verb(st,2.2,700,.4); st+=rumble(n,24,70,1.5)*ss(.4,2.5,t)*.5; ogg('Roche/warn',finish(st,.62,1400))
# ── A: 화면 아래에서 떠오르는 트리톤
t=T(7.8); n=len(t); st=np.zeros((2,n)); up=ss(0,6.8,t)
for f,a,b in((31.,1.,.23),(46.6,.6,.31),(62.3,.35,.41)):
    for c in range(2): st[c]+=np.sin(2*np.pi*f*t+c*.7)*(1+.35*np.sin(2*np.pi*b*t+c))*a*(.25+.75*up)*.5
st+=rumble(n,24,78,1.3)*(.18+.5*up)
for at,s,f,p,g in((.7,2.6,71,-.5,.5),(2.9,2.4,58,.45,.62),(4.7,2.9,66,-.15,.8)): put(st,groan(s,f),at,p,g)
for at,g,p in((1.9,.5,.6),(3.5,.62,-.6),(5.0,.7,.3),(5.9,.85,-.3),(6.55,1.,.1)): put(st,boom(1.5),at,p,g*.95)
for at in(5.05,5.95,6.6,6.75): put(st,crack(.55),at,rng.uniform(-.6,.6),.32)
st+=np.stack([noise(n,90,330,2)*ss(5.2,7.3,t)**2*.45 for _ in range(2)]); ogg('Roche/a',finish(verb(st,3.6,900,.4),.86,2200,1.5,.05,mid=1.3))
# ── B: 갈라지는 땅 위를 낮게 남
t=T(4.6); n=len(t); st=rumble(n,26,115,8)*(.34+.22*ss(0,3.5,t)); wide=np.stack([noise(n,140,420,2)*slow(n,3,.6,1) for _ in range(2)]); st+=wide*(.16+.2*ss(0,3.6,t))
at=.04
while at<4.25: d=at/4.25; put(st,crack(rng.uniform(.05,.55)),at,rng.uniform(-.9,.9),rng.uniform(.25,.6)*(.7+.5*d)); at+=rng.exponential(1/(4+9*d))+.02
for at in(.1,.75,1.35,1.95,2.45,2.95,3.4,3.8): put(st,crack(rng.uniform(.75,1.)),at,rng.uniform(-.7,.7),rng.uniform(1.1,1.5)); put(st,grind(.75,34,20,80,620),at+.03,rng.uniform(-.7,.7),1.5)
ogg('Roche/b',finish(verb(st,1.8,1200,.18),.92,2800,1.35,.02,mid=1.5))
# ── C: 대륙판이 쪼개짐
t=T(8.4); n=len(t); st=np.zeros((2,n)); y=sweep(t,86,23,.55)*np.exp(-t/1.5)*2.4; st+=y
hit=T(3.); st0=noise(len(hit),28,700,2)*np.exp(-hit/.42)*1.5+noise(len(hit),26,160,2)*np.exp(-hit/1.1)*1.2; put(st,st0,0,-.1,1.)
for at in np.sort(rng.uniform(0,.5,11)): put(st,crack(rng.uniform(.5,1.)),at,rng.uniform(-.9,.9),.75)
st+=rumble(n,25,95,2.5)*(.24+.5*np.exp(-t/2.4))
for at,s in((.5,3.2),(2.6,3.),(4.9,3.2)): put(st,grind(s,17,9,48,300)*np.sin(np.pi*T(s)/s)**.6,at,rng.uniform(-.6,.6),2.3)
at=.6
while at<6.5: put(st,crack(rng.uniform(.2,.9)),at,rng.uniform(-.9,.9),rng.uniform(.25,.6)*1.5*np.exp(-at/6)); at+=rng.exponential(.22+.07*at)+.04
for at,f,p in((1.5,60,.5),(4.2,52,-.4)): put(st,groan(3.,f),at,p,.55)
st+=pad(t,((36.71,1.),(55.,.8),(73.42,.6),(87.31,.42),(110.,.3)),340)*(ss(1.2,6.6,t)**1.3)*.55
ogg('Roche/c',finish(verb(st,3.8,1000,.34),.93,2600,1.6,.002,.4,mid=1.3))
# ── 빔포 한 줄기 (배 밑 → 정거장): 낮게 내리꽂히는 굵은 빛
for i,k in((1,1.),(2,.93),(3,1.08)):
    t=T(.62); n=len(t); y=sweep(t,340*k,58*k,.055)*np.exp(-t/.16)*1.1+band(sum((2*((f*k*t)%1)-1) for f in(74,111.5,148.6)),60,1100,2)*np.exp(-t/.12)*np.minimum(1,t/.004)*.7+noise(n,160,2300,2)*np.exp(-t/.045)*.5+noise(n,50,300,2)*np.exp(-t/.2)*.45
    st=finish(y[None].repeat(2,0),.8,3400,1.6,.001,.08)[:1]; save(f'Ship/lance_{i}',st)   # 짧은 것은 wav
