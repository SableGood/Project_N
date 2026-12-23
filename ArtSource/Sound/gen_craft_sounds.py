# v117 함재기 애프터버너 소리 합성 (임시 · 같은 이름으로 바꿔 넣으면 됨) — 사용자: 예전 부스트 소리(ALA_Deploy를 높게)는 김빠짐
import numpy as np
from scipy.io import wavfile
from scipy import signal
SR = 44100
rng = np.random.default_rng(117)
import sys
OUT = (sys.argv[1] if len(sys.argv) > 1 else '../../Assets/Resources/Sound/Craft').rstrip('/\\') + '/'   # 실행: python gen_craft_sounds.py [출력 폴더] (numpy · scipy)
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

# ── 점화 (부스트 시작 · 0.9초): 쿵(아주 낮게 떨어짐) + 터지는 잡음 + 타닥거림 + 빠르게 차오르는 굉음 ──
d = 0.9
t = t_(d)
whump = np.sin(2 * np.pi * np.cumsum(95 * np.exp(-t / 0.07) + 38) / SR) * np.exp(-t / 0.22)
burst = lp(rng.standard_normal(len(t)), 2400, 2) * np.exp(-t / 0.05)
crk = np.zeros(len(t))
for _ in range(80):
    s0 = int(rng.uniform(0.0, 0.7) * SR)
    crk[s0] += rng.uniform(-1, 1) * np.exp(-s0 / SR / 0.3)
crk = bp(signal.lfilter([1], [1, -0.7], crk), 700, 6000)
roar_env = np.minimum(1, t / 0.12) * np.exp(-np.maximum(0, t - 0.25) / 0.45)
roar = bp(rng.standard_normal(len(t)), 120, 1600, 2) * roar_env
rumble = lp(rng.standard_normal(len(t)), 140, 3) * roar_env
x = whump * 1.6 + burst * 0.9 + crk * 1.8 + roar * 1.3 + rumble * 2.2
x *= np.minimum(1, t / 0.002)
x = np.tanh(norm(x, 1.0) * 1.8)
save('ab_ignite', x, 0.9)

# ── 지속 굉음 (2초 이음매 없는 반복): 낮은 울림 + 거친 굉음(느린 떨림) + 드문 타닥 ──
d = 2.0
n = int(SR * d)
t = np.arange(n) / SR
rum = circ_filter(rng.standard_normal(n), hi=150) * 3.2
roar = circ_filter(rng.standard_normal(n), lo=140, hi=1500)
flut = 1 + 0.18 * np.sin(2 * np.pi * 6 * t) + 0.1 * np.sin(2 * np.pi * 13 * t + 1.3)   # 6 · 13 Hz → 2초에 딱 맞음
hiss = circ_filter(rng.standard_normal(n), lo=2500, hi=7000) * 0.25
crk = np.zeros(n)
for _ in range(70):
    s0 = int(rng.uniform(0, 1) * n)
    crk[s0] += rng.uniform(-1, 1)
crk = circ_filter(np.real(np.fft.irfft(np.fft.rfft(crk) / (1 - 0.7 * np.exp(-2j * np.pi * np.fft.rfftfreq(n)))))[:n], lo=800, hi=6000) * 1.4
x = rum + roar * flut + hiss + crk
x = np.tanh(norm(x, 1.0) * 1.5)
save('ab_loop', x, 0.7)
