"""Голоси тварин і звуки здібностей зі справжніх записів. Звідки вони, написано в SOURCES.md.

python build_farm.py <тека з npy>
"""
import numpy as np

from cut import RATE, boom, cut, fade, mix, press, rng, room, rumble, save


def voices():
    """По кілька голосів на вид: стадо з однаковим криком звучить як запис."""
    hum = dict(low=260, quiet=(3.5, 5.2))
    geese = dict(low=300, quiet=(3.0, 5.0))
    turkey = dict(low=280, quiet=(2.0, 3.8))
    fox = dict(low=400, quiet=(3.0, 4.0))
    return {
        "Goat": [cut("bsb0279", 0.03, 1.1, low=180), cut("bsb1380", 0.0, 1.2, low=150), cut("bsb0279", 0.03, 1.1, 0.87, low=180)],
        "Sheep": [cut("bsb2343", low=120), cut("bsb2345", low=120), cut("bsb2348", low=120)],
        "Horse": [cut("bsb0863", 0.08, 2.0, low=90), cut("bsb0863", 0.08, 2.0, 0.88, low=90)],
        "Cow": [cut("bsb0546", 0.9, 2.35), cut("bsb0546", 3.3, 5.2), cut("bsb2383", 0.6, 2.7), cut("bsb2382", 0.7, 2.4)],
        "Pig": [cut("bsb1658", 0.03, 0.82, low=80), cut("bsb1658", 2.03, 2.86, low=80), cut("bsb1659", 1.9, 2.62, low=80), cut("bsb1658", 1.28, 2.0, low=80)],
        "Dog": [cut("bsb2954", 0.03, 0.66, low=90), cut("bsb2954", 8.0, 8.62, low=90), cut("bsb2955", 0.0, 0.5, low=90), cut("bsb2954", 2.42, 2.72, low=90)],
        "Cat": [cut("bsb1890", 0.15, 2.0, low=120), cut("bsb0494", 0.02, 0.5, low=150), cut("bsb0926", 5.6, 6.5, low=200), cut("bsb0926", 12.9, 13.7, low=200)],
        "Chicken": [cut("bsb0453", 0.03, 0.78, low=200), cut("bsb0978", 12.7, 13.9, low=200, quiet=(0.0, 2.0)), cut("bsb0453", 1.46, 2.32, low=200), cut("bsb0978", 18.5, 19.55, low=200, quiet=(0.0, 2.0))],
        "Duck": [cut("bsb0276", 5.35, 6.3, **hum), cut("bsb0276", 0.36, 1.2, **hum), cut("bsb0276", 18.2, 19.2, **hum)],
        "Goose": [cut("goose_4", 5.35, 6.0, **geese), cut("goose_4", 12.25, 12.9, **geese), cut("goose_4", 11.25, 11.65, **geese), cut("goose_4", 6.12, 6.9, **geese)],
        "Turkey": [cut("turkey_2", 9.5, 10.5, **turkey), cut("turkey_2", 0.64, 1.6, **turkey), cut("turkey_2", 4.1, 5.15, **turkey)],
        "Fox": [cut("fox_9", 0.64, 1.3, **fox), cut("fox_9", 4.22, 4.8, **fox), cut("fox_9", 7.6, 8.2, **fox)],
        "Hedgehog": [cut("bsb0941", 5.1, 5.86, low=900), cut("bsb0941", 4.5, 5.0, low=900), cut("bsb0941", 10.38, 11.12, low=900)],
        "Mouse": [cut("bsb0459", 3.58, 3.78, low=900), cut("bsb0459", 0.55, 0.83, low=900), cut("bsb0459", 9.85, 10.06, low=900)],
        # Бика вживу записують рідко: це корова, нижча на кварту, і бізон
        "Bull": [cut("bsb0546", 6.0, 7.9, 0.76), mix((0, 1, cut("bison_7", 9.55, 10.75, low=50, high=3500)), (0.05, 0.5, cut("bsb2382", 1.2, 2.4, 0.7))),
                 cut("bison_6", 1.6, 2.85, low=50, high=4000)],
        "Bee": [cut("bsb1000", 2.0, 3.1, 1.3, low=170, ends=(0.15, 0.3)), cut("bsb1000", 5.1, 6.2, 1.38, low=170, ends=(0.15, 0.3)), cut("bsb1000", 3.5, 4.3, 1.25, low=170, ends=(0.1, 0.25))],
        # Кролі майже німі: тихий писк і тупіт лапою
        "Rabbit": [mix((0, 0.8, cut("bsb0459", 3.58, 3.78, 0.62, low=500)), (0.3, 1, cut("bsb1376", 19.45, 20.0, low=50, ends=(0.01, 0.15)))),
                   cut("bsb1376", 19.15, 19.95, low=50, ends=(0.01, 0.15)), cut("bsb0459", 0.55, 0.83, 0.58, low=500)],
        # Скунс шипить і скрекоче
        "Skunk": [cut("bsb1881", 0.02, 0.75, 1.25, low=300, ends=(0.02, 0.2)), cut("bsb1881", 0.3, 0.95, 1.4, low=300, ends=(0.02, 0.2)), cut("bsb0941", 5.1, 5.86, 0.6, low=500)],
        "Rooster": [cut("bsb0283", 0.15, 2.2, low=200, quiet=(0.0, 0.14)), cut("bsb0440", 0.2, 2.1, low=150), cut("bsb0283", 0.15, 2.2, 1.1, low=200, quiet=(0.0, 0.14))],
    }


