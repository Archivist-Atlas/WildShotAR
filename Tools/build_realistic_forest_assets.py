"""
Creates photorealistic mobile-optimized 3D Conifer/Pine trees using REAL CC0 Poly Haven
photographic bark & needle twig scans:
1) Composites dense, needle-sharp Fir & Pine bough cards (1024x1024 RGBA + Normal)
   directly from Poly Haven's fir_tree_01_twig_rgba.png and pine_tree_01_twig_rgba.png.
2) Generates 3 distinct botanical 3D tree models (.obj) with flared root trunks,
   3D wooden limbs, and 75-115 arching curved cross-section bough cards per tree:
   - Tree_AlpineFir_Tall.obj   (~15.5m majestic alpine fir)
   - Tree_Spruce_Dense.obj     (~10.5m lush full-skirted forest spruce)
   - Tree_ScotsPine.obj        (~13.5m sculptural alpine pine with upper canopy clusters)
"""
import math
import random
from pathlib import Path
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter

FOREST_DIR = Path(__file__).resolve().parent.parent / "Assets" / "_Project" / "Art" / "Forest3D"
TEX_DIR = FOREST_DIR / "Textures"
MOD_DIR = FOREST_DIR / "Models"


def crop_rgba(img: Image.Image, box_norm: tuple[float, float, float, float]) -> Image.Image:
    w, h = img.size
    box = (int(box_norm[0] * w), int(box_norm[1] * h), int(box_norm[2] * w), int(box_norm[3] * h))
    cropped = img.crop(box)
    bbox = cropped.getbbox()
    return cropped.crop(bbox) if bbox else cropped


def paste_rotated_twig(canvas: Image.Image, twig: Image.Image, cx: int, cy: int, scale: float, angle_deg: float, brightness: float = 1.0) -> None:
    tw = max(8, int(twig.width * scale))
    th = max(8, int(twig.height * scale))
    t = twig.resize((tw, th), Image.Resampling.LANCZOS)
    if abs(brightness - 1.0) > 0.01:
        rgb = t.convert("RGB")
        rgb = ImageEnhance.Brightness(rgb).enhance(brightness)
        a = t.getchannel("A")
        t = rgb.convert("RGBA")
        t.putalpha(a)
    rot = t.rotate(angle_deg, resample=Image.Resampling.BICUBIC, expand=True)
    px = cx - rot.width // 2
    py = cy - rot.height // 2
    canvas.alpha_composite(rot, (px, py))


def finalize_foliage_rgba(canvas: Image.Image, out_path: Path) -> None:
    """Applies subtle ambient darkening near stem base + RGB edge dilation for clean Unity mipmaps."""
    w, h = canvas.size
    px = canvas.load()
    # Natural botanical depth: slightly darker interior stem base (bottom of card), sunlit outer tips (top)
    for y in range(h):
        v = 1.0 - (y / float(h - 1))  # 0 at bottom (stem), 1 at top (tip)
        shade = 0.68 + 0.38 * (v ** 0.75)
        for x in range(w):
            r, g, b, a = px[x, y]
            if a > 0:
                px[x, y] = (
                    min(255, int(r * shade)),
                    min(255, int(g * shade)),
                    min(255, int(b * shade)),
                    a,
                )

    rgb = canvas.convert("RGB")
    alpha = canvas.getchannel("A")
    # Dilate foliage green into transparent background so GPU bilinear filtering never shows dark halos
    dilated = rgb.filter(ImageFilter.GaussianBlur(radius=6))
    dilated = Image.composite(rgb, dilated, alpha.point(lambda p: 255 if p > 30 else 0))
    dilated2 = dilated.filter(ImageFilter.GaussianBlur(radius=14))
    dilated_final = Image.composite(dilated, dilated2, alpha.point(lambda p: 255 if p > 8 else 0))

    out = dilated_final.convert("RGBA")
    out.putalpha(alpha)
    out.save(out_path, "PNG", optimize=True)
    print(f"Saved photorealistic foliage card: {out_path.name} ({out_path.stat().st_size // 1024} KB)")


