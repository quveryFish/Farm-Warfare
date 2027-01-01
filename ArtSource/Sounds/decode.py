# Запускається в Blender: aud читає ogg, mp3 і wav. Аргументи: тека звідки, тека куди
import aud, numpy as np, os, sys
src, dst = sys.argv[sys.argv.index("--") + 1:][:2]
os.makedirs(dst, exist_ok=True)
for root, _, files in os.walk(src):
    for f in sorted(files):
        if not f.lower().endswith((".ogg", ".mp3", ".wav", ".flac", ".aif", ".aiff")):
            continue
        name = os.path.relpath(os.path.join(root, f), src).replace("\\", "__").rsplit(".", 1)[0]
        out = os.path.join(dst, name + ".npy")
        if os.path.exists(out):
            continue
        try:
            s = aud.Sound(os.path.join(root, f)).rechannel(1).resample(44100, True)
            d = s.data()[:, 0].astype(np.float32)
            np.save(out, d)
            print("OK %s %.2fs peak %.2f" % (name, len(d) / 44100, np.abs(d).max()))
        except Exception as e:
            print("BAD", name, e)
