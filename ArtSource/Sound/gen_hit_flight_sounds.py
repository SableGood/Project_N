"""타격·피격 · 기체 비행 · 모함 기계 소리 (v165 · v166 · 합성)
   python3 gen_hit_flight_sounds.py <Assets/Resources/Sound>   (numpy · scipy) → Hit/ · Fly/ · Ship/ · 같은 이름으로 바꿔 넣으면 됨
   원칙: 쇠판을 때리는 울림(또렷한 배음)을 쓰지 않음 — 짧고 둔한 충격(낮은 쿵 + 부스러기) · 슈트 안에서 듣는 것처럼 높은 소리를 깎음 · 크기는 귀에 들리는 크기로 맞춤"""
import sys, os
import numpy as np
from scipy.io import wavfile
from scipy import signal
SR = 44100
OUT = (sys.argv[1] if len(sys.argv) > 1 else '../../Assets/Resources/Sound').rstrip('/\\') + '/'
for d in ('Hit', 'Fly', 'Ship'): os.makedirs(OUT + d, exist_ok=True)
rng = np.random.default_rng(165)
T = lambda d: np.arange(int(SR * d)) / SR
N = lambda t: rng.standard_normal(len(t))
E = lambda t, k, at=0.: np.exp(-np.maximum(t - at, 0) / k) * (t >= at)
def nz(x, p=1.): return x / (np.max(np.abs(x)) + 1e-9) * p
def f(x, lo=None, hi=None, o=2):
    s = signal.butter(o, [lo, hi], btype='band', fs=SR, output='sos') if lo and hi else signal.butter(o, lo or hi, btype='high' if lo else 'low', fs=SR, output='sos')
    return signal.sosfilt(s, x)
