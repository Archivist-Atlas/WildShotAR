"""
Generates crisp, anti-aliased, 9-slice-ready AAA mobile FPS chamfered UI sprites
matching the 'CHOISIR UN MODE' visual direction (beveled navy glass, cyan/gold neon borders,
chamfered card mask, header light-streaks, trophy icon, multiplayer globe+players emblem, and tactical FIRE button).
Pure Python (zlib + struct), zero external dependencies!
"""
import math
import struct
import zlib
from pathlib import Path

OUT_DIR = Path(__file__).resolve().parent.parent / "Assets" / "_Project" / "Art" / "UI"
OUT_DIR.mkdir(parents=True, exist_ok=True)


def save_rgba_png(path: Path, w: int, h: int, rgba: bytearray) -> None:
    def chunk(tag: bytes, data: bytes) -> bytes:
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF)

    rows = b"".join(b"\x00" + bytes(rgba[y * w * 4:(y + 1) * w * 4]) for y in range(h))
    ihdr = struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)
    png = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", ihdr) + chunk(b"IDAT", zlib.compress(rows, 9)) + chunk(b"IEND", b"")
    path.write_bytes(png)


def sdf_chamfered_box(px: float, py: float, hx: float, hy: float, c: float) -> float:
    """Signed distance to an axis-aligned rectangle with 45-degree chamfered corners of size c."""
    ax = abs(px)
    ay = abs(py)
    d_box = max(ax - hx, ay - hy)
    # 45-degree corner plane: (ax + ay - (hx + hy - c)) / sqrt(2)
    d_diag = (ax + ay - (hx + hy - c)) * 0.70710678
    return max(d_box, d_diag)


def clamp01(v: float) -> float:
    return 0.0 if v < 0.0 else (1.0 if v > 1.0 else v)


def smoothstep(e0: float, e1: float, x: float) -> float:
    t = clamp01((x - e0) / (e1 - e0)) if abs(e1 - e0) > 1e-8 else (1.0 if x >= e1 else 0.0)
    return t * t * (3.0 - 2.0 * t)


def make_chamfered_frame(path: Path, w: int, h: int, inset: float, chamfer: float,
                         core_rgb, glow_rgb, border_px: float = 4.0, glow_px: float = 16.0,
                         fill_rgba=None) -> None:
    buf = bytearray(w * h * 4)
    cx, cy = (w - 1) * 0.5, (h - 1) * 0.5
    hx, hy = cx - inset, cy - inset

    for y in range(h):
        for x in range(w):
            d = sdf_chamfered_box(x - cx, y - cy, hx, hy, chamfer)
            r = g = b = a = 0.0

            # Optional interior fill
            if fill_rgba is not None:
                inside = 1.0 - smoothstep(-1.0, 1.0, d)
                if inside > 0.0:
                    # Subtle top-to-bottom vertical sheen
                    vgrad = 1.0 - (y / max(1, h - 1))
                    boost = 1.0 + (vgrad - 0.5) * 0.16
                    r = clamp01(fill_rgba[0] * boost)
                    g = clamp01(fill_rgba[1] * boost)
                    b = clamp01(fill_rgba[2] * boost)
                    a = fill_rgba[3] * inside

            # Outer + inner neon glow around d == 0
            dist_edge = abs(d)
            glow = math.exp(-(dist_edge * dist_edge) / (2.0 * (glow_px * 0.42) ** 2))
            core = 1.0 - smoothstep(border_px * 0.45, border_px * 0.45 + 1.8, dist_edge)

            # Composite glow over fill
            ga = clamp01(glow * 0.78)
            if ga > 0.001:
                out_a = ga + a * (1.0 - ga)
                if out_a > 1e-5:
                    r = (glow_rgb[0] * ga + r * a * (1.0 - ga)) / out_a
                    g = (glow_rgb[1] * ga + g * a * (1.0 - ga)) / out_a
                    b = (glow_rgb[2] * ga + b * a * (1.0 - ga)) / out_a
                    a = out_a

            # Composite bright crisp core rim
            if core > 0.001:
                out_a = core + a * (1.0 - core)
                if out_a > 1e-5:
                    r = (core_rgb[0] * core + r * a * (1.0 - core)) / out_a
                    g = (core_rgb[1] * core + g * a * (1.0 - core)) / out_a
                    b = (core_rgb[2] * core + b * a * (1.0 - core)) / out_a
                    a = out_a

            idx = (y * w + x) * 4
            buf[idx] = int(clamp01(r) * 255)
            buf[idx + 1] = int(clamp01(g) * 255)
            buf[idx + 2] = int(clamp01(b) * 255)
            buf[idx + 3] = int(clamp01(a) * 255)

    save_rgba_png(path, w, h, buf)


