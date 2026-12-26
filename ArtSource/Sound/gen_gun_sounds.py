"""개인 화기 소리 (v225~v234 · 합성): 랜서 격발·명중·장전손잡이 · 브레이커 추적·점화 · 호넷 에너지 명중 · 재장전 손동작
   python3 gen_gun_sounds.py <Assets/Resources/Sound>   (numpy · scipy) → Arm/ · 같은 이름으로 바꿔 넣으면 됨
   원칙: 맞는 소리에는 쇠판 울림을 쓰지 않음 (사용자) · 볼트·탄창처럼 쇠가 맞물리는 소리는 25ms 안에 죽는 짧은 '철컥'만"""
import sys, os
import numpy as np
from scipy.io import wavfile
from scipy import signal
SR = 44100
OUT = (sys.argv[1] if len(sys.argv) > 1 else '../../Assets/Resources/Sound').rstrip('/\\') + '/Arm/'
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(225)
T = lambda d: np.arange(int(SR * d)) / SR
N = lambda t: rng.standard_normal(len(t))
E = lambda t, k, at=0.: np.exp(-np.maximum(t - at, 0) / k) * (t >= at)
def nz(x, p=1.): return x / (np.max(np.abs(x)) + 1e-9) * p
def f(x, lo=None, hi=None, o=2):
    s = signal.butter(o, [lo, hi], btype='band', fs=SR, output='sos') if lo and hi else signal.butter(o, lo or hi, btype='high' if lo else 'low', fs=SR, output='sos')
    return signal.sosfilt(s, x)