def tone(hz): return np.sin(2 * np.pi * np.cumsum(hz) / SR)
def saw(hz): p = np.cumsum(hz) / SR; return 2 * (p % 1) - 1
def sweep(x, lo, hi, w=1024):   # 시간에 따라 움직이는 띠 (lo·hi = 초 → Hz 배열 또는 수)
    fr, tt, Z = signal.stft(x, SR, nperseg=w, noverlap=w * 3 // 4); g = lambda v: np.interp(tt, np.arange(len(x)) / SR, v) if np.ndim(v) else np.full(len(tt), float(v))
    L, H = g(lo)[None], g(hi)[None]; F = np.maximum(fr[:, None], 1.); M = 1 / np.sqrt(1 + (L / F) ** 6) / np.sqrt(1 + (F / H) ** 6); y = signal.istft(Z * M, SR, nperseg=w, noverlap=w * 3 // 4)[1]
    return np.resize(np.pad(y, (0, max(0, len(x) - len(y)))), len(x)) if len(y) < len(x) else y[:len(x)]
def ticks(t, n, a, b, dec, lo, hi):
    x = np.zeros(len(t))
    for _ in range(n): s = int(rng.uniform(a, b) * SR); x[min(s, len(t) - 1)] += rng.uniform(-1, 1) * np.exp(-(s / SR - a) / dec)
    return f(signal.lfilter([1], [1, -.72], x), lo, hi)
def room(x, d, lo, hi, mix):   # 짧은 울림 (선체 안) — 또렷한 배음 없이 뭉갬
    t = T(d); ir = f(N(t) * np.exp(-t / (d * .22)), lo, hi); ir /= np.sqrt((ir ** 2).sum()) + 1e-9
    return x + signal.fftconvolve(x, ir)[:len(x)] * mix
def loud(x):   # 귀에 들리는 크기: 낮은 소리는 덜 셈 · 가장 큰 60ms
    m = x if x.ndim == 1 else x.mean(1); y = f(m, 180, 9000, 1); k = max(1, int(SR * .06)); e = np.sqrt(signal.fftconvolve(y ** 2, np.ones(k) / k, 'valid').max() if len(y) > k else (y ** 2).mean()); return e
def save(n, x, L=.2, pk=.92, fade=.01, loop=False):
    x = np.asarray(x, float); x = nz(x); g = L / (loud(x) + 1e-9); x = x * g
    m = np.max(np.abs(x))
    if m > pk: x = np.tanh(x / pk * 1.) * pk if m < pk * 2.2 else nz(np.tanh(x / m * 2.2), pk)
    if not loop: k = int(SR * fade); e = np.ones(len(x)); e[-k:] = np.linspace(1, 0, k); x = x * (e if x.ndim == 1 else e[:, None])
    wavfile.write(OUT + n + '.wav', SR, (np.clip(x, -1, 1) * 32767).astype(np.int16)); print(f'{n:16s} {len(x)/SR:5.2f}s 크기 {loud(x):.3f} 최고 {np.abs(x).max():.2f}')
soft = lambda x, d=1.6: np.tanh(nz(x) * d)

# ── 맞힘 (내가 쏜 것이 적·바위에 닿음) ──
for i, (p, b) in enumerate([(1., 1.), (1.12, .9), (.9, 1.1), (1.05, 1.2)], 1):   # 가벼운 장갑: 툭 (짧고 둔함)
    t = T(.15); x = f(N(t), 900, 4000) * E(t, .0024) * .8 + f(N(t), 190 * p, 1150 * p) * E(t, .016 * b) * 1.7 + tone(165 * p * np.exp(-t / .02) + 82) * E(t, .026) * 1.3 + ticks(t, 9, .008, .07, .03, 1100, 4300) * .8
    save(f'Hit/hull_{i}', f(soft(x), None, 5600), .2)
for i, p in enumerate((1., .9, 1.12), 1):   # 큰 탄·대형 포탑: 퍽 + 부스러기
    t = T(.4); x = f(N(t), 700, 3600) * E(t, .004) * .9 + f(N(t), 110 * p, 760 * p) * E(t, .045) * 2 + tone(98 * p * np.exp(-t / .045) + 46) * E(t, .085) * 1.7 + f(N(t), 350, 2300) * E(t, .02, .012) * .7 + ticks(t, 26, .02, .26, .09, 900, 4200) * 1.2
    save(f'Hit/heavy_{i}', f(room(soft(x, 1.9), .16, 150, 1500, .25), None, 5200), .22)
for i, p in enumerate((1., 1.14), 1):   # 약점: 껍질이 깨지고 안이 터짐 (툭-팍 + 지직)
    t = T(.24); x = f(N(t), 250 * p, 1500) * E(t, .012) * 1.5 + f(N(t), 1000 * p, 4800) * E(t, .011, .02) * 1.5 + tone(190 * p * np.exp(-t / .03) + 95) * E(t, .035) * 1.1 + f(N(t) * (rng.random(len(t)) < .12), 2200, 6500) * E(t, .05, .025) * 1.6 + f(saw(620 * p * np.exp(-t / .03) + 160), None, 2600) * E(t, .025, .018) * .35
    save(f'Hit/weak_{i}', f(soft(x, 1.8), None, 7200), .23)
for i, p in enumerate((1., .88, 1.15), 1):   # 바위: 푸석
    t = T(.2); x = f(N(t), 420 * p, 2600 * p) * E(t, .011) * 1.4 + tone(140 * p * np.exp(-t / .02) + 72) * E(t, .02) * .8 + ticks(t, 26, .004, .13, .05, 700, 4600) * 1.7
    save(f'Hit/rock_{i}', f(soft(x, 1.5), None, 6000), .17)
for i, p in enumerate((1., .87), 1):   # 처치: 우그러지며 안에서 터짐
    t = T(.7); x = tone(104 * p * np.exp(-t / .09) + 40) * E(t, .14) * 1.8 + f(N(t), 90, 600) * E(t, .1) * 1.9 + sum(f(N(t), 260 * p, 2300) * E(t, .014, a) * k for a, k in ((0, 1.3), (.045, .8), (.085, 1.), (.15, .6), (.23, .45))) + ticks(t, 52, .03, .5, .16, 800, 4600) * 1.5
    save(f'Hit/kill_{i}', f(room(soft(x, 2.1), .3, 120, 1200, .35), None, 5600), .25)
# ── 맞음 (정거장 · 기체) — 몸으로 느껴지는 낮은 쿵 ──
for i, p in enumerate((1., .9, 1.1), 1):
    t = T(.62); x = tone(74 * p * np.exp(-t / .06) + 40) * E(t, .15) * 1.9 + f(N(t), None, 300 * p, 3) * E(t, .085) * 2.4 + f(N(t), 260, 1200) * E(t, .02) * .8 + ticks(t, 22, .03, .36, .12, 600, 2800) * .7
    save(f'Hit/station_{i}', f(room(soft(x, 1.8), .45, 70, 700, .5), None, 3200), .2)
for i, p in enumerate((1., 1.12), 1):   # 기체 조종 중 피격: 더 가깝고 짧게
    t = T(.34); x = tone(104 * p * np.exp(-t / .04) + 52) * E(t, .075) * 1.8 + f(N(t), 150, 900) * E(t, .035) * 1.8 + f(N(t), 1000, 3600) * E(t, .004) * .7 + ticks(t, 16, .02, .2, .07, 900, 4000) * .9
    save(f'Hit/craft_{i}', f(soft(x, 1.8), None, 4600), .22)
for i, p in enumerate((1., .85, 1.18), 1):   # 데브리 부서짐
    t = T(.5); x = sum(f(N(t), 330 * p, 3000) * E(t, .012, a) * k for a, k in ((0, 1.3), (.03, .8), (.07, .9), (.13, .5))) + tone(112 * p * np.exp(-t / .04) + 50) * E(t, .06) * 1.1 + ticks(t, 60, .01, .34, .12, 600, 4400) * 1.9
    save(f'Hit/break_{i}', f(soft(x, 1.6), None, 5600), .17)
t = T(.75); c = 260 + 900 * np.exp(-t / .25)   # 적 폭탄 투하: 걸쇠 풀림 + 낮게 떨어지는 바람
x = tone(92 * np.exp(-t / .03) + 48) * E(t, .05) * 1.4 + f(N(t), 200, 1300) * E(t, .018) * 1.2 + sweep(N(t), c * .6, c * 1.5) * np.minimum(1, t / .08) * E(t, .26) * 1.7
save('Hit/bomb', soft(x, 1.5), .16)

# ── 기체 ──
def st(a, b, w=.5): return np.stack([a + b * w, a - b * w], 1)   # 가운데 + 옆 (넓게)
def circ(n, lo=None, hi=None, o=4):   # 이음매 없는 반복용 원형 필터 잡음
    X = np.fft.rfft(rng.standard_normal(n)); q = np.fft.rfftfreq(n, 1 / SR); g = np.ones(len(q))
    if lo: g = g / np.sqrt(1 + (lo / np.maximum(q, 1)) ** o)
    if hi: g = g / np.sqrt(1 + (q / hi) ** o)
    x = np.fft.irfft(X * g, n); return x / x.std()
D = 4.; n = int(SR * D); t = np.arange(n) / SR; Lq = lambda h: np.round(h * D) / D   # 4초에 딱 맞는 주파수
lfo = lambda hi: circ(n, None, hi, 6)
def whine(base, amps, wob=.0): return sum(a * np.sin(2 * np.pi * Lq(base * k) * t + rng.uniform(0, 6.28) + wob * np.sin(2 * np.pi * Lq(5.5) * t)) for k, a in amps)
def engine():
    mid = circ(n, 55, 130) * 1.15 + circ(n, 160, 760) * .72 * (1 + .16 * lfo(7)) + circ(n, 900, 2600) * .13 + whine(236, ((1, .3), (2, .2), (3.01, .1), (5.02, .05)), .3) * (1 + .1 * lfo(4))
    side = circ(n, 200, 1500) * .3 + circ(n, 1200, 4200) * .07; return st(np.tanh(mid * .55), side * .55)
save('Fly/engine', engine(), .16, loop=True)
def burner():
    r = circ(n, 95, 1150) * (1 + .22 * lfo(9)); r = r + .32 * (r ** 2 - 1) * (r > 0)   # 한쪽으로 치우친 파형 = 찢어지는 굉음
    mid = circ(n, 34, 105) * 1.5 + r * .9 + circ(n, 1300, 5200) * .16 * (1 + .3 * lfo(14)) + whine(118, ((1, .24), (2, .16), (4.02, .07)), .4)
    return st(np.tanh(mid * .62), (circ(n, 160, 1900) * .42 + circ(n, 1800, 6000) * .08) * .6)
save('Fly/burner', burner(), .2, loop=True)
def jet(): return st(np.tanh((circ(n, 380, 2600) * .8 + circ(n, 90, 260) * .5) * (1 + .1 * lfo(11)) * .6), circ(n, 700, 4200) * .2)
save('Fly/suitjet', jet()[: n // 2 * 2], .1, loop=True)
t = T(1.5); r = np.clip(t / .09, 0, 1)   # 점화: 훅 들이마심 → 쿵 → 굉음이 차오름
suck = sweep(N(t), 300 + 2600 * r, 900 + 5000 * r) * r ** 2 * (t < .09) * .6
hit = tone(74 * np.exp(-np.maximum(t - .09, 0) / .1) + 33) * E(t, .3, .09) * 2.1 + f(N(t), 300, 3800) * E(t, .03, .09) * 1.1
u = np.maximum(t - .09, 0); w = N(t); roar = sweep(w, 60, 900 + 4600 * np.exp(-u / .16)) * np.minimum(1, u / .05) * np.exp(-np.maximum(u - .5, 0) / .4) * 1.9
save('Fly/ignite', st(soft(suck + hit + roar, 2.), sweep(N(t), 250, 700 + 3600 * np.exp(-u / .2)) * np.minimum(1, u / .06) * np.exp(-u / .5) * .5), .25)
t = T(2.8); up = np.clip(t / .5, 0, 1); u = np.maximum(t - .5, 0)   # 사출: 레일이 끌어당기는 웅 → 튕겨 나감 → 멀어짐
rail = f(saw(46 + 210 * up ** 1.6), None, 1300) * up * (t < .5) * .7 + sweep(N(t), 200, 400 + 2200 * up) * up ** 1.5 * (t < .5) * .8 + tone(40 + 60 * up) * up * (t < .5) * .9
bang = tone(88 * np.exp(-u / .09) + 34) * E(t, .3, .5) * 2.3 + f(N(t), 240, 3000) * E(t, .035, .5) * 1.5
away = sweep(N(t), 55, 420 + 4200 * np.exp(-u / .38)) * np.minimum(1, u / .02) * np.exp(-u / .75) * 2.1
save('Fly/launch', st(soft(room(rail + bang + away, .5, 90, 1200, .3), 1.9), sweep(N(t), 200, 500 + 3600 * np.exp(-u / .45)) * np.minimum(1, t / .5) ** 2 * np.exp(-u / .7) * .6), .25)
t = T(2.4); d0 = (t - .4) * 5.2; dist = np.sqrt(d0 ** 2 + .55 ** 2); dop = 1 / (1 + .34 * d0 / dist); g = (.55 / dist) ** 1.25   # 곁을 스쳐 지나감 (0.4초에 가장 가까움 · 높이가 뚝 떨어짐)
eng = f(saw(92 * dop) + .7 * saw(139 * dop), None, 1500) * .55 + sweep(N(t), 90 * dop, 600 + 3800 * g) * 1.8 + tone(47 * dop) * .9
pan = np.clip(d0 / dist, -1, 1); m = soft(eng * g, 1.7); save('Fly/pass', np.stack([m * np.sqrt((1 - pan * .75) / 2), m * np.sqrt((1 + pan * .75) / 2)], 1), .25)
t = T(1.7); k = np.clip(t / 1.2, 0, 1) ** 1.3   # 예열: 터빈이 돌아 올라감
x = sum(a * tone((70 + 300 * k) * h) for h, a in ((1, .4), (2, .28), (3.02, .14), (5.03, .06))) * k + sweep(N(t), 120, 260 + 2100 * k) * k * 1.1 + tone(np.full(len(t), 46.)) * k * .5
save('Fly/warmup', st(soft(x, 1.3) * np.clip((1.7 - t) / .4, 0, 1), sweep(N(t), 200, 400 + 2600 * k) * k * .3 * np.clip((1.7 - t) / .4, 0, 1)), .15)
for i, p in enumerate((1., 1.16), 1):   # 자세 제어 분사: 칙
    t = T(.24); e = np.minimum(1, t / .004) * np.where(t < .07, 1, np.exp(-(t - .07) / .035)); x = sweep(N(t), 420 * p, 5200 * p * np.exp(-t / .12) + 900, 512) * e * 1.4 + tone(96 * p * np.exp(-t / .02) + 60) * E(t, .02) * .7 + f(N(t), 1400, 4500) * E(t, .002) * .5
    save(f'Fly/rcs_{i}', f(soft(x, 1.3), None, 6200), .12)

# ── 모함 · 정거장 기계 ──
def knock(t, at, p=1., k=1.): u = np.maximum(t - at, 0); return (tone(78 * p * np.exp(-u / .04) + 38) * E(t, .1, at) * 1.8 + f(N(t), 120 * p, 720 * p) * E(t, .035, at) * 1.6 + f(N(t), 700, 2400) * E(t, .006, at) * .5) * k
hall = lambda x, m=.55: room(x, 1.1, 60, 900, m)
t = T(1.6); x = knock(t, 0.) + knock(t, .13, .86, .8) + sweep(N(t), 900, 1500 + 3600 * np.exp(-np.maximum(t - .16, 0) / .3)) * np.minimum(1, np.maximum(t - .16, 0) / .03) * np.exp(-np.maximum(t - .16, 0) / .28) * .55
save('Ship/clamp', f(hall(soft(x, 1.6)), None, 5000), .2)
t = T(1.8); x = knock(t, 0., .8, 1.3) + knock(t, .05, .62, .8) + ticks(t, 30, .05, .8, .3, 400, 1900) * .5
save('Ship/seal', f(hall(soft(x, 2.), .8), None, 2600), .21)
t = T(2.9); e = np.minimum(1, t / .7) * np.clip((2.9 - t) / 1.1, 0, 1); x = f(N(t), 38, 170) * 1.6 * e + sweep(N(t), 260, 900 + 700 * np.sin(2 * np.pi * 1.7 * t) ** 2) * e * .5 + tone(np.full(len(t), 44.)) * e * .6
save('Ship/rise', st(soft(x, 1.4), f(N(t), 300, 1800) * e * .2), .14)
t = T(2.6); e = np.minimum(1, t / .18) * np.where(t < 2.05, 1, 0); e = np.convolve(e, np.ones(900) / 900, 'same'); gear = f(saw(51 + 7 * np.minimum(1, t / .5)), None, 420) * (1 + .22 * np.sin(2 * np.pi * 13 * t)) * .8 + f(N(t), 150, 900) * (.6 + .4 * np.sin(2 * np.pi * 13 * t)) * .32
x = gear * e + knock(t, .0, 1., .7) + knock(t, 2.05, .75, 1.3)
save('Ship/hatch', f(hall(soft(x, 1.5), .45), None, 3000), .17)
t = T(3.6); e = np.minimum(1, t / .35) * np.clip((3.6 - t) / .5, 0, 1); x = f(saw(38 + 22 * np.minimum(1, t / 1.2)), None, 360) * .8 + f(N(t), 200, 1100) * (np.maximum(0, np.sin(2 * np.pi * 9 * t)) ** 3) * .5 + f(N(t), 60, 220) * .4
save('Ship/winch', f(hall(soft(x * e, 1.4), .5), None, 2600), .15)
t = T(1.9); k = np.clip(t / 1.5, 0, 1); x = f(sum(saw((58 + 150 * k ** 1.7) * h) * a for h, a in ((1, 1.), (1.007, .8), (1.5, .5), (2.01, .35))), None, 1500) * (.15 + .85 * k) + sweep(N(t), 200, 300 + 2600 * k) * k * .6
save('Ship/charge', st(soft(x, 1.3) * np.clip((1.9 - t) / .25, 0, 1), f(N(t), 500, 2500) * k * .12 * np.clip((1.9 - t) / .25, 0, 1)), .15)
t = T(5.); k = np.clip(t / 1.8, 0, 1); k = k * k * (3 - 2 * k); e = k * np.clip((5. - t) / 2.2, 0, 1)   # 이온 추진: 낮은 화음이 차오름
ch = sum(a * (saw(np.full(len(t), h)) + saw(np.full(len(t), h * 1.006)) + saw(np.full(len(t), h * .994))) for h, a in ((41.2, 1.), (61.7, .7), (82.4, .5)))
x = sweep(ch, 25, 140 + 900 * k) * .5 + sweep(N(t), 45, 180 + 1300 * k) * 1.2 + tone(np.full(len(t), 34.)) * .9
save('Ship/ion', st(soft(x * e, 1.6), sweep(N(t), 220, 400 + 1800 * k) * e * .3), .2)
def jump(n, d, pre, sub, drop, tail, L):   # 도약: 빨려 듦 → 터짐 → 낮게 가라앉는 꼬리
    t = T(d); r = np.clip(t / pre, 0, 1); u = np.maximum(t - pre, 0); on = t >= pre
    a = sweep(N(t), 200 + 1400 * r ** 2, 500 + 5200 * r ** 2) * r ** 4 * (~on) * 1.1 + f(saw(60 + 340 * r ** 2.4), None, 2200) * r ** 4 * (~on) * .5
    b = tone(sub * np.exp(-u / drop) + 27) * np.exp(-u / (drop * 2.4)) * on * 2.4 + f(N(t), 180, 3400) * E(t, .03, pre) * 1.4 + f(N(t), 60, 420) * np.exp(-u / (drop * 1.6)) * on * 1.6 + sweep(N(t), 320, 500 + 2600 * np.exp(-u / tail)) * np.exp(-u / tail) * on * .55
    save(n, st(soft(room(a + b, .9, 80, 900, .5), 1.9), sweep(N(t), 300, 500 + 3000 * np.exp(-u / tail)) * (r ** 4 * (~on) + np.exp(-u / tail) * on) * .35), L)
jump('Ship/jump', 3.2, .42, 96, .3, .7, .25)   # 터지는 순간 = 0.42초
jump('Ship/arrive', 2.8, .03, 88, .34, .8, .25); jump('Ship/warp', 1.2, .03, 128, .13, .3, .17)   # 바로 터짐