def make_chamfered_mask(path: Path, w: int = 256, h: int = 256, inset: float = 16.0, chamfer: float = 22.0) -> None:
    buf = bytearray(w * h * 4)
    cx, cy = (w - 1) * 0.5, (h - 1) * 0.5
    hx, hy = cx - inset, cy - inset
    for y in range(h):
        for x in range(w):
            d = sdf_chamfered_box(x - cx, y - cy, hx, hy, chamfer)
            a = 1.0 - smoothstep(-0.8, 0.8, d)
            idx = (y * w + x) * 4
            buf[idx] = buf[idx + 1] = buf[idx + 2] = 255
            buf[idx + 3] = int(a * 255)
    save_rgba_png(path, w, h, buf)


def make_header_glow_line(path: Path, w: int = 256, h: int = 32) -> None:
    buf = bytearray(w * h * 4)
    cy = (h - 1) * 0.5
    for y in range(h):
        for x in range(w):
            nx = x / (w - 1)
            # Taper smoothly at both ends
            horiz = math.sin(nx * math.pi) ** 1.4
            dy = abs(y - cy)
            core = math.exp(-(dy * dy) / (2.0 * 2.2 * 2.2)) * horiz
            halo = math.exp(-(dy * dy) / (2.0 * 6.5 * 6.5)) * horiz * 0.75
            r = clamp01(0.25 * halo + 0.85 * core)
            g = clamp01(0.85 * halo + 0.98 * core)
            b = clamp01(1.00 * halo + 1.00 * core)
            a = clamp01(max(halo, core))
            idx = (y * w + x) * 4
            buf[idx] = int(r * 255)
            buf[idx + 1] = int(g * 255)
            buf[idx + 2] = int(b * 255)
            buf[idx + 3] = int(a * 255)
    save_rgba_png(path, w, h, buf)


def make_card_bottom_gradient(path: Path, w: int = 32, h: int = 256) -> None:
    buf = bytearray(w * h * 4)
    for y in range(h):
        # y=0 is top, y=h-1 is bottom in PNG
        ny = y / (h - 1)
        a = smoothstep(0.38, 0.96, ny) * 0.86
        for x in range(w):
            idx = (y * w + x) * 4
            buf[idx] = 8
            buf[idx + 1] = 14
            buf[idx + 2] = 28
            buf[idx + 3] = int(a * 255)
    save_rgba_png(path, w, h, buf)


def make_trophy_icon(path: Path, s: int = 128) -> None:
    buf = bytearray(s * s * 4)
    cx = s * 0.5
    for y in range(s):
        for x in range(s):
            nx = (x - cx) / (s * 0.5)
            ny = (y - s * 0.5) / (s * 0.5)  # -1 top, +1 bottom
            inside = False

            # Trophy cup upper bowl (-0.70 .. +0.15)
            if -0.70 <= ny <= 0.15:
                t = (ny + 0.70) / 0.85
                half_w = 0.44 * (1.0 - 0.58 * (t ** 1.7))
                if abs(nx) <= half_w:
                    inside = True
            # Handles (curved rings left/right)
            if -0.56 <= ny <= -0.05:
                for sx in (-1.0, 1.0):
                    hx = sx * 0.44
                    hy = -0.32
                    dist = math.hypot((nx - hx) / 0.22, (ny - hy) / 0.24)
                    if 0.62 <= dist <= 1.02:
                        inside = True
            # Stem
            if 0.12 <= ny <= 0.48 and abs(nx) <= 0.10:
                inside = True
            # Base pedestal
            if 0.45 <= ny <= 0.62 and abs(nx) <= 0.28:
                inside = True
            if 0.58 <= ny <= 0.74 and abs(nx) <= 0.42:
                inside = True

            if inside:
                # Metallic gold shading across X
                shine = 0.78 + 0.26 * math.cos((nx + 0.25) * 3.2)
                r = clamp01(1.0 * shine)
                g = clamp01(0.78 * shine)
                b = clamp01(0.18 * shine)
                idx = (y * s + x) * 4
                buf[idx] = int(r * 255)
                buf[idx + 1] = int(g * 255)
                buf[idx + 2] = int(b * 255)
                buf[idx + 3] = 255
    save_rgba_png(path, s, s, buf)


