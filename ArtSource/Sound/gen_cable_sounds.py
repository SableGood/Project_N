"""견인 강선 소리 (v203 · 합성한 임시 소리 — 같은 이름으로 바꿔 넣으면 됨)
   python3 gen_cable_sounds.py <Assets/Resources/Sound/Ship>
   harpoon = 압축 가스로 쏘아 냄 + 강선이 풀리는 바람 소리 · bite = 갈고리가 선체에 박힘 (철판 울림 없이 둔하게)"""
import sys,wave,numpy as np
SR=44100; out=sys.argv[1]; rng=np.random.default_rng(203)
def save(n,x,peak):
    e=int(SR*.02); x=x.copy(); x[-e:]*=np.linspace(1,0,e); x=np.tanh(x/np.abs(x).max()*1.6); x=x/np.abs(x).max()*peak
    with wave.open(f'{out}/{n}.wav','wb') as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((np.clip(x,-1,1)*32767).astype('<i2').tobytes())
def band(x,lo,hi):
    f=np.fft.rfft(x); q=np.fft.rfftfreq(len(x),1/SR); f*=1/(1+(lo/np.maximum(q,1))**4)/(1+(q/hi)**4); y=np.fft.irfft(f,len(x)); return y/np.abs(y).max()
n=int(SR*.62); t=np.arange(n)/SR
thump=np.sin(2*np.pi*(52*t+34*.045*(1-np.exp(-t/.045))))*np.exp(-t/.12)*np.minimum(1,t/.002)
gas=band(rng.standard_normal(n),180,2600)*np.exp(-t/.07)*np.minimum(1,t/.0015)
reel=band(rng.standard_normal(n),350,1500)*(.5+.5*np.sin(2*np.pi*(38*t+30*t*t)))*np.clip((t-.03)/.05,0,1)*np.exp(-np.maximum(t-.24,0)/.09)
save('harpoon',thump*1.2+gas*.75+reel*.35,.85)
n=int(SR*.55); t=np.arange(n)/SR
hit=band(rng.standard_normal(n),60,700)*np.exp(-t/.026)*np.minimum(1,t/.001)
body=np.sin(2*np.pi*(46*t+40*.03*(1-np.exp(-t/.03))))*np.exp(-t/.14)
lock=band(rng.standard_normal(n),90,900)*(np.exp(-np.maximum(t-.075,0)/.02)*(t>=.075)*.5+np.exp(-np.maximum(t-.13,0)/.025)*(t>=.13)*.3)
hum=np.sin(2*np.pi*78*t)*np.exp(-np.maximum(t-.02,0)/.16)*(t>=.02)*(1+.4*np.sin(2*np.pi*9*t))*.35
save('bite',hit*1.3+body*1.1+lock+hum,.88)
