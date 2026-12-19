"""
Downloads real MIT-licensed field-recorded nature ambience loops from remvze/moodist
for our 3 full-3D Duck Hunt environments, and synthesizes a subtle warm Menu Music pad
plus crisp tactile AAA UI click / confirm / back sounds into Assets/_Project/Audio/Ambient/.
"""
import math
import struct
import urllib.request
import wave
from pathlib import Path

OUT_DIR = Path(__file__).resolve().parent.parent / "Assets" / "_Project" / "Audio" / "Ambient"
HEADERS = {"User-Agent": "ARFPS-Unity6/1.0"}

MOODIST_BASE = "https://raw.githubusercontent.com/remvze/moodist/main/"
NATURE_FILES = {
    "AMB_Forest.mp3": "public/sounds/animals/birds.mp3",
    "AMB_Fields.mp3": "public/sounds/animals/crickets.mp3",
    "AMB_Lake.mp3": "public/sounds/nature/river.mp3",
}


def download_nature_loops() -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    for local_name, rel_path in NATURE_FILES.items():
        dest = OUT_DIR / local_name
        if dest.exists() and dest.stat().st_size > 10_000:
            print(f"  [cached] {local_name} ({dest.stat().st_size // 1024} KB)")
            continue
        req = urllib.request.Request(MOODIST_BASE + rel_path, headers=HEADERS)
        with urllib.request.urlopen(req, timeout=30) as r:
            data = r.read()
        dest.write_bytes(data)
        print(f"  [saved]  {local_name} ({len(data) // 1024} KB)")


def write_wav_mono(path: Path, samples: list[float], sr: int = 44100) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    pcm = bytearray()
    for s in samples:
        v = max(-1.0, min(1.0, s))
        pcm += struct.pack("<h", int(v * 32767.0))
    with wave.open(str(path), "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(sr)
        wf.writeframes(pcm)
    print(f"  [synth]  {path.name} ({path.stat().st_size // 1024} KB)")


def build_menu_music_loop() -> None:
    """Warm, modern, seamless 16-second AAA tactical menu ambient pad (Am9 -> Fmaj7 -> Cmaj7 -> G6)."""
    sr = 44100
    dur = 16.0
    n = int(sr * dur)
    chords = [
        [110.00, 164.81, 220.00, 261.63, 329.63, 392.00],  # Am9
        [87.31,  130.81, 174.61, 220.00, 261.63, 329.63],  # Fmaj7
        [130.81, 196.00, 261.63, 329.63, 392.00, 493.88],  # Cmaj7
        [98.00,  146.83, 196.00, 246.94, 293.66, 329.63],  # G6
    ]
    samples = [0.0] * n
    for i in range(n):
        t = i / float(sr)
        bar_f = (t / 4.0) % 4.0
        bar_idx = int(bar_f)
        next_idx = (bar_idx + 1) % 4
        local_t = bar_f - bar_idx
        # Smooth crossfade across chord change
        xfade = max(0.0, (local_t - 0.85) / 0.15) if local_t > 0.85 else 0.0
        xfade = xfade * xfade * (3.0 - 2.0 * xfade)

        s_cur = 0.0
        s_nxt = 0.0
        for k, f in enumerate(chords[bar_idx]):
            w = 0.24 if k == 0 else (0.14 if k < 3 else 0.09)
            detune = 1.0 + 0.0022 * math.sin(2.0 * math.pi * (0.125 * (k + 1)) * t)
            s_cur += w * (math.sin(2.0 * math.pi * f * detune * t) + 0.22 * math.sin(4.0 * math.pi * f * t))
        for k, f in enumerate(chords[next_idx]):
            w = 0.24 if k == 0 else (0.14 if k < 3 else 0.09)
            detune = 1.0 + 0.0022 * math.sin(2.0 * math.pi * (0.125 * (k + 1)) * t)
            s_nxt += w * (math.sin(2.0 * math.pi * f * detune * t) + 0.22 * math.sin(4.0 * math.pi * f * t))

        pad = s_cur * (1.0 - xfade) + s_nxt * xfade
        # Subtle breathing LFO + gentle warm pulse every 1.0s
        breath = 0.72 + 0.28 * math.sin(2.0 * math.pi * 0.125 * t)
        beat_t = t % 1.0
        sub_pulse = math.sin(2.0 * math.pi * 55.0 * t) * math.exp(-beat_t * 6.5) * 0.14
        samples[i] = math.tanh((pad * breath + sub_pulse) * 0.75) * 0.42

    write_wav_mono(OUT_DIR / "AMB_MenuTheme.wav", samples, sr)


def build_ui_sfx() -> None:
    sr = 44100

    # 1. Crisp modern UI tap/click (42ms)
    n_click = int(sr * 0.045)
    click = []
    for i in range(n_click):
        t = i / float(sr)
        s = (math.sin(2.0 * math.pi * 1350.0 * t) * 0.55 +
             math.sin(2.0 * math.pi * 2420.0 * t) * 0.30) * math.exp(-t * 95.0)
        click.append(s * 0.70)
    write_wav_mono(OUT_DIR / "SFX_UI_Click.wav", click, sr)

    # 2. Affirmative UI Confirm chime (140ms)
    n_conf = int(sr * 0.16)
    conf = []
    for i in range(n_conf):
        t = i / float(sr)
        s = math.sin(2.0 * math.pi * 880.0 * t) * math.exp(-t * 28.0) * 0.45
        if t >= 0.04:
            dt = t - 0.04
            s += math.sin(2.0 * math.pi * 1318.5 * dt) * math.exp(-dt * 24.0) * 0.50
        conf.append(s * 0.75)
    write_wav_mono(OUT_DIR / "SFX_UI_Confirm.wav", conf, sr)

    # 3. Soft UI Back click (85ms)
    n_back = int(sr * 0.09)
    back = []
    for i in range(n_back):
        t = i / float(sr)
        f = 720.0 - 260.0 * (t / 0.09)
        s = math.sin(2.0 * math.pi * f * t) * math.exp(-t * 48.0)
        back.append(s * 0.60)
    write_wav_mono(OUT_DIR / "SFX_UI_Back.wav", back, sr)


def main() -> None:
    download_nature_loops()
    build_menu_music_loop()
    build_ui_sfx()
    print("ALL AMBIENT & UI AUDIO READY!")


if __name__ == "__main__":
    main()
