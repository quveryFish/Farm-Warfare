"""Інструменти для звуків зі справжніх записів: вирізати, очистити від шуму, змішати, зберегти."""
import os
import sys
import wave

import numpy as np

RATE = 44100
HERE = os.path.dirname(os.path.abspath(__file__))
AUDIO = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "Audio"))
# Тека з розпакованими в npy записами, її готує decode.py
RAW = sys.argv[1]
rng = np.random.default_rng(3)


def smooth(x, low, high=None):
    """Смуга частот із м'якими краями."""
    f = np.fft.rfftfreq(len(x) + 4096, 1 / RATE)
    gain = 1 / (1 + (low / np.maximum(f, 1)) ** 6) if low else np.ones(len(f))
    if high:
        gain = gain / (1 + (f / high) ** 6)
    return np.fft.irfft(np.fft.rfft(x, len(x) + 4096) * gain)[:len(x)]


def denoise(x, noise, depth=1.6):
    """Прибирає рівний шум, зразок якого взято з тихого місця того ж запису."""
    size, hop = 1024, 256
    win = np.hanning(size)

    def frames(y):
        y = np.pad(y, (size, size * 2))
        return np.stack([y[i:i + size] * win for i in range(0, len(y) - size, hop)])

    floor = np.abs(np.fft.rfft(frames(noise), axis=1))[4:-8].mean(0) * depth
    spec = np.fft.rfft(frames(x), axis=1)
    level = np.abs(spec)
    gain = np.clip((level - floor) / (level + 1e-9), 0.03, 1)
    # Згладжуємо в часі, інакше шум «булькає»
    gain = np.maximum(gain, np.pad(gain, ((1, 1), (0, 0)))[:-2] * 0.7)
    out = np.zeros(len(spec) * hop + size)
    for i, f in enumerate(np.fft.irfft(spec * gain, axis=1)):
        out[i * hop:i * hop + size] += f * win
    return (out / 1.5)[size:size + len(x)]


def pitch(x, rate):
    """Більше 1 - вище й коротше."""
    return np.interp(np.arange(0, len(x) - 1, rate), np.arange(len(x)), x)


def fade(x, start=0.004, end=0.04):
    x = x.copy()
    a, b = max(int(start * RATE), 1), max(int(end * RATE), 1)
    x[:a] *= np.linspace(0, 1, a)
    x[-b:] *= np.linspace(1, 0, b) ** 2
    return x


def cut(name, start=0.0, end=None, rate=1.0, low=0, high=None, quiet=None, ends=(0.004, 0.04)):
    """Шматок запису, вирівняний до гучності 1."""
    x = np.load(os.path.join(RAW, name + ".npy")).astype(float)
    part = x[int(start * RATE):int(end * RATE) if end else None]
    if quiet:
        part = denoise(part, x[int(quiet[0] * RATE):int(quiet[1] * RATE)])
    if low or high:
        part = smooth(part, low, high)
    if rate != 1.0:
        part = pitch(part, rate)
    part = fade(part, *ends)
    return part / (np.abs(part).max() + 1e-9)


def mix(*layers):
    """(затримка, гучність, звук)"""
    length = max(int(d * RATE) + len(x) for d, _, x in layers)
    out = np.zeros(length)
    for d, g, x in layers:
        i = int(d * RATE)
        out[i:i + len(x)] += x * g
    return out


def room(x, length=0.5, wet=0.2, dull=3000):
    """Відлуння просто неба: рідкі м'які відбиття."""
    n = int(length * RATE)
    tail = smooth(rng.normal(0, 1, n), 120, dull) * np.exp(-np.linspace(0, 6, n))
    tail[:int(0.012 * RATE)] = 0
    tail /= np.sqrt((tail ** 2).sum())
    size = len(x) + n
    echo = np.fft.irfft(np.fft.rfft(x, size) * np.fft.rfft(tail, size), size)
    return np.pad(x, (0, n)) + echo * wet * np.abs(x).max() / (np.abs(echo).max() + 1e-9)


def boom(length, freq, drop=8.0):
    """Низький поштовх, якого мікрофони на записах майже не ловлять."""
    t = np.arange(int(length * RATE)) / RATE
    f = freq * (0.45 + 0.55 * np.exp(-t * drop))
    return np.sin(2 * np.pi * np.cumsum(f) / RATE) * np.exp(-t * 5 / length) * np.minimum(t / 0.002, 1)


def rumble(length, high, decay=5.0):
    n = int(length * RATE)
    x = smooth(rng.normal(0, 1, n), 35, high) * np.exp(-np.linspace(0, decay, n))
    return x / np.abs(x).max()


def press(x, drive):
    """Легке стиснення: щільніше й гучніше без різких піків."""
    return np.tanh(x / np.abs(x).max() * drive) / np.tanh(drive)


def save(folder, name, x, peak=0.9, length=None):
    if length:
        x = np.pad(x, (0, max(int(length * RATE) - len(x), 0)))[:int(length * RATE)]
    x = fade(x, 0.001, 0.03)
    # Тиша на початку відчувається як затримка
    loud = np.flatnonzero(np.abs(x) > np.abs(x).max() * 0.02)
    x = x[max(loud[0] - 60, 0):]
    x = x / np.abs(x).max() * peak
    path = os.path.join(AUDIO, folder, name + ".wav")
    with wave.open(path, "wb") as f:
        f.setparams((1, 2, RATE, len(x), "NONE", ""))
        f.writeframes((np.clip(x, -1, 1) * 32767).astype("<i2").tobytes())
    print("%-10s %-18s %.2fs rms %.3f" % (folder, name, len(x) / RATE, np.sqrt((x ** 2).mean())))