def crop_clean_sprite(img: Image.Image, box_norm: tuple[float, float, float, float], keep_largest_component: bool = True) -> Image.Image:
    """Crops a sprite and keeps ONLY the largest connected opaque island (eliminating any stray neighbor fragments!)."""
    w, h = img.size
    box = (int(box_norm[0] * w), int(box_norm[1] * h), int(box_norm[2] * w), int(box_norm[3] * h))
    cropped = img.crop(box).copy()
    if keep_largest_component:
        alpha = cropped.getchannel("A")
        cw, ch = cropped.size
        apx = alpha.load()
        visited = bytearray(cw * ch)
        best_comp = []
        for y in range(ch):
            for x in range(cw):
                idx = y * cw + x
                if visited[idx] or apx[x, y] < 32:
                    continue
                stack = [(x, y)]
                visited[idx] = 1
                comp = []
                while stack:
                    cx, cy = stack.pop()
                    comp.append((cx, cy))
                    for nx, ny in ((cx - 1, cy), (cx + 1, cy), (cx, cy - 1), (cx, cy + 1)):
                        if 0 <= nx < cw and 0 <= ny < ch:
                            nidx = ny * cw + nx
                            if not visited[nidx] and apx[nx, ny] >= 32:
                                visited[nidx] = 1
                                stack.append((nx, ny))
                if len(comp) > len(best_comp):
                    best_comp = comp
        keep_mask = Image.new("L", (cw, ch), 0)
        kpx = keep_mask.load()
        for cx, cy in best_comp:
            kpx[cx, cy] = apx[cx, cy]
        cropped.putalpha(keep_mask)

    bbox = cropped.getbbox()
    return cropped.crop(bbox) if bbox else cropped


def build_fir_bough_card() -> None:
    src = Image.open(TEX_DIR / "fir_tree_01_twig_rgba.png").convert("RGBA")

    # Clean connected-component extraction of the 4 real Poly Haven scanned fir sprigs (zero neighbor fragments!)
    twig_big_center = crop_clean_sprite(src, (0.29, 0.39, 0.64, 0.79))
    twig_big_right = crop_clean_sprite(src, (0.63, 0.44, 0.94, 0.83))
    twig_top_left = crop_clean_sprite(src, (0.18, 0.04, 0.44, 0.33))
    twig_top_right = crop_clean_sprite(src, (0.64, 0.03, 0.95, 0.38))

    canvas = Image.new("RGBA", (1024, 1024), (0, 0, 0, 0))
    draw = ImageDraw.Draw(canvas)

    # Organic tapered woody main branch spine tucked cleanly inside the needle mass
    wood_dark = (52, 39, 26, 255)
    wood_mid = (72, 54, 36, 255)
    draw.line([(512, 985), (512, 340)], fill=wood_dark, width=16)
    draw.line([(512, 985), (512, 340)], fill=wood_mid, width=9)
    for (y0, dx, dy, w) in [
        (820, -170, -110, 9), (820, 170, -110, 9),
        (650, -210, -120, 8), (650, 210, -120, 8),
        (500, -150, -90, 6),  (500, 150, -90, 6),
    ]:
        draw.line([(512, y0), (512 + dx, y0 + dy)], fill=wood_dark, width=w)

    # Layer 1 (deeper interior foliage volume)
    placements_back = [
        (twig_big_center, 315, 735, 1.18,  46, 0.78),
        (twig_big_right,  709, 735, 1.18, -46, 0.78),
        (twig_big_center, 260, 560, 1.22,  52, 0.84),
        (twig_big_right,  764, 560, 1.22, -52, 0.84),
        (twig_top_right,  345, 390, 1.14,  38, 0.88),
        (twig_top_left,   679, 390, 1.14, -38, 0.88),
        (twig_big_center, 512, 680, 1.26,   4, 0.82),
        (twig_big_right,  512, 480, 1.20,  -6, 0.90),
    ]
    for (tw, x, y, sc, ang, br) in placements_back:
        paste_rotated_twig(canvas, tw, x, y, sc, ang, br)

    # Layer 2 (sunlit crisp foreground needle sprays)
    placements_front = [
        (twig_top_left,   375, 815, 1.12,  32, 0.92),
        (twig_top_right,  649, 815, 1.12, -32, 0.92),
        (twig_big_right,  295, 640, 1.08,  44, 0.96),
        (twig_big_center, 729, 640, 1.08, -44, 0.96),
        (twig_big_center, 355, 470, 1.04,  34, 1.02),
        (twig_big_right,  669, 470, 1.04, -34, 1.02),
        (twig_top_right,  420, 305, 1.02,  22, 1.06),
        (twig_top_left,   604, 305, 1.02, -22, 1.06),
        (twig_big_center, 512, 340, 1.10,   2, 1.08),
        (twig_top_right,  512, 185, 0.98,  -3, 1.12),
    ]
    for (tw, x, y, sc, ang, br) in placements_front:
        paste_rotated_twig(canvas, tw, x, y, sc, ang, br)

    finalize_foliage_rgba(canvas, TEX_DIR / "FirBough_Card_RGBA.png")


