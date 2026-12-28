"""Make the PROTOTYPE music and sounds of the opening (forest, garden, chase, thief, valley + 8 sounds).

Run from the repo root:  python tools/audio/make_opening_music.py            (all files)
                         python tools/audio/make_opening_music.py forest rice (only these)
Needs numpy and ffmpeg on PATH. Everything is synthesized here: no samples, no downloads. Same script = same sound.

How it works
  1. The scores are text: "G4:.5 B4:.5 A4:1 r:1" = note:length in beats, r = rest, | = bar line (4 beats, checked).
  2. Each instrument renders one note; notes are laid on buses (lead, pad, bass, ...).
  3. mix() brings every bus to a chosen loudness relative to the lead, adds reverb, and sets -18 LUFS.
  Loops are CIRCULAR: note tails, filters and reverb run past the end and come back at the start,
  so the file loops from its last sample to its first sample without a seam (loop offset 0).

Lumi's theme is in G major. Its seed is the 5-note cell  G B A D . B  (THEME_A, bar 1).
"""
import itertools
import os
import subprocess
import sys
import tempfile
import wave

import numpy as np

RATE = 44100
MUSIC_DIR = 'assets/audio/bgm/opening'
SOUND_DIR = 'assets/audio/sfx/own'
MUSIC_LUFS = -18.0
MUSIC_PEAK_DB = -3.6    # a little under -3 dBFS: ogg encoding moves the peaks a bit
SOUND_PEAK_DB = -4.3
TAU = 2 * np.pi


# ------------------------------------------------------------------ notes, chords

PITCH = {'C': 0, 'D': 2, 'E': 4, 'F': 5, 'G': 7, 'A': 9, 'B': 11}


def midi(name):
    """'F#4' -> 66"""
    step = PITCH[name[0]] + name.count('#') - name[1:].count('b')
    return 12 * (int(name[-1]) + 1) + step


def hertz(note):
    return 440.0 * 2 ** ((note - 69) / 12)


def score(text):
    """Text score -> list of (beat, length, midi)."""
    notes, beat = [], 0.0
    for bar in text.strip().strip('|').split('|'):
        start = beat
        for word in bar.split():
            name, length = word.split(':')
            if name != 'r':
                notes.append((beat, float(length), midi(name)))
            beat += float(length)
        assert abs(beat - start - 4) < 1e-6, f'bar is not 4 beats: {bar}'
    return notes


CHORD = {  # tones above the root that the pad plays; the bass plays the root (or the note after '/')
    '': (0, 4, 7), 'm': (0, 3, 7), '6': (0, 4, 7, 9), '69': (2, 4, 7, 9), 'add9': (0, 2, 4, 7), 'maj7': (0, 4, 7, 11),
    '7': (0, 4, 7, 10), '9': (2, 4, 7, 10), '9sus': (0, 2, 5, 10), 'm7': (0, 3, 7, 10), 'm9': (2, 3, 7, 10),
    'm6': (0, 3, 7, 9), 'm7b5': (0, 3, 6, 10), 'dim7': (0, 3, 6, 9),
}


def chord(symbol):
    """'G/D' -> (bass pitch class, pitch classes)"""
    body, _, slash = symbol.partition('/')
    size = 2 if body[1:2] in ('#', 'b') else 1
    root = midi(body[:size] + '4') % 12
    tones = [(root + step) % 12 for step in CHORD[body[size:]]]
    return (midi(slash + '4') % 12 if slash else root), tones


def changes(text):
    """'G69 | C Cm6 |' -> [(beat, length, symbol)], one bar = 4 beats, shared equally."""
    result = []
    for bar, cell in enumerate(text.strip().strip('|').split('|')):
        symbols = cell.split()
        for index, symbol in enumerate(symbols):
            result.append((bar * 4 + index * 4 / len(symbols), 4 / len(symbols), symbol))
    return result


def voicings(progression, low=55, high=74):
    """Voice leading: for each chord take the close voicing that moves the least from the one before."""
    result, before = [], None
    for _, _, symbol in progression:
        tones = chord(symbol)[1]
        options = [[n for n in range(low, high + 1) if n % 12 == tone] for tone in tones]
        best, best_cost = None, 1e9
        for pick in itertools.product(*options):
            notes = sorted(pick)
            gaps = np.diff(notes)
            if notes[-1] - notes[0] > 14:
                continue
            cost = 5.0 * np.sum(gaps == 1) + 0.6 * np.sum(gaps > 7) + 0.15 * abs(np.mean(notes) - (low + high) / 2)
            if gaps[0] < 3 and notes[0] < 60:
                cost += 2.0             # no mud: small intervals stay out of the low register
            if before:
                cost += sum(min(abs(n - old) for old in before) for n in notes)
            if cost < best_cost:
                best, best_cost = notes, cost
        result.append(best)
        before = best
    return result


# ------------------------------------------------------------------ small signal tools

def seconds(length):
    return np.arange(int(RATE * length)) / RATE


def smooth(x):
    return 0.5 - 0.5 * np.cos(np.pi * np.clip(x, 0, 1))


def hold(t, length, attack, release):
    """Soft envelope: cosine attack, cosine release after `length`."""
    return smooth(t / attack) * (1 - smooth((t - length) / release))


def shape(signal, curve):
    """Zero-phase filter by FFT, circular; curve(frequency) -> gain."""
    count = signal.shape[-1]
    return np.fft.irfft(np.fft.rfft(signal) * curve(np.fft.rfftfreq(count, 1 / RATE)), count)


def low_pass(cut, order=2):
    return lambda f: 1 / np.sqrt(1 + (f / cut) ** (2 * order))


def high_pass(cut, order=2):
    return lambda f: 1 / np.sqrt(1 + (cut / np.maximum(f, 1e-3)) ** (2 * order))


def band(low, high, order=2):
    return lambda f: high_pass(low, order)(f) * low_pass(high, order)(f)


def noise(rng, count, curve):
    """`count` samples of filtered noise with RMS 1."""
    raw = shape(rng.standard_normal(count), curve)
    return raw / np.sqrt(np.mean(raw ** 2))


def cycle(harmonics):
    """One period of a waveform from harmonic levels, as a table for table_tone()."""
    phase = np.arange(2049) / 2048
    return sum(level * np.sin(TAU * n * phase) for n, level in harmonics)


def table_tone(table, phase):
    return np.interp(phase % 1.0, np.arange(2049) / 2048, table)


def harmonics(freq, level, top=9000):
    return [(n, level(n, n * freq)) for n in range(1, max(2, int(top / freq) + 1))]


# ------------------------------------------------------------------ instruments
# Each returns the sound of ONE note, mono or stereo (2, n). `v` is the velocity, 0..1: louder is also brighter.

def ring(note, partials, length, attack=0.003):
    """Struck or plucked body: partials = [(ratio, level, decay per second)]"""
    t, freq = seconds(length), hertz(note)
    out = sum(level * np.sin(TAU * freq * ratio * t) * np.exp(-t * decay)
              for ratio, level, decay in partials if freq * ratio < 11000)
    return out * smooth(t / attack) * (1 - smooth((t - length + 0.08) / 0.08))


def music_box(note, length, v, rng):
    return ring(note, [(1, 1, 2.6), (2.001, .22, 4.5), (3.01, .10 * v, 8), (5.42, .16 * v, 22)], 2.2, 0.002)


