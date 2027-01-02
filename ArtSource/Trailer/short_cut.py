# Монтажний лист вертикального ролика для YouTube Shorts (1080x1920), час у секундах
FPS = 60
LENGTH = 27.5
# (початок, план, звідки в плані, тривалість, гучність звуку гри)
CUTS = [
    (0.0, "v_cow", 0.3, 3.0, 1.0), (3.0, "v_cow", 4.0, 0.7, 1.5), (3.7, "v_calm", 0.0, 4.5, 1.2), (8.2, "v_egg", 0.1, 2.0, 0.45), (10.2, "v_milk", 0.0, 1.5, 0.9), (11.7, "v_ball", 0.0, 2.6, 0.4),
    (14.3, "fp_rifle", 0.3, 0.95, 0.45), (15.25, "fp_bow", 0.2, 0.6, 1.0), (15.85, "fp_fork", 0.05, 0.85, 1.8), (16.7, "fp_pan", 0.0, 1.2, 1.5),
    (17.9, "v_whale", 0.5, 3.8, 0.45), (21.7, "v_dance", 0.0, 1.6, 0.4), (23.3, "v_end", 0.0, 4.2, 0.4)]
# (початок, номер рядка озвучки, де в ньому починається голос, [(від, до, текст)]); * перед словом - червоне
VOICE = [
    (0.10, 0, 0.22, [(0, 1.17, "This cow is *not a *cow.")]),
    (1.60, 1, 0.21, [(0, 1.25, "It's a player. With a *shotgun!")]),
    (3.95, 2, 0.24, [(0, 1.23, "This is *Farm *Warfare.") , (1.45, 4.02, "Everyone hides as an *animal among the *real *ones.")]),
    (8.35, 3, 0.22, [(0, 1.48, "Chickens throw *exploding *eggs.")]),
    (10.30, 4, 0.24, [(0, 1.11, "Cows blast you with *milk.")]),
    (11.85, 5, 0.22, [(0, 0.72, "And the hedgehog?"), (0.84, 1.71, "He's a *bowling *ball.")]),
    (14.40, 6, 0.23, [(0, 2.13, "Fight with *rifles, *crossbows, *pitchforks..."), (2.28, 3.25, "or a *frying *pan!")]),
    (18.05, 7, 0.22, [(0, 2.06, "Get *10 *kills in one life, and you come back..."), (2.38, 2.96, "as a *whale.")]),
    (21.85, 8, 0.22, [(0, 1.16, "And when you win? You *dance.")]),
    (23.60, 9, 0.20, [(0, 1.30, "So... which *animal would *you be?")])]
FLASHES = [(3.5, 0.25, .9), (20.4, 0.2, .4), (23.3, 0.2, .6)]

def captions():
    """Субтитри по кілька слів: час ділимо між словами за їхньою довжиною."""
    out = []
    for start, _, _, parts in VOICE:
        for a, b, text in parts:
            words = text.split(); size = [len(w.strip("*")) + 1.5 for w in words]; t = a; group = []
            for i, (w, k) in enumerate(zip(words, size)):
                if not group: t0 = t
                group.append(w); t += (b - a) * k / sum(size)
                full = len(" ".join(group)) + len(words[i + 1] if i + 1 < len(words) else "") > 15
                if full or w[-1] in ".?!," or i == len(words) - 1: out.append([start + t0, start + t, " ".join(group).rstrip(",")]); group = []
    for i, c in enumerate(out):
        # Без миготіння: напис тримається до наступного, якщо пауза коротка
        gap = (out[i + 1][0] if i + 1 < len(out) else LENGTH) - c[1]; c[1] += gap if gap < .35 else .25
    out.append([25.3, LENGTH, "*Comment below!"])
    return out

if __name__ == "__main__":
    import json, sys
    json.dump([c[2] for c in captions()], open(sys.argv[1], "w", encoding="utf-8"))
    for c in captions(): print(f"{c[0]:.2f}-{c[1]:.2f} {c[2]}")