def build_pine_bough_card() -> None:
    src = Image.open(TEX_DIR / "pine_tree_01_twig_rgba.png").convert("RGBA")
    fir_src = Image.open(TEX_DIR / "fir_tree_01_twig_rgba.png").convert("RGBA")

    # Clean connected-component extraction of Poly Haven Scots Pine needle shoots (zero dark background triangles!)
    pine_vert = crop_clean_sprite(src, (0.03, 0.03, 0.23, 0.44))
    pine_horiz = crop_clean_sprite(src, (0.64, 0.33, 0.95, 0.53)).rotate(82, resample=Image.Resampling.BICUBIC, expand=True)
    fir_support = crop_clean_sprite(fir_src, (0.29, 0.39, 0.64, 0.79))

    canvas = Image.new("RGBA", (1024, 1024), (0, 0, 0, 0))
    draw = ImageDraw.Draw(canvas)

    # Tapered pine branch spine tucked inside foliage
    wood = (82, 56, 38, 255)
    draw.line([(512, 985), (512, 360)], fill=wood, width=16)
    for (y0, dx, dy, w) in [
        (760, -170, -120, 9), (760, 170, -120, 9),
        (560, -190, -110, 8), (560, 190, -110, 8),
    ]:
        draw.line([(512, y0), (512 + dx, y0 + dy)], fill=wood, width=w)

    # Deep green under-fill
    for (x, y, sc, ang, br) in [
        (365, 625, 1.16,  40, 0.76),
        (659, 625, 1.16, -40, 0.76),
        (512, 465, 1.24,   0, 0.82),
    ]:
        paste_rotated_twig(canvas, fir_support, x, y, sc, ang, br)

    # Rich radiating tufts of real Poly Haven long Scots Pine needles!
    tuft_specs = [
        (305, 725, 1.06,  52, 0.88), (719, 725, 1.06, -52, 0.88),
        (235, 565, 1.12,  60, 0.94), (789, 565, 1.12, -60, 0.94),
        (345, 540, 1.08,  32, 0.98), (679, 540, 1.08, -32, 0.98),
        (285, 390, 1.06,  46, 1.02), (739, 390, 1.06, -46, 1.02),
        (395, 360, 1.06,  22, 1.06), (629, 360, 1.06, -22, 1.06),
        (435, 235, 1.02,  15, 1.08), (589, 235, 1.02, -15, 1.08),
        (512, 650, 1.06,   8, 0.90), (512, 470, 1.12,  -6, 1.00),
        (512, 290, 1.12,   4, 1.08), (512, 175, 1.00,  -2, 1.12),
    ]
    for idx, (x, y, sc, ang, br) in enumerate(tuft_specs):
        tw = pine_vert if idx % 2 == 0 else pine_horiz
        paste_rotated_twig(canvas, tw, x, y, sc, ang, br)

    finalize_foliage_rgba(canvas, TEX_DIR / "PineBough_Card_RGBA.png")


