#!/usr/bin/env python3
# Nurmadog procedural audio: punch impacts, swings, crowd loops, breathing,
# bell, referee count voice (formant synthesis, Russian numerals), story
# dialogue lines, hospital ambience, menu/tension music loops.
import math, os, struct, wave
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets/Resources/Audio")
os.makedirs(OUT, exist_ok=True)
SR = 44100

def save_wav(name, left, right=None):
    if right is None:
        right = left
    n = min(len(left), len(right))
    inter = np.empty(n * 2, np.int16)
    inter[0::2] = np.clip(left[:n] * 32767, -32767, 32767).astype(np.int16)
    inter[1::2] = np.clip(right[:n] * 32767, -32767, 32767).astype(np.int16)
    with wave.open(os.path.join(OUT, name), "wb") as w:
        w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes(inter.tobytes())
    print("wav", name, round(n / SR, 2), "s")

def noise(n, rng):
    return rng.standard_normal(n).astype(np.float64)

def bandpass(x, lo, hi, sr=SR):
    """FFT bandpass with soft edges."""
    X = np.fft.rfft(x)
    f = np.fft.rfftfreq(len(x), 1 / sr)
    g = np.zeros_like(f)
    m = (f >= lo) & (f <= hi)
    g[m] = 1.0
    # soft edges
    for edge, fw in ((lo, lo * 0.4), (hi, hi * 0.25)):
        sel = np.abs(f - edge) < fw
        g[sel] = np.maximum(g[sel], 0.5 * (1 + np.cos(np.pi * (f[sel] - edge) / fw)) * (1 if edge == lo else 1))
    g = np.clip(g, 0, 1)
    y = np.fft.irfft(X * g, len(x))
    return y

def lowpass(x, hi):
    return bandpass(x, 1, hi)

def env_adsr(n, a, d, s=0.0, r=0.0):
    e = np.ones(n)
    na, nd = int(a * n), int(d * n)
    if na > 0: e[:na] = np.linspace(0, 1, na)
    if nd > 0: e[na:na + nd] = np.linspace(1, max(s, 0.0), nd)
    return e

def exp_decay(n, tau_frac=0.35):
    t = np.linspace(0, 1, n)
    return np.exp(-t / max(0.02, tau_frac))

def sine_sweep(n, f0, f1, rng_phase=0.0):
    t = np.arange(n) / SR
    f = f0 + (f1 - f0) * (np.arange(n) / max(1, n - 1))
    ph = 2 * math.pi * np.cumsum(f) / SR + rng_phase
    return np.sin(ph)

def loop_xfade(x, fade_s=2.0):
    n = int(fade_s * SR)
    if len(x) <= 2 * n: return x
    y = x.copy()
    w = np.linspace(0, 1, n)[:, None].ravel() if x.ndim > 1 else np.linspace(0, 1, n)
    y[:n] = y[:n] * w + x[-n:] * (1 - w)
    return y[:len(x) - n] if False else x  # keep length; caller crossfades externally

def make_loop(x, fade_s=2.0):
    n = int(fade_s * SR)
    if len(x) <= 2 * n: return x
    head = x[:n].copy(); tail = x[-n:].copy()
    w = np.linspace(0, 1, n)
    blended = tail * (1 - w) + head * w
    return np.concatenate([blended, x[n:-n] if len(x) > 2 * n else x[n:len(x)-n]])