def kalimba(note, length, v, rng):
    out = ring(note, [(1, 1, 3.4), (2.0, .16, 7), (3.0, .05, 10), (5.8, .13 * v, 30)], 1.7, 0.004)
    t = seconds(0.03)
    out[:t.size] += noise(rng, t.size, band(200, 1400)) * np.exp(-t * 160) * smooth(t / 0.002) * .10       # thumb
    return out


def marimba(note, length, v, rng):
    slow = 5.0 + (note - 60) * 0.10
    return ring(note, [(1, 1, slow), (3.93, .20 * v, slow * 3), (9.2, .05 * v, slow * 7)], 1.2, 0.003)


def plucked(note, v, length, decay, place, dull):
    """Plucked string: harmonics from the pluck place, high ones die first."""
    freq = hertz(note)
    partials = []
    for n in range(1, min(26, int(9000 / freq)) + 1):
        level = abs(np.sin(np.pi * n * place)) / n ** 1.15 * np.exp(-n * freq / (dull * (0.6 + 0.6 * v)))
        partials.append((n * np.sqrt(1 + 0.00008 * n * n), level, decay * (1 + 0.32 * (n - 1))))
    return ring(note, partials, length, 0.004)


def harp(note, length, v, rng):
    return plucked(note, v, 2.0, 1.9, 0.37, 2300)


def pizzicato(note, length, v, rng):
    out = plucked(note, v, 0.75, 7.5, 0.21, 2600)
    t = seconds(0.05)
    out[:t.size] += noise(rng, t.size, band(150, 900)) * np.exp(-t * 90) * smooth(t / 0.002) * .10          # body
    return out


def bass(note, length, v, rng):
    """Round upright-like bass; the 2nd and 3rd harmonics keep it audible on small speakers."""
    out = ring(note, [(1, 1, 1.5), (2, .55, 2.4), (3, .24, 3.6), (4, .09 * v, 6), (5, .04 * v, 9)], length + 0.5, 0.010)
    t = np.arange(out.size) / RATE
    return out * (1 - smooth((t - length * 0.95) / 0.12))


def strings(note, length, v, rng, attack=0.35, release=0.6, bright=1500):
    """String group: 3 slightly detuned players on each side, each with its own slow vibrato."""
    t, freq = seconds(length + release), hertz(note)
    table = cycle(harmonics(freq, lambda n, f: n ** -1.15 * np.exp(-f / (bright * (0.6 + 0.6 * v)))))
    out = np.zeros((2, t.size))
    for player in range(6):
        cents = (-7, 5, -2, 6, -5, 2)[player] + rng.normal(0, 1)
        swing = rng.uniform(4.6, 5.6)
        wobble = 0.0022 * freq / (TAU * swing) * np.sin(TAU * (swing * t + rng.random())) * smooth(t / 0.6)
        out[player % 2] += table_tone(table, freq * 2 ** (cents / 1200) * t + wobble + rng.random())
    return out / 3 * hold(t, length, attack, release)


def pad(note, length, v, rng):
    return strings(note, length, v, rng, attack=0.7, release=1.1, bright=750)


def short_strings(note, length, v, rng):
    return strings(note, length, v, rng, attack=0.025, release=0.14, bright=1900)


def broad_strings(note, length, v, rng):
    return strings(note, length, v, rng, attack=0.12, release=0.45, bright=1500)


def cello(note, length, v, rng):
    return strings(note, length, v, rng, attack=0.16, release=0.35, bright=950)


def blown(note, length, rng, table, attack, breath, vibrato):
    t, freq = seconds(length + 0.16), hertz(note)
    depth = vibrato * freq / (TAU * 5.1) * smooth((t - 0.18) / 0.35)
    tone = table_tone(table, freq * t + depth * np.sin(TAU * 5.1 * t))
    air = noise(rng, t.size, band(freq * 0.9, freq * 3.0))
    return (tone + breath * air) * hold(t, length, attack, 0.16)


def whistle(note, length, v, rng):
    """Ocarina-like lead: nearly a sine."""
    return blown(note, length, rng, cycle([(1, 1), (2, .10), (3, .06), (4, .015)]), 0.055, 0.020, 0.0045)


def clarinet(note, length, v, rng):
    """Odd harmonics, like a clarinet, with the top taken off."""
    table = cycle(harmonics(hertz(note), lambda n, f: (1 if n % 2 else 0.12) * n ** -0.9 * np.exp(-f / (1500 * (0.7 + 0.5 * v)))))
    return blown(note, length, rng, table, 0.022, 0.012, 0.0022)


def horn(note, length, v, rng):
    table = cycle(harmonics(hertz(note), lambda n, f: n ** -0.7 * np.exp(-f / (620 * (0.7 + 0.6 * v)))))
    return blown(note, length, rng, table, 0.09, 0.006, 0.0020)


def muted_brass(note, length, v, rng):
    """Small 'wah': the tone opens and closes between a dark and a bright waveform."""
    t, freq = seconds(length + 0.10), hertz(note)
    dark = cycle(harmonics(freq, lambda n, f: n ** -0.8 * np.exp(-f / 650)))
    bright = cycle(harmonics(freq, lambda n, f: n ** -0.45 * np.exp(-((f - 1100) / 1100) ** 2)))
    phase = freq * t + 0.012 * freq * 0.03 * np.exp(-t / 0.03)      # tiny scoop up into the note
    wah = np.sin(np.pi * np.clip(t / (length + 0.10), 0, 1)) ** 1.5 * (0.35 + 0.4 * v)
    return ((1 - wah) * table_tone(dark, phase) + wah * table_tone(bright, phase)) * hold(t, length, 0.028, 0.10)


# Percussion: `note` is only used by the wood block and the low drum.

def kick(note, length, v, rng):
    t = seconds(0.32)
    fall = 52 * t + 55 * 0.028 * (1 - np.exp(-t / 0.028))
    return np.sin(TAU * fall) * np.exp(-t * 13) * smooth(t / 0.004) * (1 - smooth((t - 0.24) / 0.08))


def shaker(note, length, v, rng):
    t = seconds(0.10)
    return noise(rng, t.size, band(3200, 7500)) * smooth(t / 0.022) * np.exp(-t * 48) * (1 - smooth((t - 0.07) / 0.03))


def brush(note, length, v, rng):
    t = seconds(0.20)
    wire = noise(rng, t.size, band(700, 5200, 1)) * smooth(t / 0.006) * np.exp(-t * 24)
    skin = 0.8 * np.sin(TAU * 185 * t) * np.exp(-t * 32) * smooth(t / 0.003)
    return (wire + skin) * (1 - smooth((t - 0.15) / 0.05))


def wood_block(note, length, v, rng):
    return ring(note, [(1, 1, 45), (1.62, .45, 60), (2.71, .18 * v, 90)], 0.20, 0.002)


def low_drum(note, length, v, rng):
    return ring(note, [(1, 1, 3.2), (1.5, .35, 5), (1.98, .2, 6)], 1.6, 0.012)


# ------------------------------------------------------------------ loudness, reverb, song

def k_weight(f):
    """BS.1770 K-weighting (gain curve of its two filters)."""
    z = np.exp(-1j * TAU * f / 48000)
    shelf = (1.53512485958697 - 2.69169618940638 * z + 1.19839281085285 * z ** 2) / (
        1 - 1.69065929318241 * z + 0.73248077421585 * z ** 2)
    high = (1 - 2 * z + z ** 2) / (1 - 1.99004745483398 * z + 0.99007225036621 * z ** 2)
    return np.abs(shelf * high)


