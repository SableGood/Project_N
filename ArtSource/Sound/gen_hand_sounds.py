"""왼손 상호작용 소리 (v201 · 합성한 임시 소리 — 같은 이름으로 바꿔 넣으면 됨)
   python3 gen_hand_sounds.py <Assets/Resources/Sound/Suit>
   grab = 장갑이 화물을 붙잡음 · pry_1~3 = 당길 때 고정쇠가 버팀 (철판 울림 없이 둔하게: 900Hz 위는 거의 없음)"""
import sys,os,wave,numpy as np
SR=44100; out=sys.argv[1]; os.makedirs(out,exist_ok=True); rng=np.random.default_rng(201)
def save(n,x,peak):
    e=int(SR*.012); x=x.copy(); x[-e:]*=np.linspace(1,0,e); x=x/np.abs(x).max()*peak
    with wave.open(f'{out}/{n}.wav','wb') as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((np.clip(x,-1,1)*32767).astype('<i2').tobytes())
def band(x,lo,hi):
    f=np.fft.rfft(x); q=np.fft.rfftfreq(len(x),1/SR); f*=1/(1+(lo/np.maximum(q,1))**4)/(1+(q/hi)**4); return np.fft.irfft(f,len(x))
def hit(t,at,f,d):
    u=np.maximum(t-at,0); g=t>=at
    return (np.sin(2*np.pi*(f*u+f*.35*.03*(1-np.exp(-u/.03))))*np.exp(-u/d)*np.minimum(1,u/.002))*g
# 붙잡기: 장갑 천 스침 → 손바닥 두 번 닿음
n=int(SR*.34); t=np.arange(n)/SR
cloth=band(rng.standard_normal(n),250,1500)*np.exp(-((t-.05)/.035)**2)*1.1
palm=band(rng.standard_normal(n),70,520)*(np.exp(-np.maximum(t-.075,0)/.028)*(t>=.075)+.55*np.exp(-np.maximum(t-.135,0)/.03)*(t>=.135))*2.6
save('grab',cloth+palm+hit(t,.075,84,.07)*.9+hit(t,.135,66,.08)*.6,.7)
# 당기기: 붙었다 미끄러지기를 되풀이하는 낮은 마찰 (간격이 들쑥날쑥한 짧은 충격 → 선체 몸통의 낮은 울림) + 끝에 둔한 '턱'
for i,(f0,sl,ln) in enumerate(((58,1.25,.40),(49,1.4,.44),(66,.8,.37)),1):
    n=int(SR*(ln+.12)); t=np.arange(n)/SR; x=np.zeros(n); p=.015
    while p<ln:
        k=p/ln; a=(.35+.65*np.sin(np.pi*min(1,k*1.05)))*rng.uniform(.6,1.1); j=int(p*SR); m=min(n-j,int(SR*.05)); u=np.arange(m)/SR
        x[j:j+m]+=a*(np.sin(2*np.pi*rng.uniform(150,190)*u)*np.exp(-u/.012)+.55*np.sin(2*np.pi*rng.uniform(310,390)*u)*np.exp(-u/.007))
        p+=1/(f0*(1+(sl-1)*k))*rng.uniform(.75,1.3)
    x=band(x,60,900); x/=np.abs(x).max()
    rub=band(rng.standard_normal(n),120,650)*np.sin(np.pi*np.clip(t/ln,0,1))**1.5; rub/=np.abs(rub).max()
    thud=band(rng.standard_normal(n),60,380)*np.exp(-np.maximum(t-ln*.93,0)/.03)*(t>=ln*.93); thud/=np.abs(thud).max()
    save(f'pry_{i}',x*.75+rub*.35+thud*.6+hit(t,ln*.93,62,.06)*.7,.62)
