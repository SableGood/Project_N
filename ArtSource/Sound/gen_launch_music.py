"""전투기 출격 음악 (v197 · 합성)
   python3 gen_launch_music.py <Assets/Resources/Sound>   (numpy · scipy · ffmpeg) → Fly/departure.wav · Music/BGM_Launch.ogg · 같은 이름으로 바꿔 넣으면 됨
   사용자(12-26): 첫 컷의 '우우웅'이 임팩트가 강해서 좋음 → 그 소리(해치 톱니의 낮은 울림)만 남기고, 거기서 이어지는 음악
   맞춤: 우우웅 0초 → 큰 타격 2.23초(검정에서 다음 컷) → 모함 도약 4.41초 → 기체가 곁을 지나감 6.59초 → 게임 8.78초. 한 마디 = 2.1818초(110BPM)라 넷이 모두 마디 첫 박
   조: 다단조 — 우우웅의 높이(66.7Hz)가 다(65.4Hz) · 떨림 14.7Hz = 32분음표 → 16분음표 저음으로 이어짐 · 평소 곡(사단조)과 이웃"""
import sys, os, subprocess
import numpy as np
from scipy.io import wavfile
from scipy import signal
SR = 44100
OUT = (sys.argv[1] if len(sys.argv) > 1 else '../../Assets/Resources/Sound').rstrip('/\\') + '/'
rng = np.random.default_rng(197)
HIT, BEAT = 2.23, 60 / 110.
BAR = BEAT * 4
at = lambda b, q=0.: HIT + b * BAR + q * BEAT          # 마디 b의 q박
T = lambda d: np.arange(int(SR * d)) / SR
noise = lambda n: rng.standard_normal(n)
def f(x, lo=None, hi=None, o=2):
    s = signal.butter(o, [lo, hi], btype='band', fs=SR, output='sos') if lo and hi else signal.butter(o, lo or hi, btype='high' if lo else 'low', fs=SR, output='sos')
    return signal.sosfilt(s, x)