def loudness(stereo):
    """Gated loudness in LUFS of a (2, n) signal."""
    power = np.sum(shape(stereo, k_weight) ** 2, axis=0)
    size = int(0.4 * RATE)
    total = np.concatenate([[0], np.cumsum(power)])
    starts = np.arange(0, power.size - size, size // 4)
    blocks = (total[starts + size] - total[starts]) / size
    blocks = blocks[blocks > 10 ** ((-70 + 0.691) / 10)]
    blocks = blocks[blocks > 0.1 * np.mean(blocks)]
    return -0.691 + 10 * np.log10(np.mean(blocks))


def room(rng, length, bright):
    """Stereo reverb response: decaying noise, high tones die sooner, a few early echoes."""
    t = seconds(length * 1.3)
    out = np.zeros((2, t.size))
    for side in range(2):
        for low, high, share, level in ((120, 500, 0.9, 1.0), (500, 2000, 1.0, 0.8), (2000, 7000, 0.45, 0.35 * bright)):
            out[side] += level * noise(rng, t.size, band(low, high)) * 10 ** (-3 * t / (length * share))
        out[side] *= smooth(t / 0.03)
        for _ in range(6):
            out[side, int(RATE * rng.uniform(0.012, 0.055))] += rng.uniform(2, 5) * rng.choice((-1, 1))
    return out * (1 - smooth((t - length * 1.1) / (length * 0.2))) / np.sqrt(np.sum(out ** 2) / 2)


def limit(stereo, ceiling):
    """Look-ahead limiter: the gain is lowered smoothly around each peak. Circular."""
    peak = np.max(np.abs(stereo), axis=0)
    gain = np.minimum(1, ceiling / np.maximum(peak, 1e-9))
    window = np.hanning(513) / np.sum(np.hanning(513))
    for jump in (1, 2, 4, 8, 16, 32, 64, 128, 256):                # running minimum, wider than the smoothing window
        gain = np.minimum(gain, np.minimum(np.roll(gain, jump), np.roll(gain, -jump)))
    kernel = np.zeros(peak.size)
    kernel[:window.size] = window
    kernel = np.roll(kernel, -(window.size // 2))
    return stereo * np.fft.irfft(np.fft.rfft(gain) * np.fft.rfft(kernel), peak.size)


class Song:
    def __init__(self, bpm, bars, seed, loop=True, tail=0.0, swing=0.5, sloppy=0.006):
        self.beat = 60.0 / bpm
        self.loop, self.swing, self.sloppy = loop, swing, sloppy
        self.size = int(round((bars * 4 * self.beat + tail) * RATE))
        self.rng = np.random.default_rng(seed)
        self.buses, self.cache = {}, {}

    def time(self, beat):
        """Beat -> seconds, with swing: the off-beat eighth comes a little late (0.5 = straight)."""
        whole, part = divmod(beat, 1.0)
        part = part * self.swing / 0.5 if part < 0.5 else self.swing + (part - 0.5) * (1 - self.swing) / 0.5
        return (whole + part) * self.beat

    def play(self, bus, instrument, notes, level=0.8, place=0.0, up=0, cut=1.0, accent=None):
        """notes: (beat, length, midi) or (beat, length, midi, velocity).
        place: -1 left .. 1 right. up: semitones. cut: length factor (staccato < 1). accent(beat) -> factor."""
        target = self.buses.setdefault(bus, np.zeros((2, self.size)))
        for beat, length, note, *more in notes:
            v = level * (more[0] if more else 1.0) * (accent(beat) if accent else 1.0)
            v = float(np.clip(v * (1 + self.rng.normal(0, 0.07)), 0.03, 1.2))
            hard = round(min(v, 1.0) * 3) / 3
            key = (instrument, note + up, round(length * cut, 3), hard, int(self.rng.integers(2)))
            if key not in self.cache:
                self.cache[key] = instrument(note + up, length * cut * self.beat, hard, self.rng)
            sound = np.atleast_2d(self.cache[key]) * v
            start = int((self.time(beat) + self.rng.normal(0, self.sloppy)) * RATE)
            self.put(target, sound, start if self.loop else max(0, start), place)

    def put(self, target, sound, start, place):
        spots = start + np.arange(sound.shape[1])
        if self.loop:
            spots %= self.size                      # past the end = back at the start
        else:
            sound, spots = sound[:, spots < self.size], spots[spots < self.size]
        angle, gain = (place + 1) * np.pi / 4, 1.414 if sound.shape[0] == 1 else 1.0
        target[0][spots] += sound[0] * np.cos(angle) * gain
        target[1][spots] += sound[-1] * np.sin(angle) * gain

    def mix(self, levels, reverb=1.8, air=0.0, top=9000):
        """levels: bus -> (loudness relative to the lead in dB, reverb send 0..1, low cut in Hz).
        air: dB of gentle lift above about 1.5 kHz."""
        dry, wet = np.zeros((2, self.size)), np.zeros((2, self.size))
        for bus, (level, send, cut) in levels.items():
            signal = shape(self.buses[bus], high_pass(cut))
            signal *= 10 ** ((level - loudness(signal)) / 20)
            dry += signal
            wet += signal * send
        response = np.zeros((2, self.size))
        echo = room(self.rng, reverb, 1.0)
        response[:, :echo.shape[1]] = echo
        wet = np.fft.irfft(np.fft.rfft(shape(wet, high_pass(180))) * np.fft.rfft(response), self.size)
        out = shape(dry + wet, lambda f: high_pass(32)(f) * low_pass(top)(f) * 10 ** (air / 20 * f ** 2 / (f ** 2 + 1500 ** 2)))
        if not self.loop:                           # a real ending: fade to exact silence
            t = np.arange(self.size) / RATE
            out *= smooth(t / 0.01) * (1 - smooth((t - t[-1] + 2.5) / 2.45))
        for _ in range(3):
            out = limit(out * 10 ** ((MUSIC_LUFS - loudness(out)) / 20), 10 ** (MUSIC_PEAK_DB / 20))
        return out


# ------------------------------------------------------------------ Lumi's theme (G major)

THEME_A = ('G4:.5 B4:.5 A4:1 D5:1.5 B4:.5 | E5:1 D5:.5 B4:.5 D5:2 | C5:.5 E5:.5 D5:1 G5:1.5 E5:.5 | F#5:1 E5:.5 D5:.5 A4:2 |'
           'G4:.5 B4:.5 A4:1 D5:1.5 G5:.5 | E5:1 D5:.5 E5:.5 G5:1 Eb5:1 | D5:1.5 B4:.5 C5:.5 B4:.5 A4:1 | G4:3 r:1')
CHORDS_A = 'G69 | Em7 | Cadd9 | D9sus D7 | G/B | C6 Cm6 | G/D D9 | G69 |'
LINE_A = 'D4:2 B3:2 | G3:2 B3:2 | E4:2 G4:2 | G4:2 F#4:2 | G4:3 D4:1 | E4:2 Eb4:2 | D4:2 C4:2 | B3:4'

# The warm answer. Cm6 is the borrowed iv: Eb falls to D.
THEME_B = ('E5:1.5 G5:.5 D5:2 | D5:1.5 F#5:.5 B4:2 | C5:1 B4:.5 C5:.5 E5:1 G5:1 | E5:1.5 D5:.5 A4:2 |'
           'B4:.5 D5:.5 G5:1 F#5:1 D5:1 | E5:1.5 D5:.5 Eb5:1 C5:1 | B4:1 A4:.5 B4:.5 C5:1 A4:1 | G4:3 r:1')
CHORDS_B = 'Cmaj7 | Bm7 | Am7 | D9sus D7 | Gadd9/B | Cmaj7 Cm6 | G/D D9 | G69 |'
LINE_B = 'G4:2 E4:2 | F#4:2 D4:2 | E4:2 C4:2 | G4:2 F#4:2 | G4:2 D4:2 | E4:2 Eb4:2 | D4:2 C4:2 | B3:4'


def after(notes, bars):
    return [(beat + bars * 4, *rest) for beat, *rest in notes]


def between(notes, first_bar, last_bar):
    return [note for note in notes if first_bar * 4 <= note[0] < last_bar * 4]


def pad_notes(progression, **limits):
    return [(beat, length, note) for (beat, length, _), notes in zip(progression, voicings(progression, **limits))
            for note in notes]


def bass_note(symbol, low=33):
    """The bass tone in the octave from `low` (33 = A1) up; lower notes vanish on small speakers."""
    root = chord(symbol)[0]
    return low + (root - low) % 12


def fifth_of(symbol):
    """A good second bass tone: the fifth of the chord (or what the chord has near it), above the bass."""
    root = bass_note(symbol)
    tones = chord(symbol)[1]
    return root + next((step for step in (7, 6, 5, 4, 3, 8, 9) if (root + step) % 12 in tones), 0)


def arpeggio(progression, pattern, step, **limits):
    """Broken chords: pattern = indexes into the voicing (one bar long); past the last tone = an octave higher."""
    notes = []
    for (beat, length, _), tones in zip(progression, voicings(progression, **limits)):
        for index in range(int(round(length / step))):
            place = pattern[int(round((beat % 4) / step)) + index]
            notes.append((beat + index * step, step, tones[place % len(tones)] + 12 * (place // len(tones))))
    return notes


def phrase(beat):
    """Breathing: each 4-bar phrase swells to its third bar; first beats lean a little."""
    return 0.86 + 0.16 * np.sin(np.pi * ((beat % 16) + 2) / 18) + (0.05 if beat % 4 < 0.01 else 0)


# ------------------------------------------------------------------ the five pieces

def forest():
    """Calm morning. 84 bpm, 20 bars: theme (kalimba), answer (whistle), 4 bars of rest for the ear."""
    song = Song(84, 20, seed=11)
    harmony = changes(CHORDS_A + CHORDS_B + 'Cmaj7 | Gadd9/B | Am9 Cm6 | D9sus D7 |')
    theme_a, theme_b = score(THEME_A), after(score(THEME_B), 8)
    song.play('lead', kalimba, theme_a, 0.85, -0.08, accent=phrase)
    song.play('lead', whistle, theme_b, 0.42, 0.10, cut=0.97, accent=phrase)
    song.play('lead', kalimba, between(theme_b, 12, 16), 0.50, -0.15, accent=phrase)
    song.play('box', music_box, between(theme_a, 4, 7), 0.50, 0.25, up=12, accent=phrase)
    fills = score('r:4 | r:2 G5:.5 B5:.5 D6:1 | r:4 | r:2 D6:.5 C6:.5 A5:1 | r:4 | r:4 | r:4 | r:1.5 D5:.5 G5:.5 A5:.5 B5:1 |'
                  'r:2.5 B5:.5 G5:1 | r:2.5 F#5:.5 A5:1 | r:4 | r:2 C6:.5 A5:.5 F#5:1 | r:4 | r:4 | r:4 | r:1.5 D6:.5 B5:.5 A5:.5 G5:1 |'
                  'G5:.5 B5:.5 D6:1.5 B5:.5 G5:1 | D6:.5 B5:.5 A5:1.5 G5:.5 D5:1 | C6:1 B5:1 G5:1 Eb5:1 | D5:.5 E5:.5 G5:1 F#5:2')
    song.play('box', music_box, fills, 0.62, 0.30)
    figures = ((0, 1, 2, 3, 4, 3, 2, 1), (0, 2, 3, 4, 3, 2, 3, 1), (0, 1, 2, 4, 3, 2, 1, 2))
    for bar in range(20):
        part = between(arpeggio(harmony, figures[(bar // 2) % 3], 0.5, low=55, high=72), bar, bar + 1)
        song.play('harp', harp, part, 0.6, -0.32, accent=lambda beat: 1.0 if beat % 2 == 0 else 0.72)
    song.play('pad', pad, pad_notes(harmony, low=53, high=71), 0.6)
    song.play('line', cello, after(score(LINE_B), 8), 0.6, -0.2, accent=phrase)
    low = []
    for beat, length, symbol in harmony:
        low.append((beat, 1.5 if length > 2 else 1.75, bass_note(symbol), 1.0))
        if length > 2:
            low += [(beat + 2, 1.5, fifth_of(symbol), 0.75), (beat + 3.5, 0.5, bass_note(symbol), 0.5)]
    song.play('bass', bass, low, 0.8)
    return song.mix({'lead': (0, .30, 150), 'box': (-6, .42, 250), 'harp': (-8, .32, 130), 'pad': (-10, .30, 140),
                     'line': (-10, .30, 110), 'bass': (-6, .05, 35)}, reverb=2.0, air=5, top=10000)


def garden():
    """The theme walks: 112 bpm, light swing, 24 bars: theme, answer, call-and-response."""
    song = Song(112, 24, seed=22, swing=0.56, sloppy=0.005)
    harmony = changes(CHORDS_A + CHORDS_B + 'Em7 | A7 | C6 | D7 | Gadd9/B | C6 Cm6 | Am7 D7 | G6 D7 |')
    walk_a = score('G4:.5 B4:.5 A4:1 D5:.5 D5:1 B4:.5 | E5:1 D5:.5 B4:.5 D5:1 r:1 | C5:.5 E5:.5 D5:1 G5:.5 G5:1 E5:.5 | F#5:1 E5:.5 D5:.5 A4:1 r:1 |'
                   'G4:.5 B4:.5 A4:1 D5:1 r:.5 G5:.5 | E5:1 D5:.5 E5:.5 G5:1 Eb5:1 | D5:1 r:.5 B4:.5 C5:.5 B4:.5 A4:.5 F#4:.5 | G4:1 r:1 D5:.25 E5:.25 G5:.5 r:1')
    walk_b = after(score(
        'E5:1 r:.5 G5:.5 D5:1 r:1 | D5:1 r:.5 F#5:.5 B4:1 r:1 | C5:.5 r:.5 B4:.5 C5:.5 E5:.5 r:.5 G5:1 | E5:1 r:.5 D5:.5 A4:1 r:1 |'
        'B4:.5 D5:.5 G5:1 F#5:.5 r:.5 D5:1 | E5:1 r:.5 D5:.5 Eb5:.5 r:.5 C5:1 | B4:.5 r:.5 A4:.5 B4:.5 C5:.5 r:.5 A4:1 | G4:1 r:3'), 8)
    call = after(score('E5:.5 G5:.5 E5:.5 B4:.5 r:2 | E5:.5 G5:.5 E5:.5 C#5:.5 r:2 | E5:.5 G5:.5 A5:.5 G5:.5 E5:1 r:1 | F#5:.5 A5:.5 F#5:.5 D5:.5 C5:1 r:1 |'
                       'B4:.5 D5:.5 G5:1 r:2 | G5:.5 E5:.5 C5:1 r:2 | B4:.5 C5:.5 E5:.5 G5:.5 F#5:.5 E5:.5 D5:.5 A4:.5 | G4:1 r:3'), 16)
    reply = after(score('r:2 G4:.5 B4:.5 D5:1 | r:2 A4:.5 C#5:.5 E5:1 | r:3 C5:.5 D5:.5 | r:3 A4:.5 C5:.5 | r:2 B4:.5 D5:.5 G5:1 | r:2 G5:.5 Eb5:.5 C5:1 |'
                        'r:4 | r:2 D5:.5 r:.5 A4:.5 r:.5'), 16)
    song.play('lead', marimba, walk_a + walk_b + reply, 0.85, -0.10, accent=phrase)
    song.play('lead', pizzicato, walk_a, 0.30, 0.10, up=12, cut=0.7, accent=phrase)
    song.play('lead', whistle, between(walk_b, 8, 12), 0.16, 0.12, cut=0.8, accent=phrase)
    song.play('lead', whistle, call, 0.42, 0.15, cut=0.75, accent=phrase)
    answers = score('r:4 | r:3 G5:.5 A5:.5 | r:4 | r:3 F#5:.5 A5:.5 | r:4 | r:4 | r:4 | r:3 B5:.5 G5:.5 |'
                    'r:3 B5:.5 G5:.5 | r:3 A5:.5 F#5:.5 | r:4 | r:3 C6:.5 A5:.5 | r:4 | r:4 | r:4 | r:1.5 G5:.5 A5:.5 B5:.5 D6:.5 r:.5')
    song.play('box', music_box, answers, 0.6, 0.35)
    comp, low = [], []
    for (beat, length, symbol), notes in zip(harmony, voicings(harmony, low=57, high=74)):
        busy = (int(beat) // 4) % 4 == 3
        hits = ((1, .9), (3, .9), (3.5, .55)) if busy else ((1, .9), (2.5, .55), (3, .9))
        comp += [(beat + at, 0.5, note, force) for at, force in hits if at < length for note in notes]
        low.append((beat, 0.9, bass_note(symbol), 1.0))
        if length > 2:
            low += [(beat + 2, 0.8, fifth_of(symbol), 0.85), (beat + 3.5, 0.45, bass_note(symbol) + 12, 0.5)]
        else:
            low.append((beat + 1.5, 0.45, fifth_of(symbol), 0.55))
    song.play('comp', pizzicato, comp, 0.6, 0.28)
    song.play('bass', bass, low, 0.8)
    song.play('pad', pad, pad_notes(harmony, low=53, high=71), 0.5)
    song.play('shaker', shaker, [(b, .5, 60, 1.0 if b % 1 == 0.5 else 0.55) for b in np.arange(0, 96, 0.5)], 0.7, -0.35)
    song.play('kick', kick, [(bar * 4 + at, 1, 36, f) for bar in range(24)
                             for at, f in ((0, 1), (2, .8)) + (((3.5, .5),) if bar % 4 == 3 else ())], 0.7)
    song.play('wood', wood_block, [(bar * 4 + at, .5, note, f) for bar in range(24)
                                   for at, note, f in (((1.5, 84, .7), (3, 79, .9)) if bar % 2 else ((2.5, 79, .6),))], 0.6, 0.4)
    song.play('brush', brush, [(b, 1, 60) for b in range(1, 96, 2)], 0.6, 0.05)
    return song.mix({'lead': (0, .20, 150), 'box': (-7, .35, 250), 'comp': (-7, .20, 130), 'pad': (-14, .25, 150),
                     'bass': (-7, .04, 35), 'shaker': (-18, .10, 1500), 'kick': (-15, .03, 35),
                     'wood': (-15, .25, 300), 'brush': (-17, .15, 150)}, reverb=1.3, top=9000)


def chase():
    """The theme runs: 150 bpm, 24 bars, E minor leaning back to G major, so it is exciting, not dark."""
    song = Song(150, 24, seed=33, sloppy=0.004)
    harmony = changes('Em | Em7/D | Cadd9 | B7 |' 'Em7 | Gadd9 | Cadd9 | D9sus D7 | Em7 | C6 Cm6 | G/D D9 | G6 |'
                      'Cmaj7 | Bm7 | Am7 | D9sus D7 | Gadd9/B | C6 Cm6 | G/D D9 | Em |' 'C6 | D6 | Em7 | B7 |')
    theme = after(score(THEME_A), 4) + after(score(THEME_B), 12)
    hook = score('E5:.5 B4:.5 G4:.5 B4:.5 E5:.5 G5:.5 F#5:.5 E5:.5 | D5:.5 B4:.5 G4:.5 B4:.5 D5:.5 G5:.5 F#5:.5 D5:.5 |'
                 'C5:.5 G4:.5 E4:.5 G4:.5 C5:.5 E5:.5 D5:.5 C5:.5 | B4:.5 F#4:.5 D#4:.5 F#4:.5 B4:.5 D#5:.5 F#5:.5 A5:.5')
    hook += after(score('E5:.5 G4:.5 C5:.5 E5:.5 G5:1.5 E5:.5 | F#5:.5 A4:.5 D5:.5 F#5:.5 A5:1.5 F#5:.5 |'
                        'G5:.5 E5:.5 B4:.5 E5:.5 G5:.5 A5:.5 G5:.5 E5:.5 | D#5:.5 B4:.5 F#4:.5 B4:.5 D#5:.5 F#5:.5 A5:1'), 20)
    song.play('lead', short_strings, theme, 0.75, -0.12, cut=0.92, accent=phrase)
    song.play('lead', marimba, theme, 0.60, 0.15, accent=phrase)
    song.play('lead', marimba, hook, 0.80, 0.05, accent=phrase)
    song.play('lead', pizzicato, hook, 0.50, -0.2, accent=phrase)
    song.play('line', cello, after(score(LINE_A), 4) + after(score(LINE_B), 12), 0.6, -0.25, cut=0.95)
    stabs, low, run = [], [], []
    for index, ((beat, length, symbol), notes) in enumerate(zip(harmony, voicings(harmony, low=57, high=74))):
        for at, force in ((0, 1.0), (1.5, .8), (3, .9)) if length > 2 else ((0, 1.0), (1.5, .8)):
            stabs += [(beat + at, 0.4, note, force) for note in notes]
        run += [(beat + at, .5, notes[place], .9 if at % 1 == 0 else .6)
                for at, place in zip(np.arange(0, length, .5), (0, 2, 1, -1, 2, 1, -1, 2))]
        root, fifth, goal = bass_note(symbol), fifth_of(symbol), bass_note(harmony[(index + 1) % len(harmony)][2])
        near = [n for n in (goal + 2, goal + 1, goal - 1, goal - 2) if n % 12 in (7, 9, 11, 0, 2, 4, 6)]   # step in G major
        lead_in = near[0] if goal < root else near[-1]
        steps = (root, root, fifth, root, root + 12, root, fifth, lead_in) if length > 2 else (root, root, fifth, lead_in)
        low += [(beat + at * .5, .45, note, 1.0 if at % 2 == 0 else .7) for at, note in enumerate(steps)]
    song.play('stabs', short_strings, stabs, 0.6, 0.25)
    song.play('run', pizzicato, run, 0.6, -0.35)
    song.play('bass', bass, low, 0.8)
    song.play('pad', pad, pad_notes(harmony, low=53, high=71), 0.5)
    # Brush "train" beat: quiet eighths, strong on 2 and 4, a small roll at the end of each 4th bar.
    train = [(b, .5, 60, 1.0 if b % 2 == 1 else (.42 if b % 1 else .30)) for b in np.arange(0, 96, 0.5)]
    train += [(bar * 4 + at, .25, 60, f) for bar in range(3, 24, 4) for at, f in ((3.25, .4), (3.75, .6))]
    song.play('brush', brush, train, 0.7, 0.08)
    song.play('kick', kick, [(bar * 4 + at, 1, 36, f) for bar in range(24) for at, f in ((0, 1), (1.5, .6), (2, .9))], 0.8)
    song.play('shaker', shaker, [(b, .5, 60, 1.0 if b % 1 == 0.5 else .5) for b in np.arange(0, 96, 0.5)], 0.6, -0.4)
    song.play('wood', wood_block, [(bar * 4 + at, .5, note) for bar in range(1, 24, 2) for at, note in ((2.5, 79), (3.5, 84))], 0.6, 0.4)
    return song.mix({'lead': (0, .18, 150), 'line': (-9, .20, 110), 'stabs': (-8, .18, 160), 'run': (-10, .18, 150),
                     'pad': (-15, .2, 160), 'bass': (-6, .03, 38), 'brush': (-12, .12, 150), 'kick': (-13, .02, 38),
                     'shaker': (-19, .1, 1500), 'wood': (-17, .2, 300)}, reverb=1.1, top=9000)


THIEF_CHORDS = ('Em | Em6 | Am | B7 | Em | C7 | F#m7b5 B7 | Em |' 'G6 | B7 | C6 | Cm6 | G/D | D#dim7 | Em A7 | B7 |'
                'Em | C#m7b5 | C7 | B7 | Em | C#m7b5 | F#7 B7 | Em B7 |')
# Lumi's cell G B A D turned into minor with a chromatic step: E G F# A#-B. The thief mocks the theme.
THIEF_CLARINET = (
    'E4:.5 G4:.5 F#4:1 A#4:.5 B4:1.5 | r:.5 B4:.25 A#4:.25 B4:.5 G4:.5 E4:1 r:1 | A4:.5 C5:.5 B4:1 D#5:.5 E5:1.5 | r:.5 D#5:.25 D5:.25 D#5:.5 B4:.5 F#4:1 r:1 |'
    'E4:.5 G4:.5 F#4:1 A#4:.5 B4:.5 E5:1 | E5:.5 D#5:.25 E5:.25 G5:.5 E5:.5 Bb4:1 r:1 | A4:.5 C5:.5 E5:.5 C5:.5 D#5:.5 B4:.5 A4:.5 F#4:.5 | G4:.5 F#4:.5 E4:1 r:2 |'
    'r:4 | r:3 F#5:.25 G5:.25 F#5:.5 | r:4 | r:3 G5:.25 Ab5:.25 G5:.5 | r:4 | r:3 A5:.25 Bb5:.25 A5:.5 | r:4 | F#5:.5 E5:.5 D#5:.5 C5:.5 B4:1 r:1 |'
    'r:1 B4:.25 C5:.25 B4:.5 r:1 B4:.25 C5:.25 B4:.5 | r:4 | r:1 Bb4:.25 B4:.25 Bb4:.5 r:1 G4:.5 E4:.5 | r:4 |'
    'B4:.25 C5:.25 B4:.5 r:1 E5:.25 F5:.25 E5:.5 r:1 | G5:.25 A5:.25 G5:.5 r:1 E5:.5 C#5:.5 B4:1 | A#4:.5 C#5:.5 E5:.5 C#5:.5 D#5:.5 B4:.5 A4:.5 F#4:.5 | E4:.5 r:.5 E4:.5 r:2.5')
THIEF_BRASS = (
    'r:4 | r:3 D#4:.5 E4:.5 | r:4 | r:3 A4:.5 A#4:.5 | r:4 | r:3 Bb4:.5 A4:.5 | r:4 | r:2 D#4:.5 E4:1 r:.5 |'
    'B4:1 D5:.5 B4:.5 G5:1 r:1 | B4:1 D#5:.5 B4:.5 F#5:1 r:1 | C5:1 E5:.5 C5:.5 G5:.5 A5:.5 G5:1 | C5:1 Eb5:.5 C5:.5 A4:1 r:1 |'
    'B4:1 D5:.5 B4:.5 G5:1 D5:1 | C5:1 D#5:.5 C5:.5 F#5:1 r:1 | G5:.5 F#5:.5 E5:1 C#5:.5 E5:.5 G5:1 | r:4 |'
    'r:4 | r:1 G4:.5 F#4:.5 r:1 G4:.5 E4:.5 | r:4 | r:1 F#4:.5 F4:.5 F#4:1 A4:1 | r:4 | r:4 | r:4 | r:2 B3:.5 D#4:.5 F#4:.5 A4:.5')


def thief():
    """Duel with a cheeky raccoon: 126 bpm, 24 bars, E minor, tango bass, clarinet and muted brass tease each other."""
    song = Song(126, 24, seed=44, sloppy=0.005)
    harmony = changes(THIEF_CHORDS)
    song.play('lead', clarinet, score(THIEF_CLARINET), 0.7, -0.15, cut=0.72, accent=phrase)
    song.play('lead', muted_brass, score(THIEF_BRASS), 0.62, 0.18, cut=0.75, accent=phrase)
    song.play('double', pizzicato, between(score(THIEF_CLARINET), 0, 8), 0.6, -0.3, accent=phrase)
    comp, low = [], []
    for index, ((beat, length, symbol), notes) in enumerate(zip(harmony, voicings(harmony, low=55, high=72))):
        sneaky = beat >= 64                                        # last 8 bars: tiptoe, few chords
        root, fifth, goal = bass_note(symbol), fifth_of(symbol), bass_note(harmony[(index + 1) % len(harmony)][2])
        slide = goal + 1 if goal < root else goal - 1              # chromatic step into the next chord
        if sneaky and length > 2:
            low += [(beat, .5, root, 1), (beat + 1, .5, fifth, .7), (beat + 2, .5, root, .9), (beat + 3, .5, slide, .8)]
        elif length > 2:                                           # habanera: long, short, step, step
            low += [(beat, 1.3, root, 1), (beat + 1.5, .4, root + 12, .7), (beat + 2, .8, fifth, .9), (beat + 3, .5, root, .6),
                    (beat + 3.5, .4, slide, .8)]
        else:
            low += [(beat, .8, root, 1), (beat + 1, .4, fifth, .7), (beat + 1.5, .4, slide, .8)]
        hits = ((1, .6), (3, .6)) if sneaky else ((0, .5), (1.5, .75), (2, 1), (3, .7))
        comp += [(beat + at, 0.4, note, force) for at, force in hits if at < length for note in notes]
    song.play('comp', pizzicato, comp, 0.6, 0.30)
    song.play('bass', bass, low, 0.8)
    song.play('bass', pizzicato, low, 0.35, up=12)
    song.play('pad', cello, between(pad_notes(harmony, low=53, high=71), 8, 16), 0.5, cut=0.9)
    song.play('kick', kick, [(bar * 4 + at, 1, 36, f) for bar in range(24) for at, f in ((0, 1), (1.5, .6), (2, .8))
                             if bar < 16 or at == 0], 0.7)
    song.play('brush', brush, [(bar * 4 + at, 1, 60, f) for bar in range(24) for at, f in ((1, .8), (3, 1), (3.5, .5))
                               if bar < 16 or at == 3], 0.6, 0.05)
    song.play('wood', wood_block, [(bar * 4 + at, .5, note, f) for bar in range(24)
                                   for at, note, f in ((0, 76, .5), (1, 81, .6), (2, 76, .5), (3, 81, .6), (3.5, 86, .8))
                                   if bar >= 16 or at in (1, 3.5)], 0.6, 0.4)
    song.play('shaker', shaker, [(b, .5, 60, 1.0 if b % 2 == 1.5 else .5) for b in np.arange(0, 96, 0.5)], 0.6, -0.4)
    return song.mix({'lead': (0, .18, 150), 'double': (-9, .2, 150), 'comp': (-8, .2, 140), 'pad': (-12, .25, 150),
                     'bass': (-6, .04, 38), 'kick': (-14, .02, 38), 'brush': (-15, .15, 150), 'wood': (-13, .25, 300),
                     'shaker': (-20, .1, 1500)}, reverb=1.1, air=2, top=8500)


def valley():
    """Sunset over the valley: 76 bpm, the full theme, wide strings, then the last chord rings out. Not a loop."""
    song = Song(76, 17, seed=55, loop=False, tail=5.5, sloppy=0.009)
    harmony = changes(CHORDS_A + CHORDS_B)
    theme_a, theme_b = score(THEME_A), after(score(THEME_B), 8)

    def rise(beat):
        return phrase(beat) * (0.70 + 0.30 * smooth(beat / 48)) * (1 - 0.30 * smooth((beat - 56) / 10))

    song.play('lead', horn, theme_a, 0.52, -0.10, cut=0.98, accent=rise)
    song.play('lead', kalimba, theme_a, 0.32, 0.12, accent=rise)
    song.play('lead', broad_strings, theme_b, 0.80, 0.05, accent=rise)
    song.play('lead', broad_strings, theme_b, 0.28, -0.05, up=12, accent=rise)
    song.play('lead', whistle, between(theme_a, 4, 8), 0.18, 0.15, accent=rise)
    song.play('line', cello, score(LINE_A) + after(score(LINE_B), 8), 0.7, -0.25, accent=rise)
    song.play('pad', pad, pad_notes(harmony, low=53, high=72) + [(64, 6, n) for n in (55, 62, 67, 69, 71)], 0.6, accent=rise)
    song.play('harp', harp, arpeggio(harmony, (0, 1, 2, 3, 4, 5, 6, 5), 0.5, low=52, high=69), 0.6, -0.3, accent=rise)
    song.play('harp', harp, [(64 + i * 0.28, 1, n) for i, n in enumerate((43, 50, 55, 59, 62, 67, 69, 74, 79))], 0.55, -0.1)
    sparkle = score('r:4 | r:2.5 G5:.5 B5:1 | r:4 | r:2.5 C6:.5 A5:1 | r:4 | r:4 | r:4 | r:1.5 D5:.5 G5:.5 A5:.5 B5:1 |'
                    'r:2.5 B5:.5 G5:1 | r:2.5 A5:.5 F#5:1 | r:4 | r:2.5 C6:.5 A5:1 | r:4 | r:4 | r:4 | r:1.5 D6:.5 B5:.5 A5:.5 G5:1 |'
                    'r:3 D6:1 | B5:1 G6:3')
    song.play('box', music_box, sparkle, 0.6, 0.35)
    low = [(64, 6, 31, .9), (64, 6, 43, .6)]
    for beat, length, symbol in harmony:
        low.append((beat, length * .95, bass_note(symbol), 1.0))
        if length > 2:
            low.append((beat + 2.5, 1.4, fifth_of(symbol), 0.6))
    song.play('bass', bass, low, 0.8, accent=rise)
    song.play('drum', low_drum, [(28, 1, 43, .35), (30, 1, 43, .5), (31, 1, 43, .65), (32, 2, 36, 1), (48, 2, 43, .8),
                                 (60, 2, 38, .5), (64, 2, 43, .8)], 0.7)
    return song.mix({'lead': (0, .38, 140), 'line': (-8, .35, 100), 'pad': (-7, .40, 130), 'harp': (-9, .38, 100),
                     'box': (-9, .50, 250), 'bass': (-8, .08, 33), 'drum': (-21, .25, 35)}, reverb=2.8, air=4, top=9500)


# ------------------------------------------------------------------ sounds: rng -> (n) or (2, n)

def sweep(rng, length, centre, width):
    """Noise through a band that moves: centre(x) in Hz for x = 0..1, width in octaves. Peak 1."""
    size, hop = 1024, 256
    count = int(length * RATE)
    raw = rng.standard_normal(count + 2 * size)
    out, window = np.zeros(raw.size), np.hanning(size)
    freq = np.maximum(np.fft.rfftfreq(size, 1 / RATE), 1)
    for start in range(0, raw.size - size, hop):
        x = np.clip((start - size / 2) / count, 0, 1)
        gain = np.exp(-(np.log2(freq / centre(x)) / width) ** 2) * np.sqrt(1000 / centre(x))
        out[start:start + size] += np.fft.irfft(np.fft.rfft(raw[start:start + size] * window) * gain, size) * window
    out = out[size:size + count]
    return out / np.max(np.abs(out))


def lay(out, sound, at, gain=1.0):
    start = int(at * RATE)
    sound = sound[..., :max(0, out.shape[-1] - start)]
    out[..., start:start + sound.shape[-1]] += sound * gain


def echoed(rng, out, length, bright, amount):
    """Stereo sound + reverb, same length."""
    echo = room(rng, length, bright)
    size = out.shape[1] + echo.shape[1]
    return out + amount * np.fft.irfft(np.fft.rfft(out, size) * np.fft.rfft(echo, size), size)[:, :out.shape[1]]


def snap(rng, freq, decay):
    """One dry twig: a short noise tick with a small wooden ring."""
    t = seconds(0.05)
    tick = noise(rng, t.size, band(freq * .5, freq * 2.2, 1)) * np.exp(-t * decay * 1.4) * 0.5
    return (tick + np.sin(TAU * freq * t) * np.exp(-t * decay)) * smooth(t / 0.0012) * (1 - smooth((t - .035) / .015))


def move(rng):
    """New move: Lumi's cell G B A D runs up into a shining G chord. Stereo."""
    out = np.zeros((2, int(1.95 * RATE)))
    beat = 0.115
    for index, name in enumerate(('G4', 'B4', 'A4', 'D5')):
        for tool, up, gain, side in ((kalimba, 12, .55, .9), (muted_brass, 0, .30, 1.1), (music_box, 24, .16, 1.0)):
            sound = tool(midi(name) + up, beat * .9, .8, rng) * gain * (0.8 + 0.07 * index)
            lay(out, np.stack([sound * side, sound * (2 - side)]), index * beat)
    for index, name in enumerate(('G4', 'D5', 'G5', 'B5', 'D6', 'G6')):
        sound = music_box(midi(name), 1, .8, rng) * .34
        lay(out, np.stack([sound * (1.2 - .08 * index), sound * (.8 + .08 * index)]), 4 * beat + index * .018)
    for name in ('G3', 'D4', 'G4', 'B4'):
        lay(out, strings(midi(name), 0.75, .9, rng, attack=.03, release=.5, bright=1500) * .20, 4 * beat)
    for index, name in enumerate(('D7', 'B6', 'G7')):
        lay(out, np.stack([music_box(midi(name), 1, .4, rng)] * 2), 4 * beat + .20 + index * .09, .07)
    return echoed(rng, out, 0.9, 1.0, .22) * (1 - smooth((np.arange(out.shape[1]) / RATE - 1.45) / .5))


def rice(rng):
    """Rice ball: two quick plucks up, D - G."""
    out = np.zeros(int(0.27 * RATE))
    lay(out, kalimba(midi('D5'), 1, .6, rng), 0, .7)
    lay(out, kalimba(midi('G5'), 1, .7, rng), 0.055, 1.0)
    return out * np.exp(-np.arange(out.size) / RATE * 8)


def thorn_cut(rng):
    out = np.zeros(int(0.52 * RATE))
    t = seconds(0.16)
    lay(out, sweep(rng, 0.16, lambda x: 900 + 2600 * x, .7) * np.sin(np.pi * t / .16) ** 2, 0, .45)       # blade
    t = seconds(0.18)
    lay(out, np.sin(TAU * (95 * t + 3 * (1 - np.exp(-t * 40)))) * np.exp(-t * 26) * smooth(t / .003), .06, .42)  # weight
    for _ in range(70):                                                                                   # twigs
        at = .055 + rng.exponential(.13)
        if at < .46:
            lay(out, snap(rng, rng.uniform(500, 2400), rng.uniform(90, 200)), at, rng.uniform(.2, .6) * np.exp(-(at - .05) * 3.5))
    return shape(out, low_pass(6500))


def thorn_grow(rng):
    length = 0.82
    t = seconds(length)
    x = t / length
    ticks = np.flatnonzero(np.diff(np.floor(np.cumsum(24 + 95 * x ** 1.5) / RATE)))      # creak: wood ticks get faster
    out = np.zeros(t.size)
    for start in ticks:
        lay(out, snap(rng, (330 + 520 * start / t.size) * rng.uniform(.9, 1.12), 110), start / RATE, rng.uniform(.5, 1) * .4)
    out += sweep(rng, length, lambda x: 350 + 1500 * x ** 1.3, .8) * (x ** 1.6) * .40
    out += np.sin(TAU * np.cumsum(60 + 50 * x) / RATE) * .13 * x
    out *= smooth(t / .05) * (1 - smooth((t - .66) / .15))
    for _ in range(7):
        lay(out, snap(rng, rng.uniform(700, 1900), 110), .60 + rng.uniform(0, .09), rng.uniform(.2, .45))    # tips
    return shape(out, low_pass(6000))


def thorn_no(rng):
    t = seconds(0.21)
    wood = sum(level * np.sin(TAU * freq * t) * np.exp(-t * decay)
               for freq, level, decay in ((240, 1, 38), (415, .75, 48), (690, .4, 70), (1130, .16, 110)))
    knock = noise(rng, t.size, band(300, 2200, 1)) * np.exp(-t * 170) * .5
    return (wood + knock) * smooth(t / .0015) * (1 - smooth((t - .16) / .05))


def steal(rng):
    out = np.zeros(int(0.62 * RATE))
    t = seconds(0.40)
    lay(out, sweep(rng, .40, lambda x: 450 + 2100 * x ** 2, .55) * smooth(t / .22) * (1 - smooth((t - .30) / .09)), 0, .6)
    slide = np.cumsum(330 + 620 * (t / .4) ** 2) / RATE                    # small slide whistle under the whoosh
    lay(out, np.sin(TAU * slide) * smooth(t / .15) * (1 - smooth((t - .31) / .07)), 0, .16)
    t = seconds(0.11)
    pop = np.sin(TAU * np.cumsum(260 + 900 * np.minimum(t / .045, 1) ** 1.5) / RATE)
    lay(out, pop * smooth(t / .003) * np.exp(-t * 34) * (1 - smooth((t - .08) / .03)), .41, 1.0)
    return out


def laugh(rng):
    """'Kye-kye-kye-kye-kye-heh': buzzy little voice through moving mouth formants."""
    out = np.zeros(int(0.84 * RATE))
    at = 0.0
    for index, (pitch, length) in enumerate(((560, .085), (640, .080), (600, .080), (680, .080), (620, .085), (520, .16))):
        t = seconds(length + .03)
        x = np.clip(t / length, 0, 1)
        freq = pitch * (1.10 - .28 * x) * (1 + .025 * np.sin(TAU * 38 * t))              # each syllable falls, with a chatter
        phase = np.cumsum(freq) / RATE
        mouth = 900 + 700 * np.sin(np.pi * x)                                            # closed - open - closed
        voice = .10 * noise(rng, t.size, band(900, 3500))
        for n in range(1, 10):
            f = n * freq
            level = np.exp(-((f - mouth) / 420) ** 2) + .45 * np.exp(-((f - 2500) / 600) ** 2) + (.30 if n == 1 else 0)
            voice += level * n ** -.35 * np.sin(TAU * n * phase)
        lay(out, voice * hold(t, length - .015, .012, .035), at, (.8, .95, .9, 1, .85, .7)[index])
        lay(out, snap(rng, 1500, 160), at, .22)                                          # the 'k'
        at += length + .040
    return shape(out, low_pass(5500))


# ------------------------------------------------------------------ files

SONGS = {'forest': forest, 'garden': garden, 'chase': chase, 'thief': thief, 'valley': valley}
SOUNDS = {'move': move, 'rice': rice, 'thorn_cut': thorn_cut, 'thorn_grow': thorn_grow, 'thorn_no': thorn_no,
          'steal': steal, 'laugh': laugh}


def finish_sound(sound):
    """Take out rumble, soften the very edges, set the peak."""
    sound = np.atleast_2d(sound)
    count = sound.shape[1]
    sound = shape(np.pad(sound, ((0, 0), (0, 4096))), high_pass(45))[:, :count]
    t = np.arange(count) / RATE
    sound = sound * smooth(t / .0015) * (1 - smooth((t - t[-1] + .03) / .029))
    return sound * 10 ** (SOUND_PEAK_DB / 20) / np.max(np.abs(sound))


def save(sound, path):
    """float (channels, n) -> ogg, without time stamps, so the file is the same every run."""
    pcm = np.round(np.clip(sound, -1, 1) * 32767).astype('<i2')
    with tempfile.TemporaryDirectory() as folder:
        source = os.path.join(folder, 'sound.wav')
        with wave.open(source, 'wb') as file:
            file.setnchannels(pcm.shape[0])
            file.setsampwidth(2)
            file.setframerate(RATE)
            file.writeframes(pcm.T.tobytes())
        subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-i', source, '-map_metadata', '-1', '-fflags', '+bitexact',
                        '-flags:a', '+bitexact', '-c:a', 'libvorbis', '-q:a', '5', path], check=True)
    print(f'{path}  {sound.shape[1] / RATE:.3f} s  {sound.shape[1]} samples', flush=True)


def main(wanted):
    os.makedirs(MUSIC_DIR, exist_ok=True)
    os.makedirs(SOUND_DIR, exist_ok=True)
    for name, build in SONGS.items():
        if not wanted or name in wanted:
            save(build(), f'{MUSIC_DIR}/{name}.ogg')
    for index, (name, build) in enumerate(SOUNDS.items()):
        if not wanted or name in wanted:
            save(finish_sound(build(np.random.default_rng(100 + index))), f'{SOUND_DIR}/opening_{name}.ogg')


if __name__ == '__main__':
    main(sys.argv[1:])
