"""모함 안 걷기 소리 (v149 · 합성한 임시 소리 — 같은 이름으로 바꿔 넣으면 됨)
   python3 gen_ship_sounds.py <Assets/Resources/Sound/Ship>
   step_deck_1~3 = 철판 바닥 · step_grate_1~3 = 격자 발판·계단 · lift = 승강기 한 번"""
import sys,wave,numpy as np
SR=44100; out=sys.argv[1]; rng=np.random.default_rng(149)
def save(n,x,peak):
    x=x/np.abs(x).max()*peak
    with wave.open(f'{out}/{n}.wav','wb') as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((np.clip(x,-1,1)*32767).astype('<i2').tobytes())
def band(x,lo,hi):
    f=np.fft.rfft(x); q=np.fft.rfftfreq(len(x),1/SR); f*=1/(1+(lo/np.maximum(q,1))**4)/(1+(q/hi)**4); return np.fft.irfft(f,len(x))
def modes(t,fs,ds,am): return sum(a*np.sin(2*np.pi*f*t+rng.uniform(0,6))*np.exp(-t/d) for f,d,a in zip(fs,ds,am))
def step(grate):
    n=int(SR*.34); t=np.arange(n)/SR; k=rng.uniform(.93,1.07)
    heel=band(rng.standard_normal(n),60,420)*np.exp(-t/.022)*np.minimum(1,t/.0015)                     # 뒤꿈치
    toe=np.roll(band(rng.standard_normal(n),180,1500)*np.exp(-t/.016),int(SR*rng.uniform(.055,.075)))*.38   # 앞꿈치
    toe[:int(SR*.05)]=0
    low=np.sin(2*np.pi*72*k*t)*np.exp(-t/.05)
    if grate: ring=modes(t,np.array([410,655,980,1490,2210])*k,[.085,.07,.05,.035,.02],[.5,.42,.3,.2,.1]); return heel*1.1+toe*1.2+low*.35+ring*.30
    ring=modes(t,np.array([188,312,530])*k,[.07,.045,.025],[.5,.3,.14]); return heel*1.5+toe+low*.8+ring*.3
for i in(1,2,3): save(f'step_deck_{i}',step(False),.62); save(f'step_grate_{i}',step(True),.62)
n=int(SR*1.55); t=np.arange(n)/SR; env=np.clip(t/.18,0,1)*np.clip((1.38-t)/.25,0,1); f=58+34*np.clip(t/.4,0,1)-26*np.clip((t-1.05)/.3,0,1); ph=2*np.pi*np.cumsum(f)/SR
hum=(np.sin(ph)+.5*np.sin(2*ph)+.28*np.sin(3*ph)+.16*np.sin(5.02*ph))*env; air=band(rng.standard_normal(n),300,2400)*env*.05
def clunk(at,k): u=np.maximum(t-at,0); g=(t>=at); return (band(rng.standard_normal(n),70,700)*np.exp(-u/.03)*2.2+modes(u,[96*k,171*k,333*k],[.09,.06,.03],[1,.5,.25]))*g
save('lift',hum*.42+air*6+clunk(.02,1)*.9+clunk(1.36,.86)*1.0,.7)