def whoosh(name="bsb1796", rate=1.0, **more):
    return cut(name, 0, None, rate, ends=(0.02, 0.1), **more)


def thud(rate=1.0):
    return mix((0, 1, cut("bsb2463", 0.03, 0.5, rate)), (0, 0.8, boom(0.3, 95 * rate)))


def dirt(start, end, rate=1.0):
    return cut("bsb1305", start, end, rate, low=60)


def flap():
    takes = [cut("bsb2891", 0.3, 1.5), cut("bsb2893", 0.2, 1.15), cut("bsb2891", 0.45, 1.5, 0.94), cut("bsb2893", 0.25, 1.15, 0.92)]
    return mix((0, 1, takes[0]), (0.85, 0.9, takes[1]), (1.5, 0.95, takes[2]), (2.25, 0.8, takes[3]))


def swarm():
    """П'ять секунд без шва: кінець плавно переходить у початок."""
    n, join = int(5.0 * RATE), int(0.5 * RATE)
    out = np.zeros(n + join)
    for start, rate, gain in ((1.5, 1.25, 1.0), (2.2, 1.45, 0.8), (1.6, 1.62, 0.6), (5.0, 1.1, 0.7)):
        bee = cut("bsb1000", start, start + 1.9, rate, low=150, ends=(0.25, 0.3))
        step, at = len(bee) - int(0.28 * RATE), int(rng.uniform(-1, 0) * RATE)
        while at < len(out):
            a, b = max(at, 0), min(at + len(bee), len(out))
            if b > a:
                out[a:b] += bee[a - at:b - at] * gain * rng.uniform(0.75, 1)
            at += step
    ramp = np.linspace(0, 1, join)
    out[:join] = out[:join] * np.sqrt(ramp) + out[n:] * np.sqrt(1 - ramp)
    return out[:n]