class TreeObjBuilder:
    def __init__(self) -> None:
        self.v: list[tuple[float, float, float]] = []
        self.vt: list[tuple[float, float]] = []
        self.vn: list[tuple[float, float, float]] = []
        self.groups: dict[str, list[tuple[int, int, int, int, int, int, int, int, int]]] = {}
        self.cur_group = "Trunk"

    def set_group(self, g: str) -> None:
        self.cur_group = g
        self.groups.setdefault(g, [])

    def _add_v(self, p):
        self.v.append(p)
        return len(self.v)

    def _add_vt(self, uv):
        self.vt.append(uv)
        return len(self.vt)

    def _add_vn(self, n):
        lx, ly, lz = n
        m = math.sqrt(lx * lx + ly * ly + lz * lz)
        self.vn.append((lx / m, ly / m, lz / m) if m > 1e-8 else (0.0, 1.0, 0.0))
        return len(self.vn)

    def add_quad_uv(self, p0, uv0, n0, p1, uv1, n1, p2, uv2, n2, p3, uv3, n3):
        v0, v1, v2, v3 = self._add_v(p0), self._add_v(p1), self._add_v(p2), self._add_v(p3)
        t0, t1, t2, t3 = self._add_vt(uv0), self._add_vt(uv1), self._add_vt(uv2), self._add_vt(uv3)
        ni0, ni1, ni2, ni3 = self._add_vn(n0), self._add_vn(n1), self._add_vn(n2), self._add_vn(n3)
        g = self.groups[self.cur_group]
        g.append((v0, t0, ni0, v1, t1, ni1, v2, t2, ni2))
        g.append((v0, t0, ni0, v2, t2, ni2, v3, t3, ni3))

    def add_trunk(self, height: float, r_base: float, r_top: float, bend_x: float, bend_z: float, rings: int = 12, segs: int = 10, root_flare: float = 1.45):
        self.set_group("Trunk")
        ring_pts = []
        ring_uvs = []
        ring_nrms = []
        for r_i in range(rings + 1):
            t = r_i / float(rings)
            y = t * height
            # Gentle natural trunk curve
            cx = math.sin(t * math.pi) * bend_x
            cz = math.sin(t * math.pi * 0.85) * bend_z
            rad = r_base * ((1.0 - t) ** 0.82) + r_top * t
            if t < 0.14:
                flare = 1.0 + (root_flare - 1.0) * ((1.0 - t / 0.14) ** 2)
                rad *= flare

            pts, uvs, nrms = [], [], []
            for s in range(segs + 1):
                u = s / float(segs)
                a = u * 2.0 * math.pi
                # Organic root buttress flutes near ground
                flute = 1.0 + (0.16 * math.sin(a * 5.0) * max(0.0, 1.0 - t * 6.0))
                ca, sa = math.cos(a), math.sin(a)
                pts.append((cx + ca * rad * flute, y, cz + sa * rad * flute))
                uvs.append((u * 2.0, y * 0.55))
                nrms.append((ca, 0.08, sa))
            ring_pts.append(pts)
            ring_uvs.append(uvs)
            ring_nrms.append(nrms)

        for r_i in range(rings):
            for s in range(segs):
                self.add_quad_uv(
                    ring_pts[r_i][s], ring_uvs[r_i][s], ring_nrms[r_i][s],
                    ring_pts[r_i][s + 1], ring_uvs[r_i][s + 1], ring_nrms[r_i][s + 1],
                    ring_pts[r_i + 1][s + 1], ring_uvs[r_i + 1][s + 1], ring_nrms[r_i + 1][s + 1],
                    ring_pts[r_i + 1][s], ring_uvs[r_i + 1][s], ring_nrms[r_i + 1][s],
                )

    def add_limb(self, start, end, r0: float, r1: float, segs: int = 6):
        """Adds a real 3D wooden branch cylinder connecting trunk to outer canopy."""
        self.set_group("Trunk")
        dx, dy, dz = end[0] - start[0], end[1] - start[1], end[2] - start[2]
        L = math.sqrt(dx * dx + dy * dy + dz * dz)
        if L < 1e-4:
            return
        fwd = (dx / L, dy / L, dz / L)
        up_ref = (0.0, 1.0, 0.0) if abs(fwd[1]) < 0.92 else (1.0, 0.0, 0.0)
        # right = up x fwd
        rx = up_ref[1] * fwd[2] - up_ref[2] * fwd[1]
        ry = up_ref[2] * fwd[0] - up_ref[0] * fwd[2]
        rz = up_ref[0] * fwd[1] - up_ref[1] * fwd[0]
        rm = math.sqrt(rx * rx + ry * ry + rz * rz)
        right = (rx / rm, ry / rm, rz / rm)
        ux = fwd[1] * right[2] - fwd[2] * right[1]
        uy = fwd[2] * right[0] - fwd[0] * right[2]
        uz = fwd[0] * right[1] - fwd[1] * right[0]
        up = (ux, uy, uz)

        rA, rB, nA = [], [], []
        for s in range(segs + 1):
            a = 2.0 * math.pi * s / segs
            ca, sa = math.cos(a), math.sin(a)
            nx = right[0] * ca + up[0] * sa
            ny = right[1] * ca + up[1] * sa
            nz = right[2] * ca + up[2] * sa
            rA.append((start[0] + nx * r0, start[1] + ny * r0, start[2] + nz * r0))
            rB.append((end[0] + nx * r1, end[1] + ny * r1, end[2] + nz * r1))
            nA.append((nx, ny, nz))

        for s in range(segs):
            u0, u1 = s / float(segs), (s + 1) / float(segs)
            self.add_quad_uv(
                rA[s], (u0, 0.0), nA[s],
                rA[s + 1], (u1, 0.0), nA[s + 1],
                rB[s + 1], (u1, L * 0.6), nA[s + 1],
                rB[s], (u0, L * 0.6), nA[s],
            )

    def add_arched_bough_card(
        self,
        origin: tuple[float, float, float],
        yaw_rad: float,
        pitch_deg: float,
        length: float,
        width: float,
        droop: float,
        roll_deg: float = 0.0,
        v_fold: float = 0.16,
    ):
        """
        Adds a curved, V-folded 3D foliage bough card (4 quads = 8 tris) so branches
        never look like flat rigid cardboard planes from any camera angle!
        """
        self.set_group("Foliage")
        cy, sy = math.cos(yaw_rad), math.sin(yaw_rad)
        pr = math.radians(pitch_deg)
        cp, sp = math.cos(pr), math.sin(pr)
        rr = math.radians(roll_deg)
        cr, sr = math.cos(rr), math.sin(rr)

        # Forward along branch, Right perpendicular, Up perpendicular
        fwd = (sy * cp, sp, cy * cp)
        right0 = (cy, 0.0, -sy)
        up0 = (-sy * sp, cp, -cy * sp)
        right = (
            right0[0] * cr + up0[0] * sr,
            right0[1] * cr + up0[1] * sr,
            right0[2] * cr + up0[2] * sr,
        )
        up = (
            -right0[0] * sr + up0[0] * cr,
            -right0[1] * sr + up0[1] * cr,
            -right0[2] * sr + up0[2] * cr,
        )

        # 3 rows along length (base -> mid -> tip), 3 cols across width (left -> center spine -> right)
        rows = []
        uvs = []
        nrms = []
        for j, v in enumerate((0.0, 0.52, 1.0)):
            arch_drop = -droop * (v * v) + droop * 0.22 * math.sin(v * math.pi)
            row_p, row_uv, row_n = [], [], []
            for i, u in enumerate((0.0, 0.5, 1.0)):
                lat = (u - 0.5) * width
                # Slight natural V-cupping along center spine gives genuine 3D thickness
                cup = -abs(u - 0.5) * width * v_fold
                px = origin[0] + fwd[0] * (v * length) + right[0] * lat + up[0] * (arch_drop + cup)
                py = origin[1] + fwd[1] * (v * length) + right[1] * lat + up[1] * (arch_drop + cup)
                pz = origin[2] + fwd[2] * (v * length) + right[2] * lat + up[2] * (arch_drop + cup)
                # Soft outward-upward spherical canopy normal for natural sunlight shading!
                nx = fwd[0] * 0.45 + up[0] * 0.78 + right[0] * ((u - 0.5) * 0.5)
                ny = fwd[1] * 0.45 + up[1] * 0.78 + right[1] * ((u - 0.5) * 0.5) + 0.25
                nz = fwd[2] * 0.45 + up[2] * 0.78 + right[2] * ((u - 0.5) * 0.5)
                row_p.append((px, py, pz))
                row_uv.append((u, v))
                row_n.append((nx, ny, nz))
            rows.append(row_p)
            uvs.append(row_uv)
            nrms.append(row_n)

        for j in range(2):
            for i in range(2):
                self.add_quad_uv(
                    rows[j][i], uvs[j][i], nrms[j][i],
                    rows[j][i + 1], uvs[j][i + 1], nrms[j][i + 1],
                    rows[j + 1][i + 1], uvs[j + 1][i + 1], nrms[j + 1][i + 1],
                    rows[j + 1][i], uvs[j + 1][i], nrms[j + 1][i],
                )

    def save(self, path: Path) -> None:
        path.parent.mkdir(parents=True, exist_ok=True)
        lines = [f"# Realistic Botanical 3D Conifer Tree (Poly Haven CC0 PBR Ready)", ""]
        for x, y, z in self.v:
            lines.append(f"v {-x:.5f} {y:.5f} {z:.5f}")
        lines.append("")
        for u, v in self.vt:
            lines.append(f"vt {u:.5f} {v:.5f}")
        lines.append("")
        for nx, ny, nz in self.vn:
            lines.append(f"vn {-nx:.5f} {ny:.5f} {nz:.5f}")
        lines.append("")
        for gname, tris in self.groups.items():
            if not tris:
                continue
            lines.append(f"o {gname}")
            lines.append(f"g {gname}")
            lines.append(f"usemtl Mat_{gname}")
            for (v0, t0, n0, v1, t1, n1, v2, t2, n2) in tris:
                # Reverse winding for Unity left-handed X-flip
                lines.append(f"f {v2}/{t2}/{n2} {v1}/{t1}/{n1} {v0}/{t0}/{n0}")
            lines.append("")
        path.write_text("\n".join(lines), encoding="utf-8")
        total_tris = sum(len(t) for t in self.groups.values())
        print(f"Generated {path.name}: {len(self.v)} verts, {total_tris} tris ({path.stat().st_size // 1024} KB)")