def make_multi_globe_icon(path: Path, s: int = 192) -> None:
    """Crisp white globe + 3 player silhouettes emblem matching the reference MULTIJOUEUR card."""
    buf = bytearray(s * s * 4)

    def put(x, y, a, dark_outline=False):
        if not (0 <= x < s and 0 <= y < s):
            return
        idx = (y * s + x) * 4
        if dark_outline:
            buf[idx] = 16; buf[idx + 1] = 24; buf[idx + 2] = 42
            buf[idx + 3] = max(buf[idx + 3], int(clamp01(a) * 230))
        else:
            val = int(clamp01(a) * 255)
            if val > 20:
                buf[idx] = 248; buf[idx + 1] = 252; buf[idx + 2] = 255
                buf[idx + 3] = max(buf[idx + 3], val)

    cx, gy, gr = s * 0.5, s * 0.40, s * 0.30
    # 1. Wireframe globe (outer ring + equator + meridians)
    for y in range(s):
        for x in range(s):
            dx, dy = x - cx, y - gy
            r = math.hypot(dx, dy)
            if r <= gr + 5.0:
                # Outer circle
                if abs(r - gr) <= 3.2:
                    put(x, y, 1.0)
                elif r < gr:
                    # Equator & latitude lines
                    if abs(dy) <= 2.4 or abs(abs(dy) - gr * 0.48) <= 2.0:
                        put(x, y, 0.95)
                    # Center meridian + elliptical meridian
                    if abs(dx) <= 2.4:
                        put(x, y, 0.95)
                    el_r = math.hypot(dx / 0.52, dy)
                    if abs(el_r - gr) <= 2.4:
                        put(x, y, 0.95)

    # 2. Three clean foreground player busts (left, right, center-front)
    busts = [
        (s * 0.28, s * 0.62, s * 0.085, s * 0.145, s * 0.16),
        (s * 0.72, s * 0.62, s * 0.085, s * 0.145, s * 0.16),
        (s * 0.50, s * 0.57, s * 0.100, s * 0.175, s * 0.20),
    ]
    for bx, by, head_r, sh_w, sh_h in busts:
        # Dark separation outline first
        for y in range(s):
            for x in range(s):
                d_head = math.hypot(x - bx, y - by) - (head_r + 3.5)
                sy = by + head_r + sh_h * 0.65
                d_body = math.hypot((x - bx) / (sh_w + 3.5), (y - sy) / (sh_h + 3.5)) - 1.0
                if (d_head <= 0) or (d_body <= 0 and y <= by + head_r + sh_h * 0.95):
                    put(x, y, 1.0, dark_outline=True)
        # Solid white player silhouette
        for y in range(s):
            for x in range(s):
                d_head = math.hypot(x - bx, y - by) - head_r
                sy = by + head_r + sh_h * 0.65
                d_body = math.hypot((x - bx) / sh_w, (y - sy) / sh_h) - 1.0
                if (d_head <= 0) or (d_body <= 0 and y <= by + head_r + sh_h * 0.90):
                    put(x, y, 1.0, dark_outline=False)

    save_rgba_png(path, s, s, buf)


