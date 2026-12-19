import math
import os
import struct
import wave

WEAPONS_DIR = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "Assets", "_Project", "Audio", "Weapons")


def read_wav_mono(path):
    with wave.open(path, "rb") as w:
        nch = w.getnchannels()
        sw = w.getsampwidth()
        sr = w.getframerate()
        nframes = w.getnframes()
        raw = w.readframes(nframes)

    if sw != 2:
        raise ValueError(f"Unsupported sample width {sw} in {path}")

    total = nframes * nch
    ints = struct.unpack(f"<{total}h", raw)
    if nch == 1:
        samples = [v / 32768.0 for v in ints]
    else:
        samples = [sum(ints[i * nch : (i + 1) * nch]) / (32768.0 * nch) for i in range(nframes)]
    return sr, samples


def write_wav_mono(path, sr, samples):
    peak = max((abs(s) for s in samples), default=1.0)
    scale = 0.94 / peak if peak > 1e-6 else 1.0
    out_ints = [max(-32767, min(32767, int(s * scale * 32767.0))) for s in samples]
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(sr)
        w.writeframes(struct.pack(f"<{len(out_ints)}h", *out_ints))


def resample_linear(samples, speed):
    out_len = max(1, int(len(samples) / speed))
    out = []
    n = len(samples)
    for i in range(out_len):
        pos = i * speed
        idx = int(pos)
        frac = pos - idx
        s0 = samples[idx] if idx < n else 0.0
        s1 = samples[idx + 1] if idx + 1 < n else s0
        out.append(s0 + (s1 - s0) * frac)
    return out


def soft_clip(x, drive=1.4):
    return math.tanh(x * drive) / math.tanh(drive)


def one_pole_lp(samples, alpha):
    out = []
    y = 0.0
    for s in samples:
        y += alpha * (s - y)
        out.append(y)
    return out


def main():
    pistol_sr, pistol = read_wav_mono(os.path.join(WEAPONS_DIR, "SFX_Pistol_Fire.wav"))
    heavy_sr, heavy = read_wav_mono(os.path.join(WEAPONS_DIR, "SFX_Pistol_Fire_Heavy.wav"))
    shotgun_sr, shotgun = read_wav_mono(os.path.join(WEAPONS_DIR, "SFX_Shotgun_Fire.wav"))

    # 1. UZI 9mm: crisp, tight rapid-fire SMG bark (pitched up 1.16x, snappy shortened tail + metallic bolt snap)
    uzi_base = resample_linear(pistol, 1.16)
    uzi_len = min(len(uzi_base), int(pistol_sr * 0.21))
    uzi = []
    for i in range(uzi_len):
        t = i / pistol_sr
        tail_env = math.exp(-max(0.0, t - 0.035) * 18.0)
        # Sharp metallic open-bolt snap at 0..22ms
        bolt_snap = math.sin(2.0 * math.pi * 2450.0 * t) * math.exp(-t * 140.0) * 0.20
        bolt_snap += math.sin(2.0 * math.pi * 1120.0 * t) * math.exp(-t * 95.0) * 0.14
        val = uzi_base[i] * tail_env * 1.15 + bolt_snap
        uzi.append(soft_clip(val, 1.55))

    uzi_path = os.path.join(WEAPONS_DIR, "SFX_Uzi_Fire.wav")
    write_wav_mono(uzi_path, pistol_sr, uzi)
    print(f"Wrote {uzi_path} ({len(uzi)} samples @ {pistol_sr}Hz)")

    # 2. AK-47 7.62x39mm: heavy, throaty rifle crack + deep chest thump + iconic steel bolt carrier clack
    ak_main = resample_linear(heavy, 0.76)
    sg_low = one_pole_lp(resample_linear(shotgun, 0.88 if shotgun_sr == heavy_sr else 0.88 * (shotgun_sr / heavy_sr)), 0.18)
    ak_len = max(len(ak_main), int(heavy_sr * 0.38))
    ak_len = min(ak_len, int(heavy_sr * 0.44))
    ak = []
    for i in range(ak_len):
        t = i / heavy_sr
        main_s = ak_main[i] if i < len(ak_main) else 0.0
        thump_s = sg_low[i] if i < len(sg_low) else 0.0
        # Sub-bass punch + crisp AK mechanical carrier clack around 55ms
        sub = math.sin(2.0 * math.pi * (115.0 * math.exp(-t * 14.0) + 48.0) * t) * math.exp(-t * 26.0) * 0.36
        clack_t = t - 0.052
        clack = 0.0
        if 0.0 <= clack_t < 0.06:
            clack = (math.sin(2.0 * math.pi * 1680.0 * clack_t) * 0.14 + math.sin(2.0 * math.pi * 890.0 * clack_t) * 0.18) * math.exp(-clack_t * 90.0)
        fade = 1.0 if i < ak_len - int(heavy_sr * 0.04) else max(0.0, (ak_len - i) / (heavy_sr * 0.04))
        val = (main_s * 1.15 + thump_s * 0.62 + sub + clack) * fade
        ak.append(soft_clip(val, 1.95))

    ak_path = os.path.join(WEAPONS_DIR, "SFX_AK47_Fire.wav")
    write_wav_mono(ak_path, heavy_sr, ak)
    print(f"Wrote {ak_path} ({len(ak)} samples @ {heavy_sr}Hz)")


if __name__ == "__main__":
    main()