def abilities():
    hoofs = cut("bsb0611", 0.02, 5.0)
    bark = cut("bsb2955", 0.02, 0.5, 0.78, low=60)
    honk = [cut("goose_4", a, b, r, low=280, quiet=(3.0, 5.0)) for a, b, r in ((5.35, 5.62, 0.95), (12.55, 12.9, 0.9))]
    gobble = cut("turkey_2", 9.5, 10.6, low=250, quiet=(2.0, 3.8))
    crow = cut("bsb0440", 0.2, 2.15, low=130)
    gulp = cut("bsb1719", 0.7, 1.1)
    crash = cut("ram_8", 5.05, 5.9, low=60)
    bison = cut("bison_7", 9.55, 10.8, 0.82, low=45, high=4000)
    return {
        "Burrow": (mix((0, 1, dirt(45.0, 45.35)), (0.22, 0.9, dirt(28.65, 29.0, 1.1)), (0.45, 0.9, dirt(24.4, 24.8)), (0, 0.2, rumble(0.85, 260, 3))), 0.8),
        "Hole": (mix((0, 0.9, gulp), (0.02, 0.6, dirt(45.0, 45.4, 1.2)), (0, 0.35, whoosh("bsb1797", 1.2))), 0.7),
        "Crow": (room(press(crow, 1.6), 0.9, 0.35), 0.9),
        "Curl": (mix((0, 1, cut("bsb1104", 3.45, 3.8, 1.1, low=200)), (0.2, 0.8, cut("bsb1104", 5.85, 6.15, 1.3, low=200)), (0.34, 0.7, thud(1.3))), 0.7),
        "Decoy": (mix((0, 0.6, whoosh("bsb1795", 1.1)), (0.24, 0.7, gulp), (0.24, 0.6, cut("bsb1788", 0.1, 0.5))), 0.7),
        "EggThrow": (whoosh("bsb1797", 1.15), 0.5),
        # Тріск шкаралупи, удар і довгий низький гуркіт
        "EggBoom": (room(press(mix((0, 0.9, cut("bsb0551", 0.72, 0.95, 0.8)), (0.012, 1.3, cut("bsb1807", 0, None, 0.8)), (0.01, 1.0, boom(0.9, 75, 5)),
                                   (0.02, 0.9, rumble(1.5, 900, 6)), (0.25, 0.3, dirt(28.65, 29.1)), (0.5, 0.25, dirt(45.0, 45.4))), 2.2), 1.2, 0.35, 1500), 0.95),
        "Flap": (flap(), 0.75),
        "Gallop": (mix((0, 0.9, cut("bsb0863", 0.08, 2.0, low=90)), (0.35, 1.0, hoofs)), 0.8),
        "Gobble": (room(mix((0, 1, gobble), (0.75, 0.8, cut("turkey_2", 0.64, 1.6, low=250, quiet=(2.0, 3.8)))), 0.4, 0.2), 0.85),
        "Honk": (mix((0, 1, honk[0]), (0.3, 1, honk[1]), (0.33, 0.7, thud(1.2))), 0.85),
        "MilkSplash": (mix((0, 0.5, whoosh("bsb1797")), (0.15, 1, cut("bsb1519", 0.1, 1.5)), (0.2, 0.7, cut("bsb1529", 0.02, 1.0))), 0.8),
        "Poof": (mix((0, 1, cut("bsb1787", 0.55, 1.1, 0.8)), (0, 0.7, boom(0.35, 80)), (0.0, 0.5, fade(rumble(1.1, 1400, 5), 0.03)), (0.1, 0.35, whoosh("bsb1796", 0.7))), 0.8),
        "Rage": (room(press(mix((0, 1, bison), (0.1, 0.8, cut("bsb0546", 6.3, 7.9, 0.62)), (0, 0.35, rumble(1.6, 200, 2))), 1.9), 0.6, 0.25, 1800), 0.9),
        # Справжній удар баранів рогами
        "Ram": (mix((0, 0.5, whoosh("bsb1797", 0.9)), (0.17, 1, crash), (0.17, 0.7, thud(0.85))), 0.9),
        "Shield": (mix((0, 0.9, cut("bsb1658", 2.03, 2.86, 0.8, low=70)), (0.05, 0.5, cut("bsb1084", 17.12, 18.0, 0.7, low=80)), (0.05, 0.7, thud(0.8))), 0.8),
        "Shrink": (mix((0, 1, cut("bsb0459", 0.55, 0.83, 0.75, low=500)), (0.16, 0.8, cut("bsb0459", 3.58, 3.78, 1.1, low=700)), (0.3, 0.8, gulp), (0, 0.5, whoosh("bsb1795", 1.3))), 0.65),
        "StunBark": (room(press(mix((0, 1, bark), (0.02, 0.5, cut("bsb2955", 0.02, 0.5, 0.6, low=50)), (0.38, 0.8, bark), (0, 0.5, boom(0.4, 110))), 2.0), 0.8, 0.45), 0.95),
        "Swarm": (swarm(), 0.6),
        # Тихий порух повітря: кіт зникає, а не вибухає
        "Vanish": (mix((0, 0.8, whoosh("bsb1796", 0.75)[::-1]), (0.45, 0.6, cut("bsb1881", 0.05, 0.8, 1.3, low=700, ends=(0.2, 0.3)))), 0.5),
    }


if __name__ == "__main__":
    for name, takes in voices().items():
        for i, take in enumerate(takes):
            # Середня гучність у всіх однакова, інакше корова глушить мишу
            level = np.sqrt((take ** 2).mean())
            save("Animals", name if i == 0 else "%s_%d" % (name, i + 1), take, min(0.9, 0.16 / level))
    for name, (x, peak) in abilities().items():
        save("Abilities", name, x, peak)
