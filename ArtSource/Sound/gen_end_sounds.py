"""결과 화면 소리 (v153 · 합성한 임시 소리 — 같은 이름으로 바꿔 넣으면 됨)
   python3 gen_end_sounds.py <Assets/Resources/Sound/End>
   win = 성공 (낮은 금관 느낌 두 화음) · lose = 실패 (가라앉는 낮은 음) · tick = 기록이 한 줄 뜰 때"""
import sys,wave,numpy as np
SR=44100; out=sys.argv[1]; rng=np.random.default_rng(153)
def save(n,x,peak):
    x=x/np.abs(x).max()*peak
    with wave.open(f'{out}/{n}.wav','wb') as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((np.clip(x,-1,1)*32767).astype('<i2').tobytes())
def lp(x,hz):
    f=np.fft.rfft(x); q=np.fft.rfftfreq(len(x),1/SR); return np.fft.irfft(f/(1+(q/hz)**4),len(x))
def pad(freqs,t,at,atk,dur,rel):   # 톱니 화음 (살짝 어긋난 두 겹) → 부드럽게
    u=t-at; env=np.clip(u/atk,0,1)*np.where(u<dur,1,np.exp(-np.maximum(u-dur,0)/rel))*(u>0); x=0
    for f in freqs:
        for d in(.9975,1.0025):
            ph=np.cumsum(np.full(len(t),f*d))/SR+rng.uniform(); x=x+(2*(ph%1)-1)/len(freqs)
    return x*env
def room(x,sec,amt):               # 짧은 울림
    n=int(SR*sec); ir=rng.standard_normal(n)*np.exp(-np.arange(n)/SR/(sec*.28)); ir=lp(ir,2600); ir/=np.sqrt((ir**2).sum())
    L=len(x)+n; return x+amt*np.fft.irfft(np.fft.rfft(x,L)*np.fft.rfft(ir,L),L)[:len(x)]
n=int(SR*4.2); t=np.arange(n)/SR
w=lp(pad([98,146.83,196],t,.02,.05,.55,.35),900)+lp(pad([130.81,196,261.63,329.63],t,.62,.07,1.5,.8),1300)*1.05
save('win',room(w,1.6,.45)*np.clip((4.2-t)/.6,0,1),.72)
f=np.interp(t,[0,.5,2.2,4.2],[73.4,73.4,65.4,61.7]); ph=2*np.pi*np.cumsum(f)/SR
env=np.clip(t/.03,0,1)*np.exp(-t/1.25); l=(np.sin(ph)+.5*np.sin(2*ph+.4)+.3*np.sin(3*ph)+.22*np.sin(3.56*ph))*env
l=l+lp(pad([110,130.81,155.56],t,.05,.3,.9,.9),620)*.55+lp(rng.standard_normal(n),160)*np.exp(-t/.16)*5
save('lose',room(l,1.8,.4)*np.clip((4.2-t)/.6,0,1),.72)
n=int(SR*.09); t=np.arange(n)/SR
save('tick',(np.sin(2*np.pi*1180*t)*np.exp(-t/.010)+.5*np.sin(2*np.pi*2360*t)*np.exp(-t/.006)+lp(rng.standard_normal(n),4200)*np.exp(-t/.004)*.7)*np.clip(t/.0008,0,1),.5)