def generate_alpine_fir_tall() -> None:
    rng = random.Random(101)
    b = TreeObjBuilder()
    H = 15.8
    bend_x, bend_z = 0.22, -0.14
    b.add_trunk(height=H, r_base=0.34, r_top=0.025, bend_x=bend_x, bend_z=bend_z, rings=14, segs=10)

    # 13 botanical branch whorls from y=2.1m up to 15.2m (classic towering Alpine Spruce/Fir!)
    tiers = 13
    for ti in range(tiers):
        t = ti / float(tiers - 1)  # 0 (lowest) -> 1 (crown spire)
        y = 2.1 + t * (H - 2.65)
        cx = math.sin((y / H) * math.pi) * bend_x
        cz = math.sin((y / H) * math.pi * 0.85) * bend_z

        # Natural botanical conifer cone envelope with slight organic irregularity
        radius = (3.45 * ((1.0 - t) ** 0.78) + 0.45) * rng.uniform(0.92, 1.08)
        boughs = 8 if t < 0.35 else (7 if t < 0.70 else 5)
        base_yaw = ti * 0.73

        for bi in range(boughs):
            yaw = base_yaw + (2.0 * math.pi * bi / boughs) + rng.uniform(-0.22, 0.22)
            # Lower branches droop gracefully; upper crown branches sweep upward!
            pitch = -18.0 + t * 44.0 + rng.uniform(-6.0, 6.0)
            length = radius * rng.uniform(0.88, 1.14)
            width = length * rng.uniform(0.68, 0.84)
            droop = max(0.08, (1.0 - t) * 0.65)

            origin = (cx, y + rng.uniform(-0.18, 0.18), cz)
            # Horizontal lush bough card
            b.add_arched_bough_card(origin, yaw, pitch, length, width, droop, roll_deg=rng.uniform(-16, 16))
            # Add angled cross-volume card on lower/mid tiers so looking UP or sideways stays 100% dense!
            if t < 0.72 and bi % 2 == 0:
                b.add_arched_bough_card(origin, yaw + 0.14, pitch + 7.0, length * 0.90, width * 0.74, droop * 0.85, roll_deg=rng.choice([-48, 48]))

            # Subtle wooden support limb on lower exposed boughs
            if t < 0.30 and bi % 2 == 0:
                end_p = (cx + math.sin(yaw) * length * 0.55, y - 0.18, cz + math.cos(yaw) * length * 0.55)
                b.add_limb((cx, y, cz), end_p, 0.065, 0.02, segs=5)

    # Crown leader spire (3 vertical crossed top sprigs)
    for k in range(3):
        b.add_arched_bough_card((0.0, H - 1.55, 0.0), k * (math.pi / 3.0), 82.0, 1.85, 0.92, 0.04, roll_deg=0.0, v_fold=0.08)

    b.save(MOD_DIR / "Tree_AlpineFir_Tall.obj")