saw = lambda hz: 2 * ((np.cumsum(hz) / SR) % 1) - 1
tone = lambda hz: np.sin(2 * np.pi * np.cumsum(hz) / SR)
nz = lambda x, p=1.: x / (np.max(np.abs(x)) + 1e-9) * p
def sweep(x, lo, hi, w=1024):
    fr, tt, Z = signal.stft(x, SR, nperseg=w, noverlap=w * 3 // 4); g = lambda v: np.interp(tt, np.arange(len(x)) / SR, v) if np.ndim(v) else np.full(len(tt), float(v))
    F = np.maximum(fr[:, None], 1.); y = signal.istft(Z / np.sqrt(1 + (g(lo)[None] / F) ** 6) / np.sqrt(1 + (F / g(hi)[None]) ** 6), SR, nperseg=w, noverlap=w * 3 // 4)[1]
    return np.pad(y, (0, max(0, len(x) - len(y))))[:len(x)]
def hz(n):   # 'Eb3' → Hz
    k = {'C': 0, 'D': 2, 'E': 4, 'F': 5, 'G': 7, 'A': 9, 'B': 11}[n[0]] + (-1 if 'b' in n else 1 if '#' in n else 0)
    return 440 * 2 ** ((k + 12 * (int(n[-1]) + 1) - 69) / 12)

# ── 1. 우우웅 (효과음 크기를 따름): 예전 Ship/hatch를 1.15배로 튼 것과 같은 식 + 끝에서 끌어당겨 → 쿵 ──
t = T(4.2); n = len(t); P = 1.15 * hz('C2') / 66.7
trem = np.cos(2 * np.pi * (8 / BEAT) * (t - HIT))      # 32분음표 · 타격에 맞음
up = np.clip((t - 1.55) / (HIT - 1.55), 0, 1)          # 끌어당김
on = np.minimum(1, t / .15) * np.where(t < HIT, 1, np.exp(-(t - HIT) / .22))
gear = f(saw((51 + 7 * np.minimum(1, t * 1.15 / .5)) * P), None, 480) * (1 + .24 * trem) * .8 + f(noise(n), 170, 1030) * (.6 + .4 * trem) * .32
u0 = np.maximum(t, 0); knock = (tone(90 * np.exp(-u0 / .035) + 44) * np.exp(-u0 / .09) * 1.8 + f(noise(n), 140, 820) * np.exp(-u0 / .03) * 1.6) * .7
pull = (f(saw(hz('C1') + (hz('C4') - hz('C1')) * up ** 1.7), None, 1300) * .55 + sweep(noise(n), 200, 400 + 2200 * up) * .55) * up ** 1.6 * (t < HIT)
u = np.maximum(t - HIT, 0); h = t >= HIT
bang = (tone(96 * np.exp(-u / .08) + hz('C1')) * np.exp(-u / .42) * 1.9 + f(noise(n), 160, 1500) * np.exp(-u / .045) * 1.0) * h
x = np.tanh(nz(gear * on * (1 + .5 * up) + knock) * 1.5) * .62 + np.tanh(pull * .9) * .5 + bang * .75
ir = T(1.1); ir = f(noise(len(ir)) * np.exp(-ir / .24), 60, 900); ir /= np.sqrt((ir ** 2).sum())
x = f(x + signal.fftconvolve(x, ir)[:n] * .45, None, 3400)
side = f(noise(n), 260, 1500) * (on * .03 + up ** 2 * (t < HIT) * .05)
x = np.tanh(x * .95) * .9
wavfile.write(OUT + 'Fly/departure.wav', SR, (np.clip(np.stack([x + side, x - side], 1) * np.clip((4.2 - t) / .4, 0, 1)[:, None], -1, 1) * 32767).astype(np.int16))

# ── 2. 음악 ──
END = at(9) + 3.6
L = int(SR * END) + SR
STEM = {}   # 갈래 이름 → (마른 소리, 울림으로 보낼 소리)
cur = 'low'
def put(x, when, vol=1., pan=0., rev=.3):
    dry, wet = STEM.setdefault(cur, (np.zeros((L, 2)), np.zeros((L, 2))))
    i = int(when * SR); x = x if x.ndim == 2 else np.stack([x * np.sqrt((1 - pan) / 2), x * np.sqrt((1 + pan) / 2)], 1) * 1.414
    k = min(len(x), L - i)
    if k <= 0: return
    dry[i:i + k] += x[:k] * vol; wet[i:i + k] += x[:k] * vol * rev
def voice(fq, d, bright, att=.02, rel=.25, H=28, vib=0., tilt=1.):   # 배음을 더해 만듦: bright(t) 0~1 = 밝기 (높은 배음일수록 늦게 열리고 먼저 닫힘)
    t = T(d + rel); e = np.minimum(1, t / att) * np.clip((d + rel - t) / rel, 0, 1) ** 1.5; b = np.clip(bright(t), 1e-3, .999)
    ph = 2 * np.pi * np.cumsum(fq * (1 + vib * np.sin(2 * np.pi * 5.1 * t) * np.clip((t - .35) / .5, 0, 1))) / SR + rng.uniform(0, 6)
    y = np.zeros(len(t)); lb = np.log(b)
    for k in range(1, H + 1):
        if fq * k > 9000: break
        y += np.sin(k * ph + k * k * .7) / k ** tilt * np.exp(lb * (k - 1) * .55)
    return y * e
def use(k):
    global cur; cur = k
def brass(notes, when, d, vol, bright, att=.05, rel=.45, rev=.4):   # 낮은 금관 · 음마다 셋이 조금씩 어긋남
    use('brass')
    for i, nn in enumerate(notes):
        for j, c in enumerate((-5, 0, 6)):
            put(np.tanh(voice(hz(nn) * 2 ** (c / 1200), d, bright, att, rel, vib=.0018) * .8), when + rng.uniform(0, .012), vol / np.sqrt(len(notes)) * (.8 if j != 1 else 1.), np.clip((i - (len(notes) - 1) / 2) * .28 + (j - 1) * .3, -.8, .8), rev)
def drum(when, vol=1., p=1., d=.34, rev=.35):   # 큰북 (가죽 · 쇠 울림 없음)
    use('drum'); t = T(1.4); x = tone((78 * np.exp(-t / .035) + 50) * p) * np.exp(-t / d) * 1.5 + f(noise(len(t)), 130 * p, 760 * p) * np.exp(-t / .045) * 1.1 + f(noise(len(t)), 900, 2600) * np.exp(-t / .008) * .35
    put(np.tanh(x * 1.2) * .8, when, vol, rng.uniform(-.18, .18), rev)
def boom(when, vol=1.):
    use('boom'); t = T(3.); put(np.tanh((tone(62 * np.exp(-t / .1) + hz('C1')) * np.exp(-t / .8) * 1.6 + f(noise(len(t)), 60, 420) * np.exp(-t / .28) * .9) * 1.3) * .8, when, vol, 0, .3)
    use('air'); t = T(2.6); a = sweep(noise(len(t)), 300, 900 + 5200 * np.exp(-t / .5)) * np.exp(-t / .75); b = sweep(noise(len(t)), 300, 900 + 5200 * np.exp(-t / .5)) * np.exp(-t / .75)
    put(np.stack([a, b], 1) * .30, when, vol, 0, .5)   # 바람 같은 꼬리 (심벌 대신)
def rise(when, d, vol):   # 차오르는 바람 → when에 끊김
    use('air'); t = T(d); k = t / d; a, b = (sweep(noise(len(t)), 200 + 500 * k, 500 + 5200 * k ** 2) * k ** 2.4 for _ in (0, 1)); put(np.stack([a, b], 1) * np.clip((d - t) / .03, 0, 1)[:, None], when - d, vol, 0, .35)
def pulse(when, note, vol, br):   # 16분음표 저음: 짧게 튕기는 톱니
    use('low')
    for c, pan in ((-6, -.35), (6, .35)): put(voice(hz(note) * 2 ** (c / 1200), .10, lambda t: br * np.exp(-t / .075), .004, .09, 22), when, vol, pan, .16)
    put(voice(hz(note) / 2, .11, lambda t: .12 + 0 * t, .006, .08, 4), when, vol * .85, 0, .05)
def pad(notes, when, d, vol, br=.42, att=.9, rel=1.4):
    use('pad')
    for i, nn in enumerate(notes):
        for c in (-8, 7): put(voice(hz(nn) * 2 ** (c / 1200), d, lambda t: br + .06 * np.sin(2 * np.pi * .23 * t + i), att, rel, 14, .0025), when, vol / np.sqrt(len(notes)), (-.7 if c < 0 else .7) * (.5 + .5 * (i % 2)), .6)
def lead(nn, when, d, vol, br=.62):   # 가락: 호른 같은 소리 (한 옥타브 아래를 옅게)
    use('lead'); b = lambda t: br * (1 - np.exp(-t / .09)) * (.82 + .18 * np.exp(-t / .5))
    for c, pan, v in ((0, -.12, 1.), (5, .22, .7)): put(np.tanh(voice(hz(nn) * 2 ** (c / 1200), d, b, .045, .32, 20, .004) * .9), when, vol * v, pan, .5)
    put(voice(hz(nn) / 2, d, b, .06, .3, 16, .003), when, vol * .5, 0, .4)

CH = [('C2 G2 C3 Eb3 G3', 'C2'), ('Ab1 Eb2 C3 Eb3 Ab3', 'Ab1'), ('C2 G2 C3 Eb3 G3', 'C2'), ('Ab1 Eb2 C3 Eb3 Ab3', 'Ab1'), ('F2 C3 F3 Ab3 C4', 'F1'), ('Bb1 F2 D3 F3 Bb3', 'Bb1'), ('C2 G2 C3 G3', 'C2'), ('Ab1 Eb2 Bb2 C3', 'Ab1'), ('C2 G2 D3 G3', 'C2')]
# 머리: 우우웅 밑에 깔리는 낮은 음 (타격까지 차오름)
t = T(HIT); k = np.clip(t / HIT, 0, 1); d0 = sum(voice(hz('C2') * 2 ** (c / 1200), HIT, lambda t: .12 + .55 * np.clip(t / HIT, 0, 1) ** 2, .8, .02, 20)[:len(t)] for c in (-7, 7)); use('drone'); put(d0 * k ** 1.5, 0, .22, 0, .3); rise(HIT, 1.3, .30)
# 저음 맥박: 타격 뒤부터 · 갈수록 밝아졌다가 끝에 닫힘
ACC = [1, .5, .68, .52, .86, .5, .74, .6, .94, .5, .7, .52, .86, .56, .8, .66]
for b in range(9):
    root = CH[b][1]
    for s in range(16):
        w = at(b, s / 4); g = np.interp(b + s / 16, [0, 1, 2, 6, 7, 8.6, 9], [.62, .72, 1., .95, .62, .25, 0]); br = np.interp(b + s / 16, [0, 1.9, 2, 5.9, 7, 9], [.60, .80, .80, .82, .62, .40])
        if g > .02: pulse(w, root if s % 8 != 6 else root[:-1] + str(int(root[-1]) + 1), .30 * g * ACC[s], br)
# 큰 타격 셋
boom(at(0), 1.); boom(at(1), .62); boom(at(2), .95); boom(at(6), .45)
stab = lambda t: .60 * np.exp(-t / .6) + .34
brass(CH[0][0].split(), at(0), 1.5, .50, stab, .012, .7)
# 도약 마디: 여리게 → 세게 (기체가 다가옴)
brass(CH[1][0].split(), at(1), BAR - .06, .50, lambda t: .30 + .55 * np.clip(t / BAR, 0, 1) ** 1.6, .5, .12); rise(at(2), 1.9, .42)
for q, v in ((0, .8), (1.5, .45), (2, .55), (2.5, .6), (3, .7), (3.25, .55), (3.5, .75), (3.75, .85)): drum(at(1, q), v, 1.12 if q % 1 else 1.)
# 지나감: 모두 함께 + 가락
for b in (2, 3, 4, 5):
    brass(CH[b][0].split(), at(b), BAR - .1, .50 if b == 2 else .40, lambda t: .52 * np.exp(-t / 1.) + .42, .03, .35)
    pad([{2: 'G4', 3: 'Ab4', 4: 'Ab4', 5: 'F4'}[b], {2: 'C5', 3: 'C5', 4: 'C5', 5: 'Bb4'}[b], {2: 'Eb5', 3: 'Eb5', 4: 'F5', 5: 'D5'}[b]], at(b) - .15, BAR, .15, .45, .5, .8)
    for q, v in ((0, 1.), (.75, .45), (1.5, .7), (2, .5), (2.75, .5), (3, .75), (3.5, .55)): drum(at(b, q), v * (1. if b < 4 else .85), 1.15 if q % 1 else 1.)
for q, v in ((3, .8), (3.25, .6), (3.5, .75), (3.75, .9)): drum(at(5, q), v * .8, 1.2)
MEL = [(2, 0, 'C4', 2), (2, 2, 'G4', 2), (3, 0, 'Ab4', 1.5), (3, 1.5, 'G4', .5), (3, 2, 'Eb4', 2), (4, 0, 'F4', 1.5), (4, 1.5, 'G4', .5), (4, 2, 'Ab4', 1), (4, 3, 'C5', 1), (5, 0, 'Bb4', 1.5), (5, 1.5, 'Ab4', .5), (5, 2, 'F4', 2), (6, 0, 'G4', 4)]
for b, q, nn, d in MEL: lead(nn, at(b, q), d * BEAT - .04, .34 if b < 6 else .24, .62 if b < 6 else .46)
# 꼬리: 넓게 비움 → 평소 곡으로
brass(CH[6][0].split(), at(6), BAR, .26, lambda t: .42 * np.exp(-t / 1.2) + .2, .06, 1.2); pad(['C4', 'G4', 'D5', 'G5'], at(6), BAR, .20, .42, .5, 1.2); pad(['C4', 'Eb4', 'Bb4', 'G5'], at(7), BAR, .20, .40); pad(['C4', 'G4', 'D5', 'G5'], at(8), BAR + .6, .20, .36, .9, 2.6)
drum(at(7), .5, .9, .5); drum(at(8), .4, .85, .6)
# 섞기: 갈래마다 소리가 나는 동안의 크기(dB)를 정해 맞춤 → 울림(큰 홀 2.4초) → 아주 살짝만 누름 (세고 여린 차이를 남김)
LEVEL = dict(low=-25.5, brass=-20.5, drum=-22, boom=-22, air=-28.5, pad=-27.5, lead=-20.5, drone=-27)
mix = np.zeros((L, 2)); hall = np.zeros((L, 2))
for k, (dry, wet) in STEM.items():
    e = np.sqrt(signal.fftconvolve((dry ** 2).mean(1), np.ones(SR // 5) / (SR // 5), 'same').clip(0)); on_ = e > e.max() * .1
    g = 10 ** (LEVEL[k] / 20) / np.sqrt((dry[on_] ** 2).mean()); mix += dry * g; hall += wet * g
    print(f'  {k:6s} 최고 {np.abs(dry * g).max():.2f}')
for c in (0, 1):
    q = T(2.8); ir = f(noise(len(q)) * np.exp(-q / .52) * np.minimum(1, q / .012), 150, 4200); ir /= np.sqrt((ir ** 2).sum()); hall[:, c] = signal.fftconvolve(hall[:, c], ir)[:L]
x = mix + hall * .8
x += np.stack([f(x[:, c], 900, 6500) for c in (0, 1)], 1) * .9   # 작은 스피커에서도 들리게 가운데 위를 조금 들어 올림
x = np.stack([f(f(x[:, c], 30), None, 10500) for c in (0, 1)], 1) * 1.45
x = np.where(np.abs(x) < .6, x, np.sign(x) * (.6 + .36 * np.tanh((np.abs(x) - .6) / .36)))   # 큰 타격의 꼭대기만 둥글게
k = np.arange(L) / SR; x *= np.clip((END - k) / 1.6, 0, 1)[:, None]; x = x[:int(END * SR)]
os.makedirs(OUT + 'Music', exist_ok=True); w = OUT + 'Music/_l.wav'
wavfile.write(w, SR, (x * 32767).astype(np.int16)); subprocess.run(['ffmpeg', '-v', 'error', '-y', '-i', w, '-c:a', 'libvorbis', '-q:a', '6', OUT + 'Music/BGM_Launch.ogg'], check=True); os.remove(w)
print('BGM_Launch', round(END, 2), '초')
