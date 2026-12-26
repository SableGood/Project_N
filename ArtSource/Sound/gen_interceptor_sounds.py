"""요격 모듈 소리 (v154 · 합성) — 대형 포탑 소리(gen_mt_sounds.py)와 같은 재료(파열 · 쿵 · 내려가는 톱니 · 잡음)를 작고 짧게
   python3 gen_interceptor_sounds.py <Assets/Resources/Sound/In>   (numpy · scipy) · 같은 이름으로 바꿔 넣으면 됨"""
import sys, os
import numpy as np
from scipy.io import wavfile
from scipy import signal
SR = 44100
OUT = (sys.argv[1] if len(sys.argv) > 1 else '../../Assets/Resources/Sound/In').rstrip('/\\') + '/'
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(154)
T = lambda d: np.arange(int(SR * d)) / SR
N = lambda t: rng.standard_normal(len(t))
def norm(x, p=.89): return x / (np.max(np.abs(x)) + 1e-9) * p
def save(n, x, p=.85):
    k = int(SR * .004); x = norm(x, p); x[-k:] *= np.linspace(1, 0, k); wavfile.write(OUT + n + '.wav', SR, (x * 32767).astype(np.int16)); print(n, round(len(x) / SR, 3), 's')
def f(x, lo=None, hi=None, o=2):
    if lo and hi: s = signal.butter(o, [lo, hi], btype='band', fs=SR, output='sos')
    else: s = signal.butter(o, lo or hi, btype='high' if lo else 'low', fs=SR, output='sos')
    return signal.sosfilt(s, x)
def tone(hz): return np.sin(2 * np.pi * np.cumsum(hz) / SR)
def saw(hz): p = np.cumsum(hz) / SR; return 2 * (p % 1) - 1
def ticks(t, n, a, b, dec, lo, hi):
    x = np.zeros(len(t))
    for _ in range(n): s = int(rng.uniform(a, b) * SR); x[min(s, len(t) - 1)] += rng.uniform(-1, 1) * np.exp(-s / SR / dec)
    return f(signal.lfilter([1], [1, -.6], x), lo, hi)
def gun(n, d, f0, body, crackT, bodyT, thumpT, drive, metal=0.):   # 한 발: 딱 + 몸통 잡음 + 쿵 + 노리쇠
    t = T(d)
    x = f(N(t), 1800) * np.exp(-t / crackT) * .75 + f(N(t), *body) * np.exp(-t / bodyT) * 1.7 + tone(f0 * np.exp(-t / .03) + f0 * .5) * np.exp(-t / thumpT) * 1.25
    if metal: u = np.maximum(t - .035, 0); x += (t > .035) * f(N(t), 2200, 6500) * np.exp(-u / .006) * metal
    x *= np.minimum(1, t / .0005); save(n, f(np.tanh(norm(x, 1) * drive), None, 9000))
for i in (1, 2, 3): gun(f'light_{i}', .13, 128 + 9 * i, (320, 2900), .0022, .012, .022, 1.7)
for i in (1, 2): gun(f'rifle_{i}', .2, 104 + 8 * i, (220, 2300), .003, .022, .04, 1.9, .5)
for i in (1, 2, 3): gun(f'heavy_{i}', .22, 82 + 6 * i, (150, 1800), .0032, .026, .055, 2.3, .35)
t = T(.38); x = f(N(t), 1500) * np.exp(-t / .005) + f(N(t), 160, 2000) * np.exp(-t / .045) * 1.9 + tone(88 * np.exp(-t / .05) + 42) * np.exp(-t / .08) * 1.5 + ticks(t, 14, .01, .16, .08, 1500, 7000) * 1.4
save('shot', np.tanh(norm(x, 1) * 2.2))
def beam(n, d, up, f0, f1, zt, sub, subT, ring, tail, drive=1.7):   # 짧은 충전 → 방전
    t = T(d); u = np.clip(t / up, 0, 1); on = t >= up; v = np.maximum(t - up, 0)
    ch = f(saw(300 + 1900 * u ** 2), None, 4800) * u ** 2 * (~on) * .5
    z = f(saw(f0 * np.exp(-v / zt) + f1), None, 7500) * np.exp(-v / (zt * 2.2)) * on
    b = tone(sub * np.exp(-v / .06) + sub * .4) * np.exp(-v / subT) * on; c = f(N(t), 1500) * np.exp(-v / .004) * on
    r = sum(np.sin(2 * np.pi * q * v) * a * np.exp(-v / k) for q, a, k in ring) * on
    g = f(signal.lfilter([1], [1, -.8], (rng.random(len(t)) < tail * np.exp(-v / .16)) * rng.uniform(-1, 1, len(t))), 2000, 9000) * on
    save(n, np.tanh(norm(ch + z * .95 + b * 1.2 + c * .8 + r * .4 + g * 1.4, 1) * drive))
