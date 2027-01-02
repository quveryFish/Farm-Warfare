"""Звуки зброї: постріли з The Free Firearm Sound Library і справжнє перезаряджання помпового Model 12.

python build_guns.py <тека з npy> [назви]
"""
import sys

import numpy as np

from cut import RATE, boom, cut, fade, mix, pitch, press, rng, rumble, save, smooth

PUMP = "Model 12__K_22P"


def blast(name, at, length, low=45):
    """Один постріл від самого удару: в записах перед ним тиша різної довжини."""
    x = cut(name, max(at - 0.05, 0), at + length + 0.05, low=low, ends=(0.001, 0.1))
    first = np.flatnonzero(np.abs(x) > 0.15)[0]
    return x[max(first - 20, 0):]


def shot(near, far, length, body=1.0, low=1.0, drive=3.0, tail=0.5, rate=1.0):
    """Сухий тріск поблизу, за ним тіло й відлуння запису з середньої відстані."""
    crack, echo = blast(*near, length), blast(*far, length)
    # На записі відлуння дуже тихе поруч з ударом, тож підтягуємо його окремо
    echo_tail = echo.copy()
    echo_tail[:int(0.05 * RATE)] *= np.linspace(0, 1, int(0.05 * RATE)) ** 2
    echo_tail /= np.abs(echo_tail).max()
    # Сухий запис за мить замовкає, тож проміжок до відлуння заповнюють гази
    n = int(0.16 * RATE)
    gas = smooth(rng.normal(0, 1, n), 160, 3200) * np.exp(-np.arange(n) / RATE / 0.035)
    x = press(mix((0, 1, crack), (0, 0.8 * body, echo), (0, 0.32 * body, gas / np.abs(gas).max()), (0, 0.5 * low, boom(0.22, 110))), drive)
    x = mix((0, 1, x), (0, tail, press(echo_tail, 2.0)))
    if rate != 1.0:
        x = pitch(x, rate)
    # Ззаду постріл м'якший, ніж перед дулом, де стояли мікрофони
    return fade(smooth(x[:int(length * RATE)], 40, 12500), 0.0003, length * 0.45)


def metal(start, end, rate=1.0, low=250):
    return cut(PUMP, start, end, rate, low=low, ends=(0.003, 0.02))


def back(rate=1.0):
    return metal(3.255, 3.42, rate)


def snap(rate=1.0):
    return metal(4.28, 4.37, rate)


def forward(rate=1.0):
    return metal(4.755, 4.92, rate)


AK, AK_FAR = ("AK-47__C_28P", 0.61), ("AK-47__C_31P", 0.33)


def shots():
    yield "AssaultRifle", shot(AK, AK_FAR, 0.95, tail=0.42), 0.9
    yield "SMG", shot(("Carl Gustav M45__G_31P", 3.51), ("Carl Gustav M45__G_20P", 2.37), 0.7, low=0.6, tail=0.35), 0.85
    yield "Pistol", shot(("Walther PPQ__X_39P", 6.44), ("Walther PPQ__X_31P", 1.08), 0.75, low=0.7, tail=0.38), 0.87
    yield "Revolver", shot(("1911__A_42P", 0.94), ("Smith & Wesson 642__V_22P", 5.5), 1.2, low=1.1, tail=0.5, rate=0.94), 0.9
    yield "PumpShotgun", shot((PUMP, 0.84), ("Model 12__K_17P", 7.05), 1.4, body=1.3, low=1.4, drive=3.6, tail=0.6, rate=0.95), 0.93
    yield "AutoShotgun", shot(("Nova__O_21P", 0.45), ("CD__H_16P", 4.12), 1.1, body=1.2, low=1.2, drive=3.4, tail=0.45), 0.92
    yield "MarksmanRifle", shot(("SKS__U_14P", 3.58), ("SKS__U_19P", 8.01), 1.3, low=1.1, tail=0.55), 0.91
    yield "SniperRifle", shot(("Tikka__W_29P", 0.57), ("Mosin Nagant__M_26P", 6.1), 2.2, body=1.2, low=1.5, drive=3.8, tail=0.75, rate=0.93), 0.95


