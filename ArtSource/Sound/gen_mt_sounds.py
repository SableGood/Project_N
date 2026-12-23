# v110 유인 포탑 소리 합성 · v112 맞힘(철판)·처치·레일건 맞힘(무겁게) 추가 · v115 맞힘을 울림 없는 둔탁한 소리로 (임시 · 사용자가 나중에 바꿀 수 있게 파일 이름만 맞추면 됨)
import numpy as np
from scipy.io import wavfile
from scipy import signal
SR = 44100
rng = np.random.default_rng(110)
import sys
OUT = (sys.argv[1] if len(sys.argv) > 1 else '../../Assets/Resources/Sound/MT').rstrip('/\\') + '/'   # 실행: python gen_mt_sounds.py [출력 폴더] (numpy · scipy)
import os; os.makedirs(OUT, exist_ok=True)

def t_(d): return np.arange(int(SR * d)) / SR
def norm(x, peak=0.89):
    m = np.max(np.abs(x)) + 1e-9
    return x / m * peak
def save(name, x, peak=0.89):
    x = norm(x, peak)
    wavfile.write(OUT + name + '.wav', SR, (x * 32767).astype(np.int16))
    print(name, round(len(x) / SR, 3), 's')
def bp(x, lo, hi, order=2):
    sos = signal.butter(order, [lo, hi], btype='band', fs=SR, output='sos'); return signal.sosfilt(sos, x)
def lp(x, f, order=2):
    sos = signal.butter(order, f, btype='low', fs=SR, output='sos'); return signal.sosfilt(sos, x)
def hp(x, f, order=2):
    sos = signal.butter(order, f, btype='high', fs=SR, output='sos'); return signal.sosfilt(sos, x)
def circ_filter(x, lo=None, hi=None):
    # FFT 원형 필터 (이음매 없는 반복용)
    X = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / SR)
    g = np.ones_like(f)
    if lo: g *= 1 / np.sqrt(1 + (lo / np.maximum(f, 1)) ** 4)
    if hi: g *= 1 / np.sqrt(1 + (f / hi) ** 4)
    return np.fft.irfft(X * g, len(x))
def sweep(f0, f1, d, curve=1.0):
    t = t_(d); u = (t / d) ** curve
    f = f0 + (f1 - f0) * u
    return np.sin(2 * np.pi * np.cumsum(f) / SR), f
def env(d, a, dec, sustain=0.0):
    t = t_(d)
    e = np.minimum(1, t / max(a, 1e-4)) * (np.exp(-np.maximum(0, t - a) / dec) * (1 - sustain) + sustain)
    return e

# ── 개틀링 연사 반복 (초당 60발 · 0.5초 = 30발 · 이음매 없음) ──
rate = 60; n_per = SR // rate; shots = 30
loop = np.zeros(n_per * shots)
for i in range(shots):
    s = i * n_per
    k = np.arange(n_per) / SR
    a = 0.8 + 0.2 * rng.random()
    burst = rng.standard_normal(n_per) * np.exp(-k / 0.0035) * a
    thump = np.sin(2 * np.pi * (90 + 10 * rng.random()) * k) * np.exp(-k / 0.009) * 0.9 * a
    click = np.zeros(n_per); click[:6] = [1, -0.8, 0.6, -0.4, 0.2, -0.1]
    loop[s:s + n_per] += burst + thump + click * 0.6
body = circ_filter(loop, lo=40, hi=2600)
grit = circ_filter(loop, lo=1800, hi=7000) * 0.35
whine = np.sin(2 * np.pi * 1320 * np.arange(len(loop)) / SR) * 0.03   # 1320Hz × 0.5초 = 정수 주기
sub = np.sin(2 * np.pi * rate * np.arange(len(loop)) / SR) * 0.35         # 초당 60발 = 60Hz 몸통 (BRRRT)
x = body + grit + whine + sub * np.max(np.abs(body)) * 0.6
x = np.tanh(norm(x, 1.0) * 2.2)
save('gat_loop', x, 0.85)

