# Звук Shorts: голос Kokoro (Apache 2.0) + музика на інструментах із mix.py + звук гри. Запуск: python short_mix.py <кадри> <папка голосу> <out.wav>
import os, sys
here = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, here)
code = open(os.path.join(here, "mix.py"), encoding="utf-8").read().replace("from cut import", "from short_cut import")
a, b, c = code.index("# Тихий вступ"), code.index("def groove("), code.index("put(drums, 11.9")
exec(code[:a] + code[b:c])
from short_cut import VOICE, CUTS, LENGTH

# Крадькома: низькі щипки, поки корова прикидається
for i, k in enumerate((40, 47, 46, 47, 40, 47)): put(music, i * .5, pluck(k, .45, .45, .9, .99), .5); put(drums, i * .5 + .25, H, .16, .3)
put(drums, 1.5, tom(60), .5); put(drums, 3.0, tom(55), .6); put(drums, 3.25, tom(50), .7)
put(drums, 3.5, BO, .8); put(drums, 3.5, CR, .32)
groove(3.5, 7, (G, G, C, D, G, E, D))
for i, x in enumerate((17.9, 18.4, 18.9, 19.4, 19.9)): put(drums, x, tom(50), .75); put(drums, x, BO, .2)
n = int(2.0 * SR); t = np.arange(n) / SR; put(music, 18.4, high(rng.normal(size=n), 1500) * (t / 2) ** 2.5, .16)
put(drums, 20.4, BO, .95); put(drums, 20.4, CR, .35)
groove(20.5, 3, (G, C, D), lead=True)
put(drums, 26.5, BO, .8); put(drums, 26.5, CR, .3); put(music, 26.5, power(G, .95), .15, -.6); put(music, 26.508, power(G, .95), .15, .6)
for k in TRIAD[G]: put(music, 26.5 + .003 * (k - 55), pluck(k, .95, .4, 1., .996), .22)
music[int(17.55 * SR):int(17.9 * SR)] *= .0

def load(p):
    b = open(p, "rb").read(); i = b.index(b"fmt "); d = b.index(b"data"); raw = b[d + 8:]
    x = np.frombuffer(raw[:len(raw) // 4 * 4], "<f4") if b[i + 8] == 3 else np.frombuffer(raw, "<i2") / 32768.
    return np.interp(np.arange(len(x) * 2) / 2, np.arange(len(x)), x)
voice = np.zeros(N); talk = np.zeros(N)
for start, line, lead, parts in VOICE:
    x = load(os.path.join(sys.argv[2], f"{line:02d}_am_fenrir.wav")); x = x[int((lead - .03) * SR):int((lead + parts[-1][1] + .12) * SR)]
    x = high(x, 90); x = x + .35 * high(x, 2800); x *= .14 / np.sqrt((x ** 2).mean()); x = np.tanh(x * 1.6) / 1.25
    f = int(.02 * SR); x[-f:] *= np.linspace(1, 0, f); i = int((start - .03) * SR); voice[i:i + len(x)] += x; talk[i:i + len(x)] = 1
# Музика й гра стишуються, поки говорить голос
w = int(.12 * SR); duck = 1 - np.convolve(talk, np.ones(w) / w, "same")
game = np.zeros((N, 2))
for start, shot, off, dur, gain in CUTS:
    x = np.fromfile(os.path.join(sys.argv[1], shot, "audio.f32"), np.float32).reshape(-1, 2).astype(float)[int(off * SR):int((off + dur) * SR)]
    f = np.ones(len(x)); k = int(.012 * SR); f[:k] = np.linspace(0, 1, k); f[-k:] = np.linspace(1, 0, k); i = int(start * SR); game[i:i + len(x)] += np.tanh(x * gain) * f[:, None]
back = (music + drums * .9) * (.28 + .62 * duck)[:, None] + game * (.42 + .5 * duck)[:, None]
mix = np.tanh((back + voice[:, None] * 1.15) * .95) * .93; tail = int(.25 * SR); mix[-tail:] *= np.linspace(1, 0, tail)[:, None]
db = lambda x: 20 * np.log10(np.sqrt((x ** 2).mean()) + 1e-9)
for start, line, lead, parts in VOICE:
    q = slice(int(start * SR), int((start + parts[-1][1]) * SR)); print(f"{start:5.2f} voice {db(voice[q] * 1.15):6.1f} under {db(back[q]):6.1f} peak {np.abs(mix[q]).max():.2f}")
print("whole", round(db(mix), 1), "peak", round(float(np.abs(mix).max()), 2))
with wave.open(sys.argv[3], "wb") as o: o.setnchannels(2); o.setsampwidth(2); o.setframerate(SR); o.writeframes((mix * 32767).astype("<i2").tobytes())