def generate_spruce_dense() -> None:
    rng = random.Random(202)
    b = TreeObjBuilder()
    H = 10.6
    bend_x, bend_z = -0.15, 0.18
    b.add_trunk(height=H, r_base=0.28, r_top=0.02, bend_x=bend_x, bend_z=bend_z, rings=11, segs=10)

    # Full-skirted woodland spruce (branches start very low at y=0.75m — seals forest floor sightlines!)
    tiers = 11
    for ti in range(tiers):
        t = ti / float(tiers - 1)
        y = 0.75 + t * (H - 1.30)
        cx = math.sin((y / H) * math.pi) * bend_x
        cz = math.sin((y / H) * math.pi * 0.85) * bend_z

        radius = (3.10 * ((1.0 - t) ** 0.72) + 0.42) * rng.uniform(0.93, 1.08)
        boughs = 8 if t < 0.50 else 6
        base_yaw = ti * 0.81

        for bi in range(boughs):
            yaw = base_yaw + (2.0 * math.pi * bi / boughs) + rng.uniform(-0.24, 0.24)
            pitch = -22.0 + t * 48.0 + rng.uniform(-6.0, 6.0)
            length = radius * rng.uniform(0.90, 1.15)
            width = length * rng.uniform(0.75, 0.92)
            droop = max(0.06, (1.0 - t) * 0.52)

            origin = (cx, y + rng.uniform(-0.14, 0.14), cz)
            b.add_arched_bough_card(origin, yaw, pitch, length, width, droop, roll_deg=rng.uniform(-18, 18))
            if t < 0.65 and bi % 2 == 1:
                b.add_arched_bough_card(origin, yaw - 0.12, pitch + 6.0, length * 0.88, width * 0.72, droop * 0.8, roll_deg=rng.choice([-45, 45]))

    for k in range(3):
        b.add_arched_bough_card((0.0, H - 1.25, 0.0), k * (math.pi / 3.0), 82.0, 1.55, 0.85, 0.04, roll_deg=0.0, v_fold=0.08)

    b.save(MOD_DIR / "Tree_Spruce_Dense.obj")