def tone(hz): return np.sin(2 * np.pi * np.cumsum(hz) / SR)
def saw(hz): p = np.cumsum(hz) / SR; return 2 * (p % 1) - 1
def sweep(x, lo, hi, w=512):
    fr, tt, Z = signal.stft(x, SR, nperseg=w, noverlap=w * 3 // 4); g = lambda v: np.interp(tt, np.arange(len(x)) / SR, v) if np.ndim(v) else np.full(len(tt), float(v))
    L, H = g(lo)[None], g(hi)[None]; F = np.maximum(fr[:, None], 1.); M = 1 / np.sqrt(1 + (L / F) ** 6) / np.sqrt(1 + (F / H) ** 6); y = signal.istft(Z * M, SR, nperseg=w, noverlap=w * 3 // 4)[1]
    return np.pad(y, (0, max(0, len(x) - len(y))))[:len(x)]
def ticks(t, n, a, b, dec, lo, hi):
    x = np.zeros(len(t))
    for _ in range(n): s = int(rng.uniform(a, b) * SR); x[min(s, len(t) - 1)] += rng.uniform(-1, 1) * np.exp(-(s / SR - a) / dec)
    return f(signal.lfilter([1], [1, -.72], x), lo, hi)
def room(x, d, lo, hi, mix):
    t = T(d); ir = f(N(t) * np.exp(-t / (d * .22)), lo, hi); ir /= np.sqrt((ir ** 2).sum()) + 1e-9
    return x + signal.fftconvolve(x, ir)[:len(x)] * mix
def loud(x):
    m = x if x.ndim == 1 else x.mean(1); y = f(m, 180, 9000, 1); k = max(1, int(SR * .06)); return np.sqrt(signal.fftconvolve(y ** 2, np.ones(k) / k, 'valid').max() if len(y) > k else (y ** 2).mean())
def save(n, x, L=.2, pk=.95, fade=.01):
    x = nz(np.asarray(x, float)); x = x * (L / (loud(x) + 1e-9)); m = np.max(np.abs(x))
    if m > pk: x = np.tanh(x / pk) * pk if m < pk * 2.2 else nz(np.tanh(x / m * 2.4), pk)
    k = int(SR * fade); e = np.ones(len(x)); e[-k:] = np.linspace(1, 0, k); x = x * (e if x.ndim == 1 else e[:, None])
    wavfile.write(OUT + n + '.wav', SR, (np.clip(x, -1, 1) * 32767).astype(np.int16)); print(f'{n:14s} {len(x)/SR:5.2f}s 크기 {loud(x):.3f} 최고 {np.abs(x).max():.2f}')
soft = lambda x, d=1.6: np.tanh(nz(x) * d)
st = lambda m, s: np.stack([m + s, m - s], 1)

# ── 쇠가 맞물림: 낮은 몸통 + 25ms 안에 죽는 쇳소리 ──
def clack(t, at, p=1., low=1., k=1.):
    y = f(N(t), 1500 * p, 7000) * E(t, .0022, at) * 1.3
    for hz, a, d in ((1870, .5, .011), (2930, .42, .008), (4410, .3, .006)): y += np.sin(2 * np.pi * hz * p * (t - at)) * E(t, d, at) * a
    return k * (y + low * (tone(205 * p * np.exp(-np.maximum(t - at, 0) / .03) + 92) * E(t, .03, at) * 1.5 + f(N(t), 260, 1300) * E(t, .014, at) * 1.2))
def scrape(t, a, b, lo, hi, k=1.):
    u = np.clip((t - a) / (b - a), 0, 1); on = (t >= a) & (t < b); return sweep(N(t), lo * (1 + .4 * u), hi * (.7 + .6 * u)) * on * np.sin(np.pi * np.clip(u, 0, 1) ** .8) ** .6 * k

# ── 브레이커 격발 (v234부터 · 파일 이름은 처음 만든 때의 lancer_fire 그대로): 귀를 때리는 파열 → 가슴을 치는 저음 → 멀리 굴러가는 꼬리 ──
for i, p in enumerate((1., .95), 1):
    t = T(2.3)
    crack = f(N(t), 1800, 11000) * E(t, .0035) * 2.6 + f(N(t), 700, 4200) * E(t, .011) * 2.2 + (np.where(t < .0011, 1, np.where(t < .0024, -1, 0))) * 2.6
    bark = f(N(t), 210 * p, 1300) * E(t, .055) * 2.6 + f(saw(150 * p * np.exp(-t / .06) + 55), None, 900) * E(t, .07) * 1.2
    boom = tone(128 * p * np.exp(-t / .055) + 39) * E(t, .24) * 3.2 + tone(62 * p * np.exp(-t / .2) + 30) * E(t, .42) * 1.4
    core = np.tanh((crack + bark + boom) * .62)
    tail = sweep(N(t), 60, 300 + 2600 * np.exp(-t / .2)) * np.minimum(1, t / .02) * np.exp(-t / .5) * .95
    echo = sum(a * np.interp(t - d, t, f(core, None, c), left=0) for d, a, c in ((.13, .30, 1700), (.27, .20, 1100), (.46, .13, 700), (.74, .08, 480)))
    wide = sweep(N(t), 120, 260 + 2200 * np.exp(-t / .3)) * np.minimum(1, t / .05) * np.exp(-t / .6) * .4
    save(f'lancer_fire_{i}', st(core + tail * .55 + echo, wide * .55), .36, .98, .2)
# 꿰뚫음: 쾅 하고 파고듦 → 안이 부서지며 반대쪽으로 쏟아짐 (쇳소리 없음)
for i, p in enumerate((1., .9), 1):
    t = T(.75)
    x = f(N(t), 500, 3800) * E(t, .006) * 1.8 + f(N(t), 90 * p, 700 * p) * E(t, .06) * 2.6 + tone(112 * p * np.exp(-t / .05) + 38) * E(t, .15) * 2.8
    x += f(N(t), 260, 2400) * E(t, .05, .045) * 1.5 + tone(74 * p * np.exp(-np.maximum(t - .045, 0) / .06) + 34) * E(t, .16, .045) * 1.4 + ticks(t, 60, .05, .5, .16, 700, 4200) * 1.5
    save(f'lancer_hit_{i}', f(room(soft(x, 2.4), .3, 110, 1300, .4), None, 5200), .33, .97, .1)
t = T(.16); save('bolt_up', soft(clack(t, .002, 1.12, .5, .8) + clack(t, .034, .92, .9)), .17)
t = T(.24); save('bolt_back', soft(scrape(t, .0, .075, 900, 3600, 1.1) + clack(t, .074, .8, 1.7, 1.5) + clack(t, .098, 1.05, .4, .45), 2.), .23)
t = T(.26); save('bolt_fwd', soft(scrape(t, .0, .05, 1100, 4200, 1.) + clack(t, .048, .72, 2.3, 1.8) + clack(t, .066, .95, .8, .7), 2.2), .27)
t = T(.18); save('bolt_down', soft(clack(t, .002, .98, .6, .6) + clack(t, .03, .84, 1.6, 1.3), 1.9), .22)
t = T(.55); save('case', f(soft(sum(k * (tone(np.full(len(t), h)) * E(t, .016, a) * .5 + f(N(t), 2200, 7500) * E(t, .003, a)) for a, k, h in ((.0, 1, 2300), (.13, .6, 2550), (.22, .35, 2420), (.28, .2, 2650)))), 700, 8000), .07)

# ── 재장전 손동작 ──
for i, p in enumerate((1., 1.12, .9), 1):   # 총을 휙 돌림: 장비 옷감 + 바람
    t = T(.2); u = t / .2; e = np.sin(np.pi * np.clip(u * 1.25, 0, 1)) ** 1.6; x = sweep(N(t), 260 * p, (700 + 3200 * e) * p) * e * 1.3 + ticks(t, 14, .02, .13, .08, 900, 4200) * .8
    save(f'swish_{i}', x, .1)
for i, p in enumerate((1., 1.1), 1):        # 손바닥으로 탁
    t = T(.14); x = f(N(t), 500, 3600) * E(t, .006) * 1.7 + tone(170 * p * np.exp(-t / .02) + 88) * E(t, .032) * 1.7 + f(N(t), 160, 900) * E(t, .02) * 1.3 + clack(t, .006, 1.05 * p, .5, .5)
    save(f'slap_{i}', soft(x, 2.), .2)
t = T(.2); save('tug', soft(clack(t, .0, 1.2, .5, .8) + scrape(t, .008, .09, 700, 3000, 1.1) + f(N(t), 200, 900) * E(t, .02, .085) * .8), .17)
t = T(.2); save('slam', soft(scrape(t, .0, .035, 800, 3400, .8) + clack(t, .034, .86, 2., 1.5) + tone(150 * np.exp(-np.maximum(t - .034, 0) / .03) + 60) * E(t, .05, .034) * 1.6, 2.2), .24)
t = T(.5); save('whirl', sum(clack(t, .42 * (i / 13) ** 1.7, 1.5, .15, (1 - i / 16)) for i in range(14)), .1)   # 실린더가 드르륵

# ── 브레이커: 추적 · 잠금 · 점화 ──
def beep(d, hz, k=.02): t = T(d); return (np.sin(2 * np.pi * hz * t) + .35 * np.sin(4 * np.pi * hz * t) + .15 * np.sin(6 * np.pi * hz * t)) * np.minimum(1, t / .002) * np.where(t < d - 2 * k, 1, np.exp(-np.maximum(t - d + 2 * k, 0) / (k * .7)))
save('seek', f(np.concatenate([beep(.035, 1180, .012), np.zeros(200)]), 400, 6000), .1, .9, .004)
save('locked', f(np.concatenate([beep(.05, 1480, .014), np.zeros(int(SR * .018)), beep(.11, 1980, .03)]), 400, 7000), .13, .9, .01)
t = T(.7); u = np.maximum(t - .012, 0); x = tone(90 * np.exp(-u / .07) + 44) * E(t, .12, .012) * 1.7 + f(N(t), 600, 4200) * E(t, .012, .0) * 1. + sweep(N(t), 220, 900 + 5200 * np.exp(-u / .13)) * np.minimum(1, u / .02) * np.exp(-u / .2) * 2.
save('ignite', st(soft(x, 1.9), sweep(N(t), 400, 700 + 3000 * np.exp(-u / .15)) * np.minimum(1, u / .03) * np.exp(-u / .22) * .3), .2, .95, .08)

# ── 호넷: 붉은 에너지가 지져 듦 ──
for i, p in enumerate((1., 1.14, .9), 1):
    t = T(.13); x = f(saw(1500 * p * np.exp(-t / .018) + 210), 200, 5200) * E(t, .022) * 1. + f(N(t) * (rng.random(len(t)) < .3), 1700, 8000) * E(t, .02, .004) * 1.4 + tone(240 * p * np.exp(-t / .02) + 90) * E(t, .024) * 1.2
    save(f'ember_{i}', soft(x, 1.7), .17)
t = T(.6); save('power', sum(f(saw((130 + 90 * i) * (1 + .7 * np.minimum(1, np.maximum(t - .1 * i, 0) / .12))), None, 2400) * E(t, .1, .1 * i) * np.minimum(1, np.maximum(t - .1 * i, 0) / .006) * (.7 + .2 * i) for i in range(3)), .12, .9, .05)   # 셀이 켜짐: 웅·웅·웅

# ══ v234 랜서 = 대구경 실탄 저격 ══ (사용자 12-27: "발로란트 오퍼레이터처럼 강력한 소리 · 타격감이 생명")
#   실제 소총 녹음을 재 보면 30Hz~7kHz가 고르게 세고(-14~-17dB) 처음 0.1초를 꽉 찬 채 버티다 꺼짐. v225 소리는 90~200Hz만 커서 대포처럼 들렸음
#   = 폭압파(프리들랜더) + 초음속 '딱' + 대역마다 따로 죽는 잡음 몸통 + 가슴을 치는 저음 → 눌러 뭉침 → 벽·선체에 부딪혀 돌아오는 꼬리
rng = np.random.default_rng(234)
def fried(t, at, T0, a=1.6): x = np.maximum(t - at, 0) / T0; return (1 - x) * np.exp(-a * x) * (t >= at)
def bp(x, lo, hi): return signal.sosfilt(signal.butter(3, [lo, hi], btype='band', fs=SR, output='sos'), x)
BANDS = ((34, 90), (90, 200), (200, 500), (500, 1200), (1200, 3000), (3000, 7000), (7000, 15000))
def body(t, hold, dec, g):   # hold초 버티다가 dec초로 꺼짐
    return sum(k * bp(N(t), lo, hi) / np.sqrt(np.mean(bp(N(t), lo, hi) ** 2)) * np.where(t < h, 1 - .25 * t / h, .75 * np.exp(-np.maximum(t - h, 0) / d)) for (lo, hi), h, d, k in zip(BANDS, hold, dec, g))
def refl(x, n, a, b, lo, hi, g):   # 가까운 벽에 부딪혀 돌아오는 짧은 반사들
    y = np.zeros(len(x))
    for _ in range(n):
        d = int(rng.uniform(a, b) * SR); y[d:] += f(x[:len(x) - d], None, rng.uniform(lo, hi), 1) * rng.choice([-1, 1]) * g * np.exp(-(d / SR - a) / ((b - a) * .5))
    return y
for i, p in enumerate((1., .96), 1):
    t = T(2.2)
    blast = fried(t, .0006, .0030 / p) * 3.4 - fried(t, .0052, .0046 / p) * 1.5 + fried(t, .0118, .0060) * .9
    crack = f(N(t), 2600, 15000) * E(t, .0032) * 2.6 + fried(t, 0, .00016, 1.) * 3. + f(N(t), 1500, 9000) * E(t, .010, .0035) * 1.7
    b = body(t, (.070, .068, .064, .060, .054, .040, .024), (.160, .115, .090, .076, .066, .058, .046), (.72, .86, 1.00, .92, .74, .64, .38))
    sub = np.sin(2 * np.pi * np.cumsum(118 * p * np.exp(-t / .045) + 43) / SR + .5 * np.pi) * E(t, .15) * 2.1
    dry = blast + crack + b * np.minimum(1, t / .0012) + sub
    dry = np.tanh((dry + refl(dry, 16, .004, .042, 1800, 9000, .16)) * 1.12)                      # 눌러 뭉침: 처음 0.1초가 한 덩어리
    dry = dry + .35 * np.tanh(f(dry, 90, 240) * 2.2) * E(t, .10)                                 # 가슴을 치는 대역
    dry = dry + .30 * np.tanh(f(dry, 1500, 5200) * 2.4) * E(t, .06)                              # 귀를 때리는 대역
    ir = lambda sd: (lambda n: sweep(n, 70, 380 + 5200 * np.exp(-t / .16)) * np.minimum(1, t / .012) * (np.exp(-t / .17) + .22 * np.exp(-t / .55)))(np.random.default_rng(sd).standard_normal(len(t)))
    wet = [signal.fftconvolve(f(dry, 60, None, 1), q / np.sqrt((q ** 2).sum()))[:len(t)] for q in (ir(1 + i), ir(11 + i))]
    slap = sum(a * np.interp(t - d, t, f(dry, 110, c), left=0) for d, a, c in ((.088, .20, 3200), (.171, .13, 2100), (.318, .085, 1300), (.560, .05, 800)))
    L, R = dry + slap + wet[0] * .62, dry + slap * .85 + wet[1] * .62
    save(f'lancer_shot_{i}', np.stack([L, R], 1), .42, .985, .25)
# 꿰뚫음에 얹는 소리: v225 명중음(낮은 쾅)은 그대로 두고, 그 위에 짧고 단단한 '퍽' + 부서져 쏟아지는 소리 (쇳소리 없음)
for i, p in enumerate((1., .92), 1):
    t = T(.7)
    x = fried(t, .0004, .0016 / p) * 2.2 + f(N(t), 1200, 7500) * E(t, .008) * 3.0 + f(N(t), 320 * p, 2200 * p) * E(t, .032) * 3.6 + tone(190 * p * np.exp(-t / .025) + 80) * E(t, .045) * 1.5
    x += f(N(t), 420, 3600) * E(t, .045, .034) * 1.8 + ticks(t, 80, .04, .45, .14, 900, 6000) * 2.6
    save(f'lancer_pierce_{i}', room(soft(x, 2.6), .28, 200, 3600, .34), .34, .97, .1)
# 장전손잡이: 쥠은 slap · 당김 = 무거운 노리쇠가 끝까지 끌려가 걸림 / 놓음 = 용수철이 쾅 되밀어 박음
def spring(t, a, b, hz, k): u = np.clip((t - a) / (b - a), 0, 1); return f(ticks(t, 26, a, b, 9., 900, 5200), 700, 6000) * k + sweep(N(t), hz * (.7 + .5 * u), hz * (1.6 + 1.2 * u)) * ((t >= a) & (t < b)) * np.sin(np.pi * u) ** .7 * k * .8
t = T(.34); save('rack_back', soft(scrape(t, .0, .098, 700, 3000, 1.25) + spring(t, .01, .1, 1500, .5) + clack(t, .096, .70, 2.4, 1.7) + clack(t, .118, .96, .7, .55) + tone(120 * np.exp(-np.maximum(t - .096, 0) / .03) + 58) * E(t, .06, .096) * 1.4, 2.2), .27)
t = T(.40); save('rack_fwd', soft(scrape(t, .0, .054, 900, 4200, 1.1) + spring(t, .0, .055, 2100, .6) + clack(t, .054, .62, 3.0, 2.2) + clack(t, .070, .88, 1.1, .8) + tone(130 * np.exp(-np.maximum(t - .054, 0) / .035) + 52) * E(t, .085, .054) * 2.2 + f(N(t), 1500, 5000) * E(t, .06, .075) * .16, 2.4), .33)