# ------------------------------------------------------------- impacts -----
def punch(kind, seed):
    rng = np.random.default_rng(seed)
    if kind == "body":
        dur, f0, f1, tau = 0.30, 105, 46, 0.30
        nz_lo, nz_hi, nz_g, nz_d = 200, 900, 0.55, 0.10
        ring_f, ring_g = 0, 0
    elif kind == "head":
        dur, f0, f1, tau = 0.24, 230, 115, 0.24
        nz_lo, nz_hi, nz_g, nz_d = 900, 5200, 0.75, 0.055
        ring_f, ring_g = 2450, 0.10
    elif kind == "power":  # hook / uppercut
        dur, f0, f1, tau = 0.42, 82, 38, 0.34
        nz_lo, nz_hi, nz_g, nz_d = 150, 1600, 0.85, 0.14
        ring_f, ring_g = 1900, 0.05
    elif kind == "block":
        dur, f0, f1, tau = 0.18, 165, 95, 0.3
        nz_lo, nz_hi, nz_g, nz_d = 500, 2400, 0.5, 0.07
        ring_f, ring_g = 0, 0
    else:  # knockdown big thud (handled separately too)
        dur, f0, f1, tau = 0.7, 70, 30, 0.4
        nz_lo, nz_hi, nz_g, nz_d = 100, 900, 0.9, 0.3
        ring_f, ring_g = 0, 0
    n = int(dur * SR)
    body = sine_sweep(n, f0, f1) * exp_decay(n, tau) * 0.95
    body += np.sin(2 * np.pi * (f1 * 1.9) * np.arange(n) / SR) * exp_decay(n, tau * 0.7) * 0.25
    nz = bandpass(noise(n, rng), nz_lo, nz_hi)
    nz *= exp_decay(n, nz_d * 3) * nz_g
    # leather smack transient
    click = noise(n, rng) * np.exp(-np.arange(n) / (0.004 * SR)) * 0.5
    y = body + nz + click
    if ring_g > 0:
        y += np.sin(2 * np.pi * ring_f * np.arange(n) / SR) * exp_decay(n, 0.10) * ring_g
    # slight pitch envelope wobble of the meat noise for realism
    return y / (np.max(np.abs(y)) + 1e-9) * 0.92

def swing(seed, power=1.0):
    rng = np.random.default_rng(seed)
    dur = 0.22 + 0.06 * power
    n = int(dur * SR)
    x = noise(n, rng)
    # time-varying bandpass approximated by two filtered chunks crossfaded
    lo = bandpass(x, 500, 1400); hi = bandpass(x, 1800, 5200)
    t = np.linspace(0, 1, n)
    w = np.sin(np.pi * np.clip(t, 0, 1)) ** 1.5
    y = (lo * (1 - w) + hi * w * 0.9 * (0.7 + 0.3 * power)) * np.sin(np.pi * t) ** 0.7
    return y / (np.max(np.abs(y)) + 1e-9) * (0.5 + 0.25 * power)

def bell(n_strikes=3, gap=0.55):
    dur = gap * (n_strikes - 1) + 1.6
    n = int(dur * SR); y = np.zeros(n)
    t = np.arange(n)
    partials = [(1568, 1.0, 0.55), (2093, 0.55, 0.38), (2637, 0.3, 0.26), (3520, 0.18, 0.16), (1244, 0.4, 0.5)]
    for s in range(n_strikes):
        start = int(s * gap * SR)
        seg_len = n - start
        tt = np.arange(seg_len) / SR
        sig = np.zeros(seg_len)
        for f, g, tau in partials:
            sig += np.sin(2 * np.pi * f * tt) * np.exp(-tt / tau) * g
        sig *= np.exp(-np.arange(seg_len) / (0.006 * SR)) * 0.0 + 1
        # strike clang
        sig[:int(0.02 * SR)] += noise(int(0.02 * SR), np.random.default_rng(s)) * np.exp(-np.arange(int(0.02 * SR)) / (0.004 * SR)) * 0.5
        y[start:start + seg_len] += sig * 0.5
    return y / (np.max(np.abs(y)) + 1e-9) * 0.85