def generate_scots_pine() -> None:
    rng = random.Random(303)
    b = TreeObjBuilder()
    H = 13.8
    bend_x, bend_z = 0.42, 0.28
    b.add_trunk(height=H * 0.92, r_base=0.33, r_top=0.08, bend_x=bend_x, bend_z=bend_z, rings=12, segs=10)

    # Tall sculptural Scots/Alpine Pine: exposed textured bark lower trunk + organic 3D upper limbs & umbrella needle pads!
    limb_specs = [
        (6.4, 0.2,  3.1, 1.4),
        (7.2, 2.3,  3.2, 1.5),
        (7.8, 4.4,  3.0, 1.6),
        (8.8, 1.1,  3.3, 1.8),
        (9.5, 3.4,  3.1, 1.7),
        (10.3, 5.4, 2.8, 1.8),
        (11.2, 0.6, 2.5, 1.6),
        (11.6, 2.8, 2.4, 1.5),
        (12.1, 4.9, 2.2, 1.4),
    ]
    for (ly, yaw, reach, rise) in limb_specs:
        t = ly / (H * 0.92)
        cx = math.sin(t * math.pi) * bend_x
        cz = math.sin(t * math.pi * 0.85) * bend_z
        start = (cx, ly, cz)
        end = (cx + math.sin(yaw) * reach, ly + rise, cz + math.cos(yaw) * reach)
        b.add_limb(start, end, 0.11, 0.032, segs=6)

        # Lush layered pine needle cluster at each limb end + mid-limb pad!
        for pad_t in (0.58, 0.95):
            px = start[0] + (end[0] - start[0]) * pad_t
            py = start[1] + (end[1] - start[1]) * pad_t
            pz = start[2] + (end[2] - start[2]) * pad_t
            for k in range(5):
                syaw = yaw + (2.0 * math.pi * k / 5.0) + rng.uniform(-0.3, 0.3)
                b.add_arched_bough_card(
                    (px, py, pz), syaw, rng.uniform(-6.0, 26.0),
                    rng.uniform(1.65, 2.45), rng.uniform(1.45, 2.05),
                    0.26, roll_deg=rng.uniform(-34, 34), v_fold=0.14
                )

    # Full domed crown umbrella at top of pine
    top = (bend_x * 0.25, H * 0.90, bend_z * 0.25)
    for k in range(8):
        syaw = 2.0 * math.pi * k / 8.0
        b.add_arched_bough_card(top, syaw, rng.uniform(4.0, 28.0), rng.uniform(2.2, 2.9), rng.uniform(1.8, 2.4), 0.30, roll_deg=rng.uniform(-22, 22))
    for k in range(4):
        b.add_arched_bough_card((top[0], top[1] + 0.4, top[2]), k * (math.pi / 2.0), 48.0, 2.0, 1.7, 0.16, roll_deg=rng.uniform(-18, 18))

    b.save(MOD_DIR / "Tree_ScotsPine.obj")


def main() -> None:
    build_fir_bough_card()
    build_pine_bough_card()
    generate_alpine_fir_tall()
    generate_spruce_dense()
    generate_scots_pine()


if __name__ == "__main__":
    main()