beam('beam_1', .34, .045, 2700, 210, .05, 120, .07, [(880, .4, .1), (1870, .25, .07)], .03)
beam('beam_2', .34, .045, 3000, 230, .046, 126, .07, [(932, .4, .1), (1990, .25, .07)], .03)
beam('beam_big', .85, .11, 3100, 120, .1, 84, .24, [(523, .5, .3), (1247, .3, .2), (2731, .15, .1)], .05, 2.1)
t = T(1.05); v = t   # 가속포: 대형 레일건 발사를 짧게 (파열 · 낮은 쿵 · 쇠 울림)
x = f(N(t), 900) * np.exp(-t / .005) * 1.3 + tone(112 * np.exp(-t / .1) + 40) * np.exp(-t / .26) * 1.7 + f(saw(2300 * np.exp(-t / .05) + 130), None, 5200) * np.exp(-t / .11) * .7
x += sum(np.sin(2 * np.pi * q * t) * a * np.exp(-t / k) for q, a, k in [(431, .4, .32), (1013, .3, .2), (2210, .14, .12)]) * .45 + f(N(t), 200, 1300) * np.exp(-t / .14) * .8 + ticks(t, 26, .03, .5, .2, 1800, 8000) * .8
save('accel', np.tanh(norm(x, 1) * 2.0))
t = T(.5); x = tone(105 * np.exp(-t / .07) + 46) * np.exp(-t / .1) * 1.8 + f(N(t), 120, 900) * np.exp(-t / .05) * 1.6 + f(N(t), 1500) * np.exp(-t / .003) * .5 + f(N(t), 500, 2600) * np.exp(-t / .12) * .22
save('grenade', np.tanh(norm(x, 1) * 1.8))
t = T(.75); w = 34 + 60 * np.exp(-t / .22)   # 그물: 쿵 + 강선이 풀리며 휘리릭
x = tone(98 * np.exp(-t / .07) + 44) * np.exp(-t / .09) * 1.6 + f(N(t), 130, 1000) * np.exp(-t / .045) * 1.3 + f(N(t), 1700, 5200) * (.5 + .5 * np.sin(2 * np.pi * np.cumsum(w) / SR)) ** 3 * np.exp(-t / .24) * np.minimum(1, t / .03) * 1.5
save('net', np.tanh(norm(x, 1) * 1.6))
t = T(.6); z = [(0, 1), (.045, .7), (.1, .8), (.17, .45)]   # 그물이 감김: 강선이 조여드는 짧은 마찰
x = sum((t >= a) * (f(N(t), 900, 4200) * np.exp(-np.maximum(t - a, 0) / .03) + sum(np.sin(2 * np.pi * q * np.maximum(t - a, 0)) * .22 * np.exp(-np.maximum(t - a, 0) / .05) for q in (640, 1130, 1790))) * k for a, k in z) + f(N(t), 1400, 3800) * np.exp(-t / .16) * .4
save('net_wrap', np.tanh(norm(x, 1) * 1.4), .8)
for i in (1, 2):   # 유도탄: 딱 + 쿵 + 쉬익 (대형 미사일보다 짧고 높게)
    t = T(.72); n = N(t); wh = np.zeros(len(t)); sg = 512
    for s in range(0, len(t) - sg, sg // 2): u = s / len(t); fc = 4200 * (1 - u) ** 1.7 + 800; wh[s:s + sg] += f(n[s:s + sg] * np.hanning(sg), fc * .6, min(fc * 1.5, 18000))
    wh *= np.minimum(1, t / .015) * np.exp(-t / (.2 + .03 * i))
    save(f'missile_{i}', np.tanh(norm(N(t) * np.exp(-t / .003) * .7 + tone((96 + 8 * i) * np.exp(-t / .12) + 40) * np.exp(-t / .09) * 1.1 + wh * 2.3, 1) * 1.5))
t = T(.42); e = np.minimum(1, t / .03) * np.clip((.42 - t) / .2, 0, 1)   # 플라스마 분사: 이어 붙여도 매끈한 쉭 + 낮은 떨림
x = (f(N(t), 350, 3600) + f(N(t), 3500, 9000) * .5 + f(saw(np.full(len(t), 92.)), None, 700) * .8 * (.7 + .3 * np.sin(2 * np.pi * 38 * t))) * e
save('plasma', np.tanh(norm(x, 1) * 1.5), .75)
for i in (1, 2):   # 작은 폭발
    t = T(1.05); x = f(N(t), 700) * np.exp(-t / .009) * .9 + tone((78 - 6 * i) * np.exp(-t / .2) + 34) * np.exp(-t / .24) * 1.6 + f(N(t), None, 620 - 80 * i, 3) * np.exp(-t / .26) * 2 + f(N(t), 350, 2600) * np.exp(-t / .08) * 1.1 + ticks(t, 46, .03, .7, .25, 1400, 7000) * 1.7
    save(f'exp_{i}', np.tanh(norm(x, 1) * 1.9))
t = T(.55); x = sum((t >= a) * (f(N(t), 700, 5200) * np.exp(-np.maximum(t - a, 0) / .007) * k) for a, k in [(0, 1.3), (.035, .7), (.06, .9), (.11, .5), (.19, .35)]) + tone(150 * np.exp(-t / .04) + 60) * np.exp(-t / .05) * .9 + ticks(t, 30, .02, .4, .15, 1200, 6500) * 1.3
save('crack', np.tanh(norm(x, 1) * 1.7))   # 바위가 갈라짐