# ------------------------------------------------------- formant voice -----
FORMANTS = {  # (F1, F2, F3)
    'а': (730, 1090, 2440), 'о': (570, 840, 2410), 'у': (300, 870, 2240),
    'э': (530, 1840, 2480), 'ы': (400, 1100, 2240), 'и': (270, 2290, 2950),
    'е': (430, 2100, 2600), 'ё': (430, 2100, 2600),
}
def voiced_segment(sym, dur, f0, rng, soft=False):
    n = int(dur * SR)
    t = np.arange(n) / SR
    if sym in FORMANTS:
        F1, F2, F3 = FORMANTS[sym]
        if soft: F2 = min(F2 * 1.12, 3200)
        # harmonic source
        sig = np.zeros(n)
        ph = 2 * math.pi * np.cumsum(np.full(n, f0)) / SR
        for k in range(1, 34):
            sig += np.sin(ph * k) / (k ** 1.25)
        # spectral envelope bumps
        X = np.fft.rfft(sig); fr = np.fft.rfftfreq(n, 1 / SR)
        env = np.full_like(fr, 0.05)
        for fc, bw, g in ((F1, 110, 1.0), (F2, 130, 0.85), (F3, 220, 0.4)):
            env += g * np.exp(-0.5 * ((fr - fc) / bw) ** 2)
        sig = np.fft.irfft(X * env, n)
        # slight breath noise
        sig += bandpass(noise(n, rng), 1800, 5000) * 0.03
        return sig
    if sym in 'мн':
        sig = np.sin(2 * math.pi * f0 * 1.0 * t) + 0.5 * np.sin(2 * math.pi * 250 * t) + 0.25 * np.sin(2 * math.pi * 750 * t)
        return sig * 0.6
    if sym == 'л':
        return voiced_segment('а', dur, f0, rng, soft=True) * 0.7
    if sym in 'вз':
        mix = voiced_segment('э', dur, f0, rng) * 0.35 + bandpass(noise(n, rng), 900, 3500) * 0.8
        return mix
    if sym == 'ж':
        return voiced_segment('э', dur, f0, rng) * 0.4 + bandpass(noise(n, rng), 700, 2600) * 1.1
    if sym == 'р':
        base = voiced_segment('а', dur, f0, rng)
        gate = 0.55 + 0.45 * np.sin(2 * math.pi * 24 * t)
        return base * gate
    if sym == 'й':
        return voiced_segment('и', dur, f0, rng, soft=True) * 0.8
    if sym == 'х':
        return bandpass(noise(n, rng), 700, 4200) * 0.9
    if sym in 'с':
        return bandpass(noise(n, rng), 3800, 9000) * 0.8
    if sym in 'шщ':
        return bandpass(noise(n, rng), 1600, 4800) * 1.0
    if sym == 'ч':
        return bandpass(noise(n, rng), 1700, 5200) * 1.0
    if sym == 'ц':
        return bandpass(noise(n, rng), 3200, 8000) * 0.9
    # stops б д г к п т : burst + short voicing for voiced
    burst = noise(n, rng) * np.exp(-np.arange(n) / (0.012 * SR))
    out = bandpass(burst, 400, 4500) * 1.4
    if sym in 'бдг':
        out += np.sin(2 * math.pi * f0 * t) * exp_decay(n, 0.5) * 0.5
        out[n // 3:] += voiced_segment('э', (n - n // 3) / SR, f0, rng) * 0.25 * env_adsr(n - n // 3, 0.4, 0.3)
    return out

VDUR = {'а': 0.16, 'о': 0.15, 'у': 0.15, 'э': 0.13, 'ы': 0.14, 'и': 0.13, 'е': 0.13, 'ё': 0.13}
def speak(text, f0=98, seed=5, rate=1.0, emphasis=1.0):
    """text: lowercase russian letters + spaces + punctuation. ' marks softness (ignored mostly)."""
    rng = np.random.default_rng(seed)
    parts = []
    pitch = f0
    for ch in text:
        if ch == ' ':
            parts.append(np.zeros(int(0.07 * SR)))
            pitch = f0 * 0.99
            continue
        if ch == "'":
            continue
        if ch == '.':
            parts.append(np.zeros(int(0.28 * SR))); pitch = f0 * 0.94; continue
        if ch == ',':
            parts.append(np.zeros(int(0.16 * SR))); continue
        if ch == '!':
            pitch = f0 * 1.12; parts.append(np.zeros(int(0.05 * SR))); continue
        if ch == 'я':
            parts.append(voiced_segment('й', 0.07, pitch, rng))
            parts.append(voiced_segment('а', VDUR['а'] * rate, pitch, rng)); continue
        if ch == 'ю':
            parts.append(voiced_segment('й', 0.07, pitch, rng))
            parts.append(voiced_segment('у', VDUR['у'] * rate, pitch, rng)); continue
        soft = False
        if ch in FORMANTS:
            dur = VDUR[ch] * rate * (1.35 if ch in 'ао' else 1.0)
            seg = voiced_segment(ch, dur, pitch, rng)
        elif ch in 'бвгджзклмнпрстфхцчшщй':
            base_dur = {'ш': 0.16, 'щ': 0.17, 'с': 0.13, 'ч': 0.12, 'р': 0.11, 'з': 0.10, 'ж': 0.10,
                        'х': 0.09, 'л': 0.08, 'м': 0.09, 'н': 0.09, 'й': 0.07}.get(ch, 0.055)
            seg = voiced_segment(ch, base_dur * rate, pitch, rng)
        else:
            continue
        e = env_adsr(len(seg), 0.18, 0.25, 0.85, 0.2)
        parts.append(seg * e * emphasis)
        pitch *= 0.985
    if not parts:
        return np.zeros(int(0.2 * SR))
    y = np.concatenate(parts)
    # simple room reverb: few smeared echoes
    rev = y.copy()
    for d_ms, g in ((55, 0.22), (97, 0.15), (149, 0.10), (211, 0.06)):
        d = int(d_ms * SR / 1000)
        rev[d:] += y[:-d] * g
    rev = lowpass(rev, 5200)
    return rev / (np.max(np.abs(rev)) + 1e-9) * 0.85

# ------------------------------------------------------------- breathing ---
def breath_loop(seed=11, seconds=8.0):
    rng = np.random.default_rng(seed)
    n = int(seconds * SR)
    y = np.zeros(n)
    cycle = 4.0  # inhale 1.3 - pause 0.4 - exhale 1.8 - pause 0.5
    pos = 0.0
    while pos < seconds:
        cyc = np.zeros(int(cycle * SR))
        ni = int(1.3 * SR); ne = int(1.8 * SR)
        inh = bandpass(noise(ni, rng), 500, 1600) * (np.sin(np.pi * np.arange(ni) / ni) ** 1.2) * 0.8
        exh = bandpass(noise(ne, rng), 280, 950) * (np.sin(np.pi * np.arange(ne) / ne) ** 1.4) * 0.65
        exh += np.sin(2 * np.pi * 180 * np.arange(ne) / SR) * (np.sin(np.pi * np.arange(ne) / ne) ** 2) * 0.05
        cyc[int(0.1 * SR):int(0.1 * SR) + ni] += inh
        start_e = int(1.8 * SR)
        cyc[start_e:start_e + ne] += exh
        seg = cyc
        end = min(n, int(pos * SR) + len(seg))
        y[int(pos * SR):end] += seg[:end - int(pos * SR)]
        pos += cycle
    # fix loop point
    fade = int(0.4 * SR)
    w = np.linspace(0, 1, fade)
    y[:fade] = y[:fade] * w + y[-fade:] * (1 - w)
    y = y[:-fade]
    return y / (np.max(np.abs(y)) + 1e-9) * 0.8

def gasp(seed, tired=False):
    rng = np.random.default_rng(seed)
    dur = 0.55 if tired else 0.4
    n = int(dur * SR)
    x = bandpass(noise(n, rng), 600, 2200) * (np.sin(np.pi * np.arange(n) / n) ** 0.8)
    x += np.sin(2 * np.pi * 320 * np.arange(n) / SR) * (np.sin(np.pi * np.arange(n) / n) ** 2) * 0.08
    return x / (np.max(np.abs(x)) + 1e-9) * (0.9 if tired else 0.6)

def grunt(seed, kind="uh"):
    rng = np.random.default_rng(seed)
    v = 'о' if kind == "uh" else 'а'
    dur = 0.22
    n = int(dur * SR)
    seg = voiced_segment(v, dur, 88 + rng.integers(0, 25), rng)
    seg *= env_adsr(n, 0.15, 0.3, 0.7, 0.3)
    th = sine_sweep(n, 95, 55) * exp_decay(n, 0.4) * 0.5
    y = seg * 0.7 + th + bandpass(noise(n, rng), 300, 1200) * exp_decay(n, 0.4) * 0.3
    return y / (np.max(np.abs(y)) + 1e-9) * 0.8

# ---------------------------------------------------------------- crowd ----
def crowd_loop(seconds, seed):
    rng = np.random.default_rng(seed)
    n = int(seconds * SR)
    base_l = lowpass(noise(n, rng), 900) * 0.5
    base_r = lowpass(noise(n, rng), 900) * 0.5
    murmur_l = bandpass(noise(n, rng), 400, 2400)
    murmur_r = bandpass(noise(n, rng), 400, 2400)
    # random chatter amplitude wobble
    for_arr = [murmur_l, murmur_r]
    out = []
    for ch_i, m in enumerate(for_arr):
        wob = np.ones(n)
        pos = 0
        while pos < n:
            seglen = int(rng.uniform(0.4, 1.6) * SR)
            g = rng.uniform(0.35, 1.0)
            seglen = min(seglen, n - pos)
            wob[pos:pos + seglen] *= np.linspace(1, g, seglen)
            pos += seglen
        # cheer swells
        swell = np.zeros(n)
        for _ in range(int(seconds / 5)):
            c = int(rng.uniform(0.05, 0.95) * n)
            ln = int(rng.uniform(1.2, 2.6) * SR)
            if c + ln < n:
                swell[c:c + ln] += np.sin(np.pi * np.arange(ln) / ln) ** 2 * rng.uniform(0.5, 1.1)
        cheer = bandpass(noise(n, rng), 700, 3400) * np.clip(swell, 0, 1.4) * 0.9
        base = base_l if ch_i == 0 else base_r
        y = base + m * wob * 0.35 + cheer
        out.append(y)
    L = make_loop(out[0], 2.5); R = make_loop(out[1], 2.5)
    mlen = min(len(L), len(R))
    L, R = L[:mlen], R[:mlen]
    peak = max(np.max(np.abs(L)), np.max(np.abs(R)), 1e-9)
    return L / peak * 0.75, R / peak * 0.75

def crowd_gasp(seed=3):
    rng = np.random.default_rng(seed)
    dur = 1.8; n = int(dur * SR)
    x = bandpass(noise(n, rng), 700, 3000) * (np.sin(np.pi * np.arange(n) / n) ** 1.5) * 1.2
    x += bandpass(noise(n, rng), 300, 900) * (np.sin(np.pi * np.arange(n) / n) ** 2) * 0.5
    return x / (np.max(np.abs(x)) + 1e-9) * 0.85

def crowd_cheer(seed=4):
    rng = np.random.default_rng(seed)
    dur = 3.2; n = int(dur * SR)
    t = np.arange(n) / SR
    a = (np.sin(np.pi * np.clip(t / dur, 0, 1)) ** 1.4)
    x = bandpass(noise(n, rng), 600, 3600) * a * 1.1 + lowpass(noise(n, rng), 700) * a * 0.5
    # scattered whistles
    for _ in range(7):
        c = int(rng.uniform(0.1, 0.85) * n); ln = int(0.18 * SR)
        f = rng.uniform(1800, 2800)
        x[c:c + ln] += np.sin(2 * np.pi * f * np.arange(ln) / SR) * np.sin(np.pi * np.arange(ln) / ln) * 0.25
    return x / (np.max(np.abs(x)) + 1e-9) * 0.85

# ---------------------------------------------------------------- music ----
def music_loop(seconds=32.0, bpm=92, dark=False, seed=9):
    rng = np.random.default_rng(seed)
    n = int(seconds * SR)
    L = np.zeros(n); R = np.zeros(n)
    beat = 60.0 / bpm
    bar = beat * 4
    # chord roots (Hz): Am F C G  (dark: Am Am F E)
    roots = [55.0, 43.65, 65.41, 49.0] if not dark else [55.0, 55.0, 43.65, 41.2]
    def add(dst, sig, at):
        s = int(at * SR)
        e = min(len(dst), s + len(sig))
        if s < len(dst): dst[s:e] += sig[:e - s]
    nbars = int(seconds / bar)
    for b in range(nbars):
        t0 = b * bar
        root = roots[b % 4]
        # kick on 1 and 3 (+ syncopation)
        for kb in (0, 2, 3.5):
            if dark and kb == 3.5: continue
            k = sine_sweep(int(0.28 * SR), 130, 44) * exp_decay(int(0.28 * SR), 0.35) * 0.9
            add(L, k, t0 + kb * beat); add(R, k, t0 + kb * beat)
        # snare on 2 and 4
        for sb in (1, 3):
            sn = bandpass(noise(int(0.16 * SR), rng), 1400, 5200) * exp_decay(int(0.16 * SR), 0.3) * 0.5
            sn += sine_sweep(int(0.16 * SR), 190, 150) * exp_decay(int(0.16 * SR), 0.3) * 0.35
            add(L, sn, t0 + sb * beat); add(R, sn * 0.92, t0 + sb * beat)
        # hats 8ths
        for h8 in range(8):
            decay_s = 0.05 if h8 % 2 else 0.09
            hn = int(decay_s * 2.2 * SR)
            hat = bandpass(noise(hn, rng), 6500, 13000) * exp_decay(hn, 0.5) * (0.16 if h8 % 2 else 0.24)
            add(R if h8 % 2 else L, hat, t0 + h8 * beat / 2)
        # bassline: root pattern
        pat = [0, 0, 12, 0, 0, 10, 12, 7]
        for i, st in enumerate(pat):
            f = root * 2 * (2 ** (st / 12))
            bl = int(beat * 0.48 * SR)
            saw = np.zeros(bl)
            ph = 2 * math.pi * f * np.arange(bl) / SR
            for kk in range(1, 9):
                saw += np.sin(ph * kk) / kk
            saw = lowpass(saw, 700) * np.sin(np.pi * np.arange(bl) / bl) ** 0.7 * 0.5
            add(L, saw, t0 + i * beat / 2); add(R, saw, t0 + i * beat / 2)
        # pluck arp chord tones (minor triad + 7th)
        chord = [root * 4, root * 4 * 2 ** (3 / 12), root * 4 * 2 ** (7 / 12), root * 4 * 2 ** (10 / 12)]
        arp_idx = [0, 1, 2, 3, 2, 1]
        for i, ci in enumerate(arp_idx):
            if dark and i > 2: continue
            f = chord[ci]
            ln = int(0.34 * SR)
            pl = (np.sin(2 * np.pi * f * np.arange(ln) / SR) + 0.4 * np.sin(2 * np.pi * f * 2 * np.arange(ln) / SR) + 0.15 * np.sin(2 * np.pi * f * 3 * np.arange(ln) / SR)) * exp_decay(ln, 0.3) * 0.16
            add(L if i % 2 else R, pl, t0 + i * beat * (2 / 3) + 0.02)
    # vinyl crackle faint
    crackle = noise(n, rng) * 0.006
    crackle = bandpass(crackle, 2000, 9000)
    L += crackle; R += crackle[::-1].copy()
    L = make_loop(L, 1.0); R = make_loop(R, 1.0)
    mlen = min(len(L), len(R)); L, R = L[:mlen], R[:mlen]
    peak = max(np.max(np.abs(L)), np.max(np.abs(R)), 1e-9)
    return L / peak * 0.8, R / peak * 0.8

def hospital():
    rng = np.random.default_rng(21)
    dur = 14.0; n = int(dur * SR)
    y = lowpass(noise(n, rng), 500) * 0.05 + bandpass(noise(n, rng), 2000, 6000) * 0.004
    # monitor beeps each ~0.95s
    for i in range(int(dur / 0.95)):
        c = int(i * 0.95 * SR); ln = int(0.12 * SR)
        beep = np.sin(2 * np.pi * 990 * np.arange(ln) / SR) * np.sin(np.pi * np.arange(ln) / ln) ** 1.5 * 0.20
        y[c:c + ln] += beep
    # soft AC hum
    y += np.sin(2 * np.pi * 100 * np.arange(n) / SR) * 0.008
    return make_loop(y, 1.0)

def ui_click():
    n = int(0.07 * SR)
    y = sine_sweep(n, 900, 420) * exp_decay(n, 0.35) * 0.6
    y += bandpass(noise(n, np.random.default_rng(3)), 2000, 6000) * exp_decay(n, 0.3) * 0.3
    return y / (np.max(np.abs(y)) + 1e-9) * 0.7

def main():
    for i, sd in enumerate((101, 202, 303)):
        save_wav(f"hit_body_{i+1}.wav", punch("body", sd))
        save_wav(f"hit_head_{i+1}.wav", punch("head", sd + 7))
        save_wav(f"hit_power_{i+1}.wav", punch("power", sd + 13))
    for i, sd in enumerate((55, 66, 77)):
        save_wav(f"swing_{i+1}.wav", swing(sd, 0.6 + i * 0.3))
    save_wav("block_1.wav", punch("block", 404))
    save_wav("block_2.wav", punch("block", 505))
    save_wav("knockdown.wav", punch("down", 606))
    save_wav("bell.wav", bell(3, 0.55))
    save_wav("bell_final.wav", bell(5, 0.32))
    save_wav("ui_click.wav", ui_click())
    # counts: раз два три четыре пять шесть семь восемь девять десять
    counts = ["раз!", "два!", "три!", "четыре!", "пять!", "шесть!", "семь!", "восемь!", "девять!", "десять!"]
    for i, c in enumerate(counts):
        save_wav(f"count_{i+1}.wav", speak(c, f0=104, seed=30 + i, rate=0.92, emphasis=1.15))
    # story dialogue (formant voices, subtitles carry the text)
    save_wav("line_seriy.wav", speak("брат, прости меня за это. я знаю, это спорт, так нельзя было.", f0=92, seed=71, rate=1.05))
    save_wav("line_shram.wav", speak("мы еще не закончили.", f0=86, seed=72, rate=1.1))
    # breathing + gasps + grunts
    bl = breath_loop(11, 8.0)
    save_wav("breath_loop.wav", bl, np.roll(bl, 733))
    for i in range(3):
        save_wav(f"gasp_{i+1}.wav", gasp(800 + i, tired=(i == 2)))
        save_wav(f"grunt_{i+1}.wav", grunt(900 + i, "uh" if i < 2 else "ah"))
    # crowd
    L, R = crowd_loop(58.0, 1234); save_wav("crowd_loop_1.wav", L, R)
    L, R = crowd_loop(46.0, 987); save_wav("crowd_loop_2.wav", L, R)
    save_wav("crowd_gasp.wav", crowd_gasp())
    save_wav("crowd_cheer.wav", crowd_cheer())
    # music
    L, R = music_loop(32.0, 92, dark=False, seed=9); save_wav("music_menu.wav", L, R)
    L, R = music_loop(30.0, 74, dark=True, seed=13); save_wav("music_tension.wav", L, R)
    # hospital ambience loop
    hosp = hospital()
    save_wav("hospital_loop.wav", hosp, np.roll(hosp, 511))

if __name__ == "__main__":
    main()