# 돌기 시작 (예열): 낮은 회전음이 빨리 올라감 + 철컥거림이 빨라짐
d = 0.42
w, f = sweep(180, 1320, d, 0.6)
t = t_(d)
clk_rate = 8 + 50 * (t / d) ** 1.5
ph = np.cumsum(clk_rate) / SR
clicks = (np.diff(np.floor(ph), prepend=0) > 0).astype(float)
clicks = signal.lfilter([1], [1, -0.6], clicks * rng.uniform(0.6, 1, len(t)))
x = w * 0.5 * (t / d) + bp(clicks, 800, 6000) * 1.2 + bp(rng.standard_normal(len(t)), 300, 3000) * 0.05 * (t / d)
x *= np.minimum(1, t / 0.03)
save('gat_spin', x, 0.6)

# 멈춤 꼬리: 낮은 울림(메아리) + 몇 발의 잔향 + 회전음이 내려감
d = 1.6
t = t_(d)
rum = lp(rng.standard_normal(len(t)), 260, 3) * np.exp(-t / 0.42)
echo = np.zeros(len(t))
L = len(loop) // 2
for j in range(3):
    s = int(SR * (0.05 + j * 0.16)); seg = lp(loop[:L], 900) * (0.45 ** (j + 1))
    echo[s:s + L] += seg[:max(0, min(L, len(t) - s))]
wd, f = sweep(1320, 150, 1.2, 0.5)
wdown = np.zeros(len(t)); wdown[:len(wd)] = wd * np.exp(-t_(1.2) / 0.35) * 0.18
x = rum * 1.2 + echo * 0.8 + wdown
x *= np.minimum(1, t / 0.005)
save('gat_tail', x, 0.7)

