"""Placeholder sound effects, synthesised: chiptune-ish blips that sit next to the game's soft clicks. Run: python sounds.py"""
import math
import os
import random
import struct
import wave

RATE = 44100


def env(t, dur, attack=0.005, release=None):
    release = release if release is not None else dur * 0.6
    if t < attack:
        return t / attack
    if t > dur - release:
        return max(0.0, (dur - t) / release)
    return 1.0


def tone(freq, dur, wave_kind='square', vol=0.35, slide=0.0, vibrato=0.0, duty=0.5, attack=0.004, release=None):
    out = []
    phase = 0.0
    n = int(dur * RATE)
    for i in range(n):
        t = i / RATE
        f = freq * (1 + slide * t / dur) * (1 + vibrato * math.sin(2 * math.pi * 7 * t))
        phase += f / RATE
        p = phase % 1.0
        if wave_kind == 'square':
            s = 1.0 if p < duty else -1.0
        elif wave_kind == 'tri':
            s = 4 * abs(p - 0.5) - 1
        elif wave_kind == 'sine':
            s = math.sin(2 * math.pi * p)
        elif wave_kind == 'noise':
            s = random.uniform(-1, 1)
        else:
            s = 2 * p - 1
        out.append(s * vol * env(t, dur, attack, release))
    return out


def mix(*tracks):
    n = max(len(t) for t in tracks)
    return [sum(t[i] for t in tracks if i < len(t)) for i in range(n)]


def seq(*parts, gap=0.0):
    out = []
    for p in parts:
        out += p + [0.0] * int(gap * RATE)
    return out


def delay(track, seconds):
    return [0.0] * int(seconds * RATE) + track


def lowpass(track, k=0.2):
    out, y = [], 0.0
    for s in track:
        y += k * (s - y)
        out.append(y)
    return out


def save(name, track, folder):
    peak = max(1e-6, max(abs(s) for s in track))
    gain = min(1.0, 0.8 / peak)
    with wave.open(os.path.join(folder, name + '.wav'), 'w') as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(b''.join(struct.pack('<h', int(max(-1, min(1, s * gain)) * 32000)) for s in track))


def note(n):
    return 440.0 * 2 ** ((n - 69) / 12)


def build(folder):
    random.seed(7)
    os.makedirs(folder, exist_ok=True)
    C5, E5, G5, C6 = note(72), note(76), note(79), note(84)

    save('pop', tone(520, 0.09, 'sine', slide=1.2, release=0.07), folder)
    save('reveal', seq(tone(note(79), 0.05, 'square', 0.2, duty=0.25), tone(note(86), 0.12, 'square', 0.2, duty=0.25, release=0.1)), folder)
    save('reveal_rare', seq(*[tone(note(n), 0.06, 'square', 0.18, duty=0.25) for n in (76, 79, 83, 88)], tone(note(91), 0.3, 'tri', 0.3, vibrato=0.01)), folder)
    save('coin', seq(tone(note(83), 0.05, 'square', 0.2, duty=0.5), tone(note(88), 0.22, 'square', 0.2, duty=0.5, release=0.2)), folder)
    save('whoosh', lowpass(tone(0, 0.45, 'noise', 0.5, attack=0.15, release=0.3), 0.08), folder)
    save('launch', mix(lowpass(tone(0, 1.1, 'noise', 0.5, attack=0.05, release=0.8), 0.05),
                       tone(110, 1.1, 'saw', 0.15, slide=2.5, release=0.8)), folder)
    save('zip', seq(*[lowpass(tone(0, 0.025, 'noise', 0.6, release=0.02), 0.4) for _ in range(9)], gap=0.012), folder)
    save('chime', mix(tone(C6, 0.6, 'sine', 0.3, release=0.55), delay(tone(G5 * 2, 0.5, 'sine', 0.2, release=0.45), 0.07),
                      delay(tone(E5 * 2, 0.45, 'sine', 0.15, release=0.4), 0.14)), folder)
    save('fanfare', seq(tone(C5, 0.09, 'square', 0.2, duty=0.25), tone(E5, 0.09, 'square', 0.2, duty=0.25),
                        tone(G5, 0.09, 'square', 0.2, duty=0.25), tone(C6, 0.35, 'square', 0.22, duty=0.25, vibrato=0.01)), folder)
    save('tick', tone(1800, 0.025, 'square', 0.12, release=0.02), folder)
    save('error', seq(tone(180, 0.08, 'square', 0.2), tone(140, 0.14, 'square', 0.2)), folder)
    save('build', seq(*[mix(lowpass(tone(0, 0.06, 'noise', 0.6, release=0.05), 0.3), tone(150, 0.06, 'square', 0.15)) for _ in range(3)],
                      tone(note(79), 0.25, 'tri', 0.3), gap=0.08), folder)
    save('help', seq(tone(note(81), 0.07, 'tri', 0.3), tone(note(88), 0.18, 'tri', 0.3, release=0.15)), folder)
    save('blip_talk', seq(*[tone(random.choice([note(70), note(74), note(77)]), 0.04, 'square', 0.12, duty=0.3) for _ in range(5)], gap=0.02), folder)
    save('shop_buy', seq(tone(note(76), 0.06, 'square', 0.18, duty=0.5), tone(note(81), 0.06, 'square', 0.18, duty=0.5),
                         tone(note(88), 0.2, 'square', 0.18, duty=0.5, release=0.18)), folder)
    save('level', seq(*[tone(note(n), 0.08, 'square', 0.18, duty=0.25) for n in (72, 76, 79, 84, 79, 84)], tone(note(88), 0.4, 'tri', 0.3)), folder)


if __name__ == '__main__':
    here = os.path.dirname(os.path.abspath(__file__))
    build(os.path.join(here, '..', 'Resources', 'GenSounds'))