def make_fire_circle_button(path: Path, s: int = 256) -> None:
    buf = bytearray(s * s * 4)
    c = (s - 1) * 0.5
    for y in range(s):
        for x in range(s):
            d = math.hypot(x - c, y - c)
            r = g = b = a = 0.0
            # Outer soft red-orange tactical glow
            glow = math.exp(-((d - 102.0) ** 2) / (2.0 * 14.0 ** 2))
            if glow > 0.01:
                r, g, b, a = 1.0, 0.30, 0.14, glow * 0.85
            # Inner crimson core disc
            inner = 1.0 - smoothstep(92.0, 95.0, d)
            if inner > 0.0:
                ny = (y / (s - 1))
                r = 0.92 - ny * 0.25
                g = 0.18 - ny * 0.06
                b = 0.14 - ny * 0.04
                a = max(a, inner * 0.92)
            # Crisp glowing white/orange tactical ring at r=98
            ring = 1.0 - smoothstep(2.5, 4.5, abs(d - 98.0))
            if ring > 0.0:
                r = r * (1 - ring) + 1.0 * ring
                g = g * (1 - ring) + 0.72 * ring
                b = b * (1 - ring) + 0.45 * ring
                a = max(a, ring)

            idx = (y * s + x) * 4
            buf[idx] = int(clamp01(r) * 255)
            buf[idx + 1] = int(clamp01(g) * 255)
            buf[idx + 2] = int(clamp01(b) * 255)
            buf[idx + 3] = int(clamp01(a) * 255)
    save_rgba_png(path, s, s, buf)


def main() -> None:
    # Dark navy chamfered glass panel with thin crisp cyan-steel rim
    make_chamfered_frame(
        OUT_DIR / "UI_ChamferedPanel.png", 256, 256, inset=12, chamfer=20,
        core_rgb=(0.35, 0.78, 0.98), glow_rgb=(0.12, 0.62, 0.92),
        border_px=3.0, glow_px=8.0, fill_rgba=(0.055, 0.085, 0.165, 0.88)
    )
    # Selected SOLO card neon cyan glow frame (transparent center)
    make_chamfered_frame(
        OUT_DIR / "UI_ChamferedFrame_Cyan.png", 256, 256, inset=22, chamfer=24,
        core_rgb=(0.75, 0.98, 1.0), glow_rgb=(0.08, 0.78, 1.0),
        border_px=5.5, glow_px=20.0, fill_rgba=None
    )
    # Selected MULTIJOUEUR card neon gold/amber glow frame (transparent center)
    make_chamfered_frame(
        OUT_DIR / "UI_ChamferedFrame_Gold.png", 256, 256, inset=22, chamfer=24,
        core_rgb=(1.0, 0.92, 0.65), glow_rgb=(1.0, 0.58, 0.05),
        border_px=5.5, glow_px=20.0, fill_rgba=None
    )
    # Unselected card cool violet-slate border
    make_chamfered_frame(
        OUT_DIR / "UI_ChamferedFrame_Neutral.png", 256, 256, inset=22, chamfer=24,
        core_rgb=(0.56, 0.64, 0.82), glow_rgb=(0.34, 0.36, 0.68),
        border_px=3.5, glow_px=10.0, fill_rgba=None
    )
    # White chamfered button base (tintable via Unity Image.color)
    make_chamfered_frame(
        OUT_DIR / "UI_ChamferedButton.png", 256, 128, inset=8, chamfer=16,
        core_rgb=(1.0, 1.0, 1.0), glow_rgb=(0.85, 0.94, 1.0),
        border_px=3.0, glow_px=6.0, fill_rgba=(0.94, 0.96, 1.0, 0.96)
    )
    # Solid white mask for chamfered card artwork clipping
    make_chamfered_mask(OUT_DIR / "UI_ChamferedMask.png", 256, 256, inset=22, chamfer=24)
    # Header cyan light-streaks
    make_header_glow_line(OUT_DIR / "UI_HeaderGlowLine.png")
    # Dark bottom vignette inside mode cards
    make_card_bottom_gradient(OUT_DIR / "UI_CardBottomGradient.png")
    # Golden trophy icon
    make_trophy_icon(OUT_DIR / "UI_TrophyIcon.png")
    # Multiplayer globe + 3 players emblem
    make_multi_globe_icon(OUT_DIR / "UI_MultiGlobeIcon.png")
    # Circular tactical FIRE button
    make_fire_circle_button(OUT_DIR / "UI_FireCircleBtn.png")
    print("Generated all 11 AAA chamfered UI sprites in", OUT_DIR)


if __name__ == "__main__":
    main()
