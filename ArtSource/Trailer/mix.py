# Музика трейлера (синтезована, тому без чужих прав) + звук гри -> wav. Запуск: python mix.py <папка кадрів> <out.wav>
import sys, os, wave
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from cut import CUTS, LENGTH
SR = 48000; N = int(LENGTH * SR); rng = np.random.default_rng(7)
music = np.zeros((N, 2)); drums = np.zeros((N, 2))

def put(bus, t, s, gain=1.0, pan=0.0):
    i = int(t * SR); s = s[:max(0, N - i)]
    bus[i:i + len(s), 0] += s * gain * np.sqrt((1 - pan) / 2); bus[i:i + len(s), 1] += s * gain * np.sqrt((1 + pan) / 2)

def hz(m): return 440 * 2 ** ((m - 69) / 12)

cache = {}
def pluck(m, dur=1.2, damp=0.5, bright=0.9, fade=0.996):
    key = (m, dur, damp, bright, fade)
    if key in cache: return cache[key]
    # Струна Карплуса-Стронга: рахуємо цілими періодами, тож numpy встигає
    p = SR / hz(m); n = int(p); x = rng.uniform(-1, 1, n)
    x = bright * x + (1 - bright) * np.roll(x, 1); x -= x.mean()
    x -= 0.85 * np.roll(x, n // 9)
    rows = []
    for _ in range(int(dur * SR / n) + 1):
        rows.append(x); x = fade * ((1 - damp) * x + damp * np.roll(x, 1))
    s = np.concatenate(rows)
    t = np.arange(int(dur * SR)) * (n / p); s = np.interp(t, np.arange(len(s)), s)
    s *= np.minimum(1, (dur * SR - np.arange(len(s))) / (0.05 * SR)); cache[key] = s / np.abs(s).max()
    return cache[key]

def low(s, f):
    S = np.fft.rfft(s); q = np.fft.rfftfreq(len(s), 1 / SR); return np.fft.irfft(S / (1 + (q / f) ** 4), len(s))
def high(s, f): return s - low(s, f)
def env(n, d): return np.exp(-np.arange(n) / (d * SR))

def kick():
    n = int(.35 * SR); t = np.arange(n) / SR; f = 46 + 110 * np.exp(-t * 32); return np.sin(2 * np.pi * np.cumsum(f) / SR) * env(n, .1) + .25 * high(rng.normal(size=n), 2500) * env(n, .004)
def snare():
    n = int(.3 * SR); t = np.arange(n) / SR; return .55 * high(rng.normal(size=n), 1200) * env(n, .06) + .6 * np.sin(2 * np.pi * 190 * t) * env(n, .045)
def clap():
    n = int(.25 * SR); s = high(low(rng.normal(size=n), 5000), 900); e = np.zeros(n)
    for d in (0, .011, .021): i = int(d * SR); e[i:] = np.maximum(e[i:], env(n - i, .012 if d < .02 else .07))
    return s * e
def hat(d=.022):
    n = int(.15 * SR); return high(rng.normal(size=n), 7500) * env(n, d)
def tom(f0):
    n = int(.6 * SR); t = np.arange(n) / SR; f = f0 * (1 + .6 * np.exp(-t * 20)); return np.sin(2 * np.pi * np.cumsum(f) / SR) * env(n, .17) + .08 * low(rng.normal(size=n), 900) * env(n, .03)
def crash():
    n = int(2.4 * SR); return high(rng.normal(size=n), 4200) * env(n, .55)
def boom():
    n = int(1.8 * SR); t = np.arange(n) / SR; f = 32 + 65 * np.exp(-t * 7); return np.tanh(1.6 * np.sin(2 * np.pi * np.cumsum(f) / SR)) * env(n, .5)
K, SN, CL, H, HO, CR, BO = kick(), snare(), clap(), hat(), hat(.07), crash(), boom()

def bass(m, d):
    n = int(d * SR); t = np.arange(n) / SR; f = hz(m); s = sum(np.sin(2 * np.pi * f * k * t) / k for k in range(1, 7)); return np.tanh(1.3 * low(s, 700)) * np.minimum(1, t / .005) * np.minimum(1, (d - t) / .02) * (0.65 + .35 * env(n, .12))
def power(m, d):
    s = pluck(m, d, .5, .9, .999) + pluck(m + 7, d, .5, .9, .999) + .7 * pluck(m + 12, d, .5, .9, .999); return low(np.tanh(5 * s), 3800) * np.minimum(1, (d * SR - np.arange(len(s))) / (.02 * SR))
def fiddle(m, d):
    n = int(d * SR); t = np.arange(n) / SR; v = 1 + .005 * np.sin(2 * np.pi * 5.6 * t) * np.minimum(1, t / .15); ph = np.cumsum(hz(m) * v) / SR
    return low(sum(np.sin(2 * np.pi * k * ph) / k for k in range(1, 12)), 4200) * np.minimum(1, t / .02) * np.minimum(1, (d - t) / .03)

G, C, D, E = 43, 48, 50, 40
TRIAD = {G: (55, 59, 62, 67, 71, 74), C: (55, 60, 64, 67, 72, 76), D: (54, 57, 62, 66, 69, 74), E: (52, 55, 59, 64, 67, 71)}
# Тихий вступ: лінива гітара
for b, ch in enumerate((G, C, G, D, G)):
    t = b * 2.0
    for i, k in enumerate((0, 2, 3, 4, 3, 2, 1, 2)): 
        if b == 4 and i > 3: break
        put(music, t + i * .25 + rng.uniform(0, .008), pluck(TRIAD[ch][k], 1.6, .5, .5, .997), .20 + .05 * (i == 0), (-.25, .25)[i % 2])
    put(music, t, pluck(ch, 1.9, .5, .4, .998), .28)
# Корова дістає дробовик: музика зривається, лишається низький гул
n = int(1.95 * SR); t = np.arange(n) / SR
scratch = np.sin(2 * np.pi * np.cumsum(900 * np.exp(-t[:int(.28 * SR)] * 9) + 80) / SR) * low(rng.normal(size=int(.28 * SR)), 3000)
put(music, 9.97, scratch / np.abs(scratch).max(), .35)
put(music, 10.0, (np.sin(2 * np.pi * 41 * t) + .5 * np.sin(2 * np.pi * 43.6 * t)) * (t / 1.95) ** 1.5, .33)
for i, x in enumerate((10.5, 11.0, 11.5)): put(drums, x, tom(62), .35 + .12 * i)

def groove(t0, bars, chords, lead=False, guitar=True):
    for b in range(bars):
        t, ch = t0 + b * 2.0, chords[b % len(chords)]
        for i in range(4):
            put(drums, t + i * .5, K, .85)
            if i % 2: put(drums, t + i * .5, SN, .62); put(drums, t + i * .5, CL, .42, .2)
            put(music, t + i * .5, bass(ch if i % 2 == 0 else ch - 5, .24), .34); put(music, t + i * .5 + .25, bass(ch, .2), .24)
        put(drums, t + .75, K, .5)
        for i in range(16): put(drums, t + i * .125, HO if i % 4 == 2 else H, .20 if i % 2 == 0 else .10, .35)
        roll = (0, 2, 3, 5, 1, 3, 4, 5) if b % 2 else (1, 3, 4, 5, 2, 3, 4, 5)
        for i in range(16): put(music, t + i * .125, pluck(TRIAD[ch][roll[i % 8]], .5, .4, 1., .988), .30 if i % 4 == 0 else .21, -.35)
        if guitar:
            for i, d in ((0, .45), (1.5, .22), (2, .45), (3.5, .22)): put(music, t + i * .5, power(ch, d), .085, -.7); put(music, t + i * .5 + .009, power(ch, d), .085, .7)
    if lead:
        riff = [(0, 74, .25), (.25, 76, .25), (.5, 79, .5), (1, 76, .25), (1.25, 74, .25), (1.5, 71, .5), (2, 72, .25), (2.25, 74, .25), (2.5, 76, .5), (3, 79, .25), (3.25, 76, .25), (3.5, 74, .5),
                (4, 74, .25), (4.25, 78, .25), (4.5, 81, .5), (5, 79, .25), (5.25, 78, .25), (5.5, 74, .5)]
        for x, m, d in riff: put(music, t0 + x, fiddle(m, d * .95), .11, .15)

put(drums, 11.9, BO, .5); put(drums, 12.0, CR, .28)
groove(12, 9, (G, G, C, D, G, E, C, D, G))
put(drums, 22, CR, .22); put(drums, 28, CR, .2)
for i in range(4): put(drums, 27.5 + i * .125, SN, .3 + .1 * i)
# Вихід кита: кроки, наростання, удар хвилі на 32.45
for i, x in enumerate((30.0, 30.5, 31.0, 31.5, 32.0)): put(drums, x, tom(50), .75); put(drums, x, BO, .22)
n = int(1.95 * SR); t = np.arange(n) / SR; rise = high(rng.normal(size=n), 1500) * (t / 1.95) ** 2.5; put(music, 30.5, rise, .17)
put(music, 30.5, np.sin(2 * np.pi * np.cumsum(90 * 2 ** (t / .975)) / SR) * (t / 1.95) ** 2, .12)
put(drums, 32.45, BO, .95); put(drums, 32.45, CR, .4); put(music, 32.45, power(G - 12, 1.3), .25)
for i in range(4): put(drums, 33.5 + i * .125, SN, .3 + .1 * i)
put(drums, 34, CR, .28); groove(34, 3, (G, C, D), lead=True)
# Фінальні акорди під логотип
for x, g in ((40.0, 1.), (43.0, .6), (43.25, .6), (43.5, 1.)):
    last = x in (40.0, 43.5); d = 2.6 if x == 40 else (1.5 if last else .2)
    put(drums, x, BO if last else K, .8 * g); put(drums, x, CR if last else SN, .33 * g)
    put(music, x, power(G, d), .13, -.6); put(music, x + .008, power(G, d), .13, .6)
    for k in TRIAD[G]: put(music, x + .012 * (k - 55) / 4, pluck(k, max(d, .3), .4, 1., .996), .22)
for i, k in enumerate((67, 71, 74, 76, 74, 71, 67, 62)): put(music, 41.5 + i * .1875, pluck(k, .6, .4, 1., .992), .3, -.2)

# Трохи простору навколо музики
m = music.copy(); m[:int(9.97 * SR)] *= 1.6
for d, g in ((.031, .16), (.053, .13), (.089, .1), (.137, .07)): i = int(d * SR); m[i:] += g * music[:-i][:, ::-1]
game = np.zeros((N, 2))
for start, shot, off, dur, gain in CUTS:
    a = np.fromfile(os.path.join(sys.argv[1], shot, "audio.f32"), np.float32).reshape(-1, 2).astype(float)
    a = a[int(off * SR):int((off + dur) * SR)]; f = np.ones(len(a)); k = int(.012 * SR); f[:k] = np.linspace(0, 1, k); f[-k:] = np.linspace(1, 0, k)
    i = int(start * SR); g = np.tanh(a * gain * (1.5 if 22 <= start < 28 else 1.1)) * f[:, None]; game[i:i + len(g)] += g
# Постріл корови має звучати найгучніше
i = int(11.88 * SR); j = int(12 * SR); game[i:j] *= 1.5

def rms(x): return 20 * np.log10(np.sqrt((x ** 2).mean()) + 1e-9)
mix = np.tanh((m * 1.15 + drums * .9 + game * .95) * .9) * .93
tail = int(.6 * SR); mix[-tail:] *= np.linspace(1, 0, tail)[:, None]
for a, b in ((0, 7), (7, 11.8), (12, 22), (22, 28), (28, 30), (30, 34), (34, 40), (40, 45)):
    q = slice(int(a * SR), int(b * SR)); print(f"{a:5}-{b:<5} music {rms(m[q] + drums[q]):6.1f} game {rms(game[q]):6.1f} mix {rms(mix[q]):6.1f} peak {np.abs(mix[q]).max():.2f}")
with wave.open(sys.argv[2], "wb") as w:
    w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes((mix * 32767).astype("<i2").tobytes())