def mechanics():
    """Усе з одного запису помпи: інша висота й порядок клацань роблять з нього інші механізми."""
    yield "PumpBack", mix((0, 0.5, metal(3.255, 3.33)), (0.05, 1, back(0.95))), 0.65
    yield "PumpForward", mix((0, 0.5, metal(4.70, 4.76)), (0.03, 1, forward())), 0.7
    yield "BoltBack", mix((0, 0.5, snap(1.5)), (0.05, 1, back(1.35))), 0.55
    yield "BoltForward", mix((0, 0.5, metal(4.70, 4.76, 1.2)), (0.035, 1, forward(1.3))), 0.65
    yield "MagOut", mix((0, 1, snap(1.25)), (0.05, 0.5, metal(3.255, 3.36, 0.8)), (0.16, 0.35, snap(0.8))), 0.5
    yield "MagIn", mix((0, 0.35, metal(4.70, 4.76, 0.8)), (0.07, 1, forward(0.82)), (0.07, 0.5, boom(0.08, 170)), (0.11, 0.5, snap(1.6))), 0.42
    yield "ShellIn", mix((0, 0.4, metal(3.255, 3.33, 1.1)), (0.07, 1, snap(0.9)), (0.1, 0.4, snap(1.5))), 0.55
    yield "CylinderOpen", mix((0, 0.8, snap(1.7)), (0.07, 1, snap(1.15))), 0.5
    yield "CylinderClose", mix((0, 0.3, metal(3.255, 3.33, 1.4)), (0.05, 1, forward(1.45))), 0.6
    yield "RoundsIn", mix((0, 0.5, snap(1.9)), (0.04, 0.5, snap(2.2)), (0.1, 1, snap(1.3)), (0.13, 0.5, snap(1.7))), 0.5
    # Гільзи дзвенять: до справжніх клацань додаємо тонкий дзвін латуні
    brass = []
    for i in range(6):
        t = np.arange(int(0.16 * RATE)) / RATE
        f = rng.uniform(3600, 5400)
        ring = sum(g * np.sin(2 * np.pi * f * r * t) for r, g in ((1, 1), (1.83, 0.5), (2.71, 0.3))) * np.exp(-t / 0.03)
        at = 0.02 + i * 0.06 + rng.uniform(0, 0.03)
        brass += [(at, rng.uniform(0.15, 0.35), ring), (at, rng.uniform(0.5, 0.9), snap(rng.uniform(1.8, 2.5)))]
    yield "RoundsOut", mix(*brass), 0.45
    yield "Swing", mix((0, 1, cut("bsb0128", 0.02, 0.4, 1.1, ends=(0.01, 0.1))), (0.03, 0.15, cut("bsb2580", 0.25, 0.7, low=1500))), 0.45


def more_shots():
    yield "LightMachineGun", shot(AK, ("SKS__U_19P", 8.01), 1.0, body=1.2, low=1.3, drive=3.4, tail=0.45, rate=0.9), 0.9
    yield "BurstRifle", shot(("AR-15__D_32P", 0.7), ("AR-15__D_24P", 0.54), 0.85, low=0.8, tail=0.4), 0.88
    yield "LeverRifle", shot(("Marlin 336__I_22P", 0.74), ("Marlin 336__I_17P", 0.6), 1.5, low=1.3, drive=3.4, tail=0.6), 0.92
    yield "DoubleBarrel", shot(("Mossberg__N_30P", 1.69), ("Mossberg__N_26P", 0.78), 1.5, body=1.4, low=1.6, drive=3.8, tail=0.65, rate=0.9), 0.95
    yield "SawedOff", shot(("Mossberg__N_30P", 1.69), ("Nova__O_17P", 0.69), 1.2, body=1.3, low=1.3, drive=4.2, tail=0.5, rate=1.05), 0.94
    yield "MachinePistol", shot(("Bersa__F_47P", 0.33), ("Bersa__F_41P", 0.43), 0.6, low=0.6, tail=0.3, rate=1.06), 0.84
    yield "GrenadeLauncher", thump(), 0.9


def thump():
    """Глухий хлопок гранатомета."""
    n = int(0.3 * RATE)
    gas = smooth(rng.normal(0, 1, n), 90, 900) * np.exp(-np.arange(n) / RATE / 0.05)
    return mix((0, 1, boom(0.3, 190, 14)), (0, 0.7, gas / np.abs(gas).max()), (0, 0.25, snap(0.8)), (0.16, 0.12, back(0.8)))


def rings(freqs, decay, length):
    """Дзвін металу чи струни: (частота, гучність), вищі затихають швидше."""
    t = np.arange(int(length * RATE)) / RATE
    x = sum(g * np.sin(2 * np.pi * f * t) * np.exp(-t / decay * (f / freqs[0][0]) ** 0.5) for f, g in freqs)
    return x / np.abs(x).max()


def farm_weapons():
    string = rings([(88, 1), (177, 0.8), (267, 0.6), (359, 0.45), (545, 0.25), (910, 0.15)], 0.07, 0.35)
    whoosh = cut("bsb0128", 0.02, 0.3, 1.5, ends=(0.005, 0.1))
    yield "Shot_Crossbow", mix((0, 1, string), (0, 0.7, boom(0.09, 230)), (0, 0.45, snap(0.9)), (0.02, 0.3, whoosh)), 0.6
    pan = rings([(430, 0.7), (1010, 1), (1730, 0.7), (2390, 0.5), (3420, 0.35), (4700, 0.2)], 0.28, 0.9)
    yield "PanHit", mix((0, 1, pan), (0, 0.6, snap(1.4)), (0, 0.6, boom(0.08, 220))), 0.6
    # Вибух: сповільнений постріл, за ним гул і каміння, що сиплеться
    bang = pitch(blast("1917__B_24P", 1.3, 1.2), 0.55)
    yield "Explosion", press(mix((0, 1, press(bang, 3)), (0, 1, boom(0.7, 95, 5)), (0, 0.7, rumble(1.8, 700, 6)), (0.1, 0.25, rumble(1.3, 4500, 7))), 2.2), 0.95


if __name__ == "__main__":
    # З назвами після теки збирає лише ці звуки
    only = sys.argv[2:]
    for source, prefix, drive in ((shots, "Shot_", 1.9), (mechanics, "", 3.0), (more_shots, "Shot_", 1.9), (farm_weapons, "", 1.5)):
        for name, x, peak in source():
            if not only or name in only:
                save("Weapons", prefix + name, x if name == "Swing" else press(x, drive), peak)