# ── 미사일 발사: 딱 소리 + 쿵 + 쉬익 (두 가지) ──
for v in (1, 2):
    d = 1.1
    t = t_(d)
    crack = rng.standard_normal(len(t)) * np.exp(-t / 0.004)
    f0 = 75 if v == 1 else 62
    thump = np.sin(2 * np.pi * np.cumsum(f0 * np.exp(-t / 0.25) + 30) / SR) * np.exp(-t / 0.16)
    n = rng.standard_normal(len(t))
    whoosh = np.zeros(len(t))
    # 쉬익: 띠 통과 잡음의 가운데 주파수가 3.2k → 500Hz로 내려감 (조각마다)
    seg = 512
    for s in range(0, len(t) - seg, seg // 2):
        u = s / len(t)
        fc = 3200 * (1 - u) ** 1.6 + 500
        blk = bp(n[s:s + seg] * np.hanning(seg), fc * 0.6, min(fc * 1.5, 18000), 2)
        whoosh[s:s + seg] += blk
    whoosh *= env(d, 0.02, 0.35 if v == 1 else 0.45)
    x = crack * 0.9 + thump * 1.3 + whoosh * 2.2
    x = np.tanh(norm(x, 1.0) * 1.6)
    save(f'msl_launch_{v}', x, 0.85)

# ── 큰 폭발 (두 가지): 터짐 + 낮은 쿵 + 울림 + 타닥 ──
for v in (1, 2):
    d = 2.2
    t = t_(d)
    crack = hp(rng.standard_normal(len(t)), 600) * np.exp(-t / 0.012)
    boom = np.sin(2 * np.pi * np.cumsum(55 * np.exp(-t / 0.5) + (28 if v == 1 else 24)) / SR) * np.exp(-t / 0.55)
    rumble = lp(rng.standard_normal(len(t)), 420 if v == 1 else 320, 3) * np.exp(-t / 0.7)
    mid = bp(rng.standard_normal(len(t)), 300, 2500) * np.exp(-t / 0.18)
    crk = np.zeros(len(t))
    for _ in range(140):
        s = int(rng.uniform(0.05, 1.6) * SR)
        crk[s] += rng.uniform(-1, 1) * np.exp(-s / SR / 0.6)
    crk = bp(crk, 1500, 8000)
    x = crack * 0.8 + boom * 1.6 + rumble * 2.0 + mid * 0.9 + crk * 2.5
    x = np.tanh(norm(x, 1.0) * 1.8)
    save(f'exp_heavy_{v}', x, 0.9)

# ── 레일건 충전 1.5초: 오르는 톱니파 + 빨라지는 떨림 + 늘어나는 지직 ──
d = 1.5
t = t_(d)
u = t / d
f = 160 + 1700 * u ** 1.7
ph = np.cumsum(f) / SR
saw = 2 * (ph % 1) - 1
saw = lp(saw, 5000)
trem = 0.65 + 0.35 * np.sin(2 * np.pi * np.cumsum(6 + 44 * u ** 2) / SR)
tone2 = np.sin(2 * np.pi * ph * 1.5) * 0.4
crackle = bp(rng.standard_normal(len(t)) * (rng.random(len(t)) < 0.004 + 0.05 * u ** 2), 2000, 9000) * 3
x = (saw * 0.6 + tone2) * trem * (0.25 + 0.75 * u) + crackle * u
x *= np.minimum(1, t / 0.05)
save('rail_charge', x, 0.7)

# ── 레일건 발사 2.4초: 딱(강한 파열) + 쿵(아주 낮게) + 내려가는 쩡~ + 쇠 울림 + 지직 꼬리 ──
d = 2.4
t = t_(d)
crack = hp(rng.standard_normal(len(t)), 900) * np.exp(-t / 0.006) * 1.4
sub = np.sin(2 * np.pi * np.cumsum(95 * np.exp(-t / 0.18) + 32) / SR) * np.exp(-t / 0.6)
zf = 3200 * np.exp(-t / 0.09) + 140
zph = np.cumsum(zf) / SR
zap = (2 * (zph % 1) - 1) * np.exp(-t / 0.25)
zap = lp(zap, 7000)
ring = sum(np.sin(2 * np.pi * fr * t) * a * np.exp(-t / tau) for fr, a, tau in [(523, 0.5, 0.9), (1247, 0.35, 0.6), (2731, 0.2, 0.35), (4102, 0.1, 0.2)])
gate = (rng.random(len(t)) < 0.02 * np.exp(-t / 0.5)).astype(float)
tail = bp(signal.lfilter([1], [1, -0.85], gate * rng.uniform(-1, 1, len(t))), 1800, 9000) * 1.5
air = bp(rng.standard_normal(len(t)), 200, 1500) * np.exp(-t / 0.35) * 0.8
x = crack + sub * 1.8 + zap * 0.9 + ring * 0.5 + tail + air
x = np.tanh(norm(x, 1.0) * 2.0)
save('rail_fire', x, 0.92)

# 레일건 맞힘 (v112 더 무겁게): 강한 파열 + 아주 낮은 쿵 + 쇠가 뚫리는 쨍 (비조화 배음) + 내려가는 지직 + 타닥 꼬리
d = 1.1
t = t_(d)
crack = hp(rng.standard_normal(len(t)), 1000) * np.exp(-t / 0.008) * 1.5
thud = np.sin(2 * np.pi * np.cumsum(80 * np.exp(-t / 0.12) + 34) / SR) * np.exp(-t / 0.28)
clang = sum(np.sin(2 * np.pi * fr * t + rng.uniform(0, 6)) * a * np.exp(-t / tau) for fr, a, tau in [(611, 0.6, 0.35), (1433, 0.45, 0.22), (2290, 0.3, 0.14), (3877, 0.2, 0.08)])
zap = sweep(3000, 200, d, 0.35)[0] * np.exp(-t / 0.16) * 0.7
fizz = bp(rng.standard_normal(len(t)) * (rng.random(len(t)) < 0.04 * np.exp(-t / 0.4)), 2500, 9000) * 2.5
x = crack + thud * 1.9 + clang * 0.8 + zap + fizz
x = np.tanh(norm(x, 1.0) * 2.0)
save('rail_hit', x, 0.9)

# v112 개틀링 맞힘 → v115 다시 (사용자: v112 소리가 귀여움 = 쇠 울림 배음이 '띵'처럼 들림) — 울림 없는 둔탁한 장갑 타격 세 가지
#   딱(아주 짧은 고음 잡음) + 퍽(중저음 잡음을 일그러뜨림) + 쿵(내려가는 저음) + 부스러기 타닥 · 음정 있는 배음 없음
for v, (blo, bhi), f0 in ((1, (220, 1400), 135), (2, (300, 1800), 150), (3, (180, 1150), 120)):
    rng.standard_normal(len(t_(0.22))); [rng.uniform(0, 6) for _ in range(4)]; rng.standard_normal(len(t_(0.22)))   # 뒤 소리(처치)가 바뀌지 않게 예전 난수 소비를 그대로
    hr = np.random.default_rng(1150 + v)
    d = 0.2
    t = t_(d)
    crack = hp(hr.standard_normal(len(t)), 2200) * np.exp(-t / 0.0025)
    body = lp(np.tanh(bp(hr.standard_normal(len(t)), blo, bhi, 2) * 2.2), 2600) * np.exp(-t / 0.024)
    thump = np.sin(2 * np.pi * np.cumsum(f0 * np.exp(-t / 0.03) + 55) / SR) * np.exp(-t / 0.045)
    deb = np.zeros(len(t))
    for _ in range(9):
        s0 = int(hr.uniform(0.018, 0.12) * SR)
        deb[s0] += hr.uniform(-1, 1) * np.exp(-s0 / SR / 0.06)
    deb = lp(signal.lfilter([1], [1, -0.6], deb), 4000)
    x = crack * 0.55 + body * 1.9 + thump * 0.75 + deb * 1.6
    x *= np.minimum(1, t / 0.0004)
    x = lp(np.tanh(norm(x, 1.0) * 1.5), 6000)
    save(f'hit_metal_{v}', x, 0.85)

# v112 처치 (두 가지): 쿵 + 찌그러지는 쇳소리 (내려가는 비조화음) + 부서지는 잡음 + 파편 타닥
for v in (1, 2):
    d = 1.0
    t = t_(d)
    boom = np.sin(2 * np.pi * np.cumsum(70 * np.exp(-t / 0.2) + (32 if v == 1 else 27)) / SR) * np.exp(-t / 0.35)
    crunch = np.tanh(bp(rng.standard_normal(len(t)), 250, 3200, 2) * 4) * np.exp(-t / 0.12)
    gf = (430 if v == 1 else 360) * np.exp(-t / 0.5) + 90
    groan = np.sin(2 * np.pi * np.cumsum(gf) / SR) * np.sin(2 * np.pi * np.cumsum(gf * 1.47) / SR) * np.exp(-t / 0.3)
    deb = np.zeros(len(t))
    for _ in range(60):
        s0 = int(rng.uniform(0.04, 0.8) * SR)
        deb[s0] += rng.uniform(-1, 1) * np.exp(-s0 / SR / 0.35)
    deb = bp(signal.lfilter([1], [1, -0.7], deb), 1200, 7000)
    x = boom * 1.7 + crunch * 1.1 + groan * 0.6 + deb * 3
    x *= np.minimum(1, t / 0.002)
    x = np.tanh(norm(x, 1.0) * 1.9)
    save(f'kill_{v}', x, 0.9)

# 잠금 삑 (짧게)
d = 0.07
t = t_(d)
x = np.sign(np.sin(2 * np.pi * 1760 * t)) * 0.5 + np.sin(2 * np.pi * 3520 * t) * 0.3
x = lp(x, 6000) * np.minimum(1, t / 0.004) * np.minimum(1, (d - t) / 0.01)
save('lock', x, 0.5)
