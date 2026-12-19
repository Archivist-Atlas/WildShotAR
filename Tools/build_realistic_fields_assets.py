"""
Creates photorealistic 3D countryside assets for the 100% 3D Fields environment
(faithfully recreating the composition of Env_Fields.jpg in 360° 3D!):
1) OakLeaf_Card_RGBA.png   - Lush broadleaf foliage cluster built from real Poly Haven scanned leaves
2) WheatStalk_Card_RGBA.png - Dense sunlit golden wheat stalks & bearded grain ears (alpha-cutout RGBA)
3) Tree_CountrysideOak.obj  - Majestic wide-canopy oak tree (~13.5m) with gnarled trunk, 3D limbs & ~105 leaf clusters
4) Tree_PoplarSlim.obj      - Tall slender countryside poplar tree (~14.5m, just left of the right oak!)
5) Farm_RedBarn.obj         - Iconic gambrel-roof weathered red wooden barn + right lean-to shed + open doorway & trim
6) WheatPatch_3D.obj        - Multi-layered arched 3D golden wheat field patch (for dense swaying wheat fields!)
"""
import math
import random
from pathlib import Path
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter

FIELDS_DIR = Path(__file__).resolve().parent.parent / "Assets" / "_Project" / "Art" / "Fields3D"
TEX_DIR = FIELDS_DIR / "Textures"
MOD_DIR = FIELDS_DIR / "Models"


def crop_clean_leaf(img: Image.Image, box_norm: tuple[float, float, float, float]) -> Image.Image:
    w, h = img.size
    box = (int(box_norm[0] * w), int(box_norm[1] * h), int(box_norm[2] * w), int(box_norm[3] * h))
    cropped = img.crop(box).copy()
    alpha = cropped.getchannel("A")
    cw, ch = cropped.size
    apx = alpha.load()
    visited = bytearray(cw * ch)
    best = []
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
            if len(comp) > len(best):
                best = comp
    mask = Image.new("L", (cw, ch), 0)
    mpx = mask.load()
    for cx, cy in best:
        mpx[cx, cy] = apx[cx, cy]
    cropped.putalpha(mask)
    bbox = cropped.getbbox()
    return cropped.crop(bbox) if bbox else cropped


def dilate_and_save_rgba(canvas: Image.Image, out_path: Path) -> None:
    rgb = canvas.convert("RGB")
    alpha = canvas.getchannel("A")
    d1 = rgb.filter(ImageFilter.GaussianBlur(radius=6))
    d1 = Image.composite(rgb, d1, alpha.point(lambda p: 255 if p > 30 else 0))
    d2 = d1.filter(ImageFilter.GaussianBlur(radius=14))
    df = Image.composite(d1, d2, alpha.point(lambda p: 255 if p > 8 else 0))
    out = df.convert("RGBA")
    out.putalpha(alpha)
    out.save(out_path, "PNG", optimize=True)
    print(f"Saved RGBA texture: {out_path.name} ({out_path.stat().st_size // 1024} KB)")


def build_oak_leaf_card() -> None:
    src = Image.open(TEX_DIR / "island_tree_01_leaves_rgba.png").convert("RGBA")
    # The 3 cleanest full scanned Poly Haven leaves inspected visually:
    leaf_a = crop_clean_leaf(src, (0.15, 0.01, 0.35, 0.41))
    leaf_b = crop_clean_leaf(src, (0.68, 0.01, 0.83, 0.43))
    leaf_c = crop_clean_leaf(src, (0.20, 0.56, 0.37, 0.99))
    leaves = [leaf_a, leaf_b, leaf_c]

    canvas = Image.new("RGBA", (1024, 1024), (0, 0, 0, 0))
    draw = ImageDraw.Draw(canvas)

    # Delicate branching wooden twig skeleton inside leaf cluster
    twig_c = (70, 52, 34, 255)
    draw.line([(512, 920), (512, 310)], fill=twig_c, width=14)
    for (y0, dx, dy, w) in [
        (740, -190, -160, 9), (740, 190, -160, 9),
        (560, -230, -150, 8), (560, 230, -150, 8),
        (400, -150, -120, 7), (400, 150, -120, 7),
    ]:
        draw.line([(512, y0), (512 + dx, y0 + dy)], fill=twig_c, width=w)

    rng = random.Random(77)

    # Layer 1: deep shaded inner canopy leaves (rich forest olive-green)
    for i in range(44):
        ang_rad = rng.uniform(0, 2.0 * math.pi)
        rad = rng.uniform(40, 330)
        cx = int(512 + math.cos(ang_rad) * rad * 1.05)
        cy = int(500 + math.sin(ang_rad) * rad * 0.92)
        lf = leaves[i % len(leaves)]
        sc = rng.uniform(0.36, 0.56)
        tw, th = max(12, int(lf.width * sc)), max(12, int(lf.height * sc))
        t = lf.resize((tw, th), Image.Resampling.LANCZOS)
        rgb = ImageEnhance.Brightness(t.convert("RGB")).enhance(rng.uniform(0.62, 0.80))
        rgb = ImageEnhance.Color(rgb).enhance(1.12)
        a = t.getchannel("A")
        t = rgb.convert("RGBA")
        t.putalpha(a)
        rot = t.rotate(rng.uniform(0, 360), resample=Image.Resampling.BICUBIC, expand=True)
        canvas.alpha_composite(rot, (cx - rot.width // 2, cy - rot.height // 2))

    # Layer 2: sunlit outer canopy leaves (bright warm countryside olive/emerald!)
    for i in range(52):
        ang_rad = rng.uniform(0, 2.0 * math.pi)
        rad = rng.uniform(30, 365)
        cx = int(512 + math.cos(ang_rad) * rad * 1.06)
        cy = int(475 + math.sin(ang_rad) * rad * 0.94)
        lf = leaves[(i + 1) % len(leaves)]
        sc = rng.uniform(0.34, 0.52)
        tw, th = max(12, int(lf.width * sc)), max(12, int(lf.height * sc))
        t = lf.resize((tw, th), Image.Resampling.LANCZOS)
        # Brighter toward top of cluster for natural sunlight catch
        top_boost = 1.0 + max(0.0, (520 - cy) / 520.0) * 0.25
        rgb = ImageEnhance.Brightness(t.convert("RGB")).enhance(rng.uniform(0.92, 1.14) * top_boost)
        rgb = ImageEnhance.Color(rgb).enhance(1.18)
        a = t.getchannel("A")
        t = rgb.convert("RGBA")
        t.putalpha(a)
        rot = t.rotate(rng.uniform(0, 360), resample=Image.Resampling.BICUBIC, expand=True)
        canvas.alpha_composite(rot, (cx - rot.width // 2, cy - rot.height // 2))

    dilate_and_save_rgba(canvas, TEX_DIR / "OakLeaf_Card_RGBA.png")


def build_golden_wheat_card() -> None:
    """Renders a lush, organic 1024x1024 golden wheat stalk & pointed-husk grain-ear alpha card."""
    canvas = Image.new("RGBA", (1024, 1024), (0, 0, 0, 0))
    draw = ImageDraw.Draw(canvas)
    rng = random.Random(314)

    # 95 layered natural wheat stalks + tapered slender bearded grain ears (back shaded -> front sunlit!)
    for layer in range(3):
        count = 34 if layer == 0 else (34 if layer == 1 else 30)
        for i in range(count):
            bx = int((i + rng.uniform(0.05, 0.95)) / count * 990) + 17
            by = 1023
            h = rng.uniform(520, 910) if layer < 2 else rng.uniform(430, 840)
            lean = rng.uniform(-165, 165)
            curve = rng.uniform(-65, 65)

            shade = rng.uniform(0.58, 0.74) if layer == 0 else (rng.uniform(0.78, 0.94) if layer == 1 else rng.uniform(0.95, 1.12))
            warmth = rng.uniform(-10, 12)
            stem_col = (
                min(255, max(0, int((176 + warmth) * shade))),
                min(255, max(0, int((138 + warmth * 0.6) * shade))),
                min(255, max(0, int(62 * shade))),
                255,
            )
            ear_col = (
                min(255, max(0, int((218 + warmth) * shade))),
                min(255, max(0, int((172 + warmth * 0.5) * shade))),
                min(255, max(0, int(78 * shade))),
                255,
            )
            ear_hi = (
                min(255, max(0, int((242 + warmth) * shade))),
                min(255, max(0, int((202 + warmth * 0.4) * shade))),
                min(255, max(0, int(106 * shade))),
                255,
            )

            # Graceful curved stalk
            pts = []
            steps = 12
            for s in range(steps + 1):
                t = s / float(steps)
                px = bx + lean * (t ** 1.45) + curve * math.sin(t * math.pi)
                py = by - h * t
                pts.append((px, py))
            draw.line(pts, fill=stem_col, width=rng.randint(4, 6))

            # Long graceful tapering golden grass/wheat blade leaf
            if rng.random() < 0.78:
                mt = rng.uniform(0.22, 0.56)
                mx = bx + lean * (mt ** 1.45)
                my = by - h * mt
                side = rng.choice([-1, 1])
                lx = mx + side * rng.uniform(70, 145)
                ly = my - rng.uniform(35, 95)
                blade_pts = [
                    (mx, my - 4),
                    ((mx + lx) * 0.5, my - 58),
                    (lx, ly + 42),
                    ((mx + lx) * 0.5, my - 46),
                    (mx, my + 4),
                ]
                draw.polygon(blade_pts, fill=stem_col)

            # Organic tapered golden wheat ear built from overlapping pointed diamond husks (spikelets)
            tip_x, tip_y = pts[-1]
            prev_x, prev_y = pts[-3]
            ang = math.atan2(tip_y - prev_y, tip_x - prev_x)
            ca, sa = math.cos(ang), math.sin(ang)
            px_n, py_n = -sa, ca

            ear_len = rng.uniform(110, 175)
            spikelets = 11
            for g in range(spikelets):
                gt = g / float(spikelets - 1)
                gx = tip_x - ca * (ear_len * (1.0 - gt))
                gy = tip_y - sa * (ear_len * (1.0 - gt))
                taper = math.sin(max(0.15, gt) * math.pi * 0.92)
                w_h = 8.5 * taper + 2.5
                l_h = 16.0 * taper + 7.0
                for side in (-1, 1):
                    # Pointed wheat husk polygon angled slightly outward along the ear
                    sx = gx + px_n * side * (w_h * 0.45)
                    sy = gy + py_n * side * (w_h * 0.45)
                    tip_hx = sx + ca * l_h + px_n * side * (w_h * 0.75)
                    tip_hy = sy + sa * l_h + py_n * side * (w_h * 0.75)
                    mid_ax = sx + ca * (l_h * 0.45) + px_n * side * (w_h * 0.95)
                    mid_ay = sy + sa * (l_h * 0.45) + py_n * side * (w_h * 0.95)
                    mid_bx = sx + ca * (l_h * 0.45) - px_n * side * (w_h * 0.15)
                    mid_by = sy + sa * (l_h * 0.45) - py_n * side * (w_h * 0.15)
                    c_fill = ear_hi if (side == 1 and layer >= 1) else ear_col
                    draw.polygon([(sx, sy), (mid_ax, mid_ay), (tip_hx, tip_hy), (mid_bx, mid_by)], fill=c_fill)

                    # Fine whisker ("barbe") extending gracefully from upper spikelets
                    if g >= 4 and (g % 2 == 0):
                        wl = rng.uniform(45, 92)
                        draw.line([(tip_hx, tip_hy), (tip_hx + ca * wl + px_n * side * 9, tip_hy + sa * wl + py_n * side * 9)], fill=ear_hi, width=1)

    # Subtle photographic grain variation from Poly Haven withered_grass_diff.jpg multiplied onto wheat pixels!
    tex_path = TEX_DIR / "withered_grass_diff.jpg"
    if tex_path.exists():
        grain = Image.open(tex_path).convert("RGB").resize((1024, 1024), Image.Resampling.BILINEAR)
        cpx = canvas.load()
        gpx = grain.load()
        for y in range(1024):
            for x in range(1024):
                r, g, b, a = cpx[x, y]
                if a > 0:
                    gr, gg, gb = gpx[x, y]
                    # Subtle 28% photographic micro-texture modulation
                    mod = 0.80 + 0.38 * ((gr * 0.3 + gg * 0.59 + gb * 0.11) / 255.0)
                    cpx[x, y] = (min(255, int(r * mod)), min(255, int(g * mod)), min(255, int(b * mod)), a)

    dilate_and_save_rgba(canvas, TEX_DIR / "WheatStalk_Card_RGBA.png")


class ObjMeshBuilder:
    def __init__(self) -> None:
        self.v: list[tuple[float, float, float]] = []
        self.vt: list[tuple[float, float]] = []
        self.vn: list[tuple[float, float, float]] = []
        self.groups: dict[str, list[tuple[int, int, int, int, int, int, int, int, int]]] = {}
        self.cur_group = "Default"

    def set_group(self, g: str) -> None:
        self.cur_group = g
        self.groups.setdefault(g, [])

    def _v(self, p):
        self.v.append(p)
        return len(self.v)

    def _vt(self, uv):
        self.vt.append(uv)
        return len(self.vt)

    def _vn(self, n):
        lx, ly, lz = n
        m = math.sqrt(lx * lx + ly * ly + lz * lz)
        self.vn.append((lx / m, ly / m, lz / m) if m > 1e-8 else (0.0, 1.0, 0.0))
        return len(self.vn)

    def add_quad_uv(self, p0, uv0, n0, p1, uv1, n1, p2, uv2, n2, p3, uv3, n3):
        v0, v1, v2, v3 = self._v(p0), self._v(p1), self._v(p2), self._v(p3)
        t0, t1, t2, t3 = self._vt(uv0), self._vt(uv1), self._vt(uv2), self._vt(uv3)
        ni0, ni1, ni2, ni3 = self._vn(n0), self._vn(n1), self._vn(n2), self._vn(n3)
        g = self.groups[self.cur_group]
        g.append((v0, t0, ni0, v1, t1, ni1, v2, t2, ni2))
        g.append((v0, t0, ni0, v2, t2, ni2, v3, t3, ni3))

    def add_flat_quad(self, p0, p1, p2, p3, uv0=(0, 0), uv1=(1, 0), uv2=(1, 1), uv3=(0, 1)):
        ux, uy, uz = p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2]
        vx, vy, vz = p2[0] - p0[0], p2[1] - p0[1], p2[2] - p0[2]
        n = (uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx)
        self.add_quad_uv(p0, uv0, n, p1, uv1, n, p2, uv2, n, p3, uv3, n)

    def add_flat_tri(self, p0, p1, p2, uv0=(0, 0), uv1=(1, 0), uv2=(0.5, 1)):
        ux, uy, uz = p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2]
        vx, vy, vz = p2[0] - p0[0], p2[1] - p0[1], p2[2] - p0[2]
        n = (uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx)
        v0, v1, v2 = self._v(p0), self._v(p1), self._v(p2)
        t0, t1, t2 = self._vt(uv0), self._vt(uv1), self._vt(uv2)
        ni = self._vn(n)
        self.groups[self.cur_group].append((v0, t0, ni, v1, t1, ni, v2, t2, ni))

    def add_box(self, cx, cy, cz, sx, sy, sz, uv_scale=0.35):
        hx, hy, hz = sx * 0.5, sy * 0.5, sz * 0.5
        x0, x1 = cx - hx, cx + hx
        y0, y1 = cy - hy, cy + hy
        z0, z1 = cz - hz, cz + hz
        ux, uy, uz = sx * uv_scale, sy * uv_scale, sz * uv_scale
        # Front (+Z), Back (-Z), Left (-X), Right (+X), Top (+Y), Bottom (-Y)
        self.add_flat_quad((x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1), (0, 0), (ux, 0), (ux, uy), (0, uy))
        self.add_flat_quad((x1, y0, z0), (x0, y0, z0), (x0, y1, z0), (x1, y1, z0), (0, 0), (ux, 0), (ux, uy), (0, uy))
        self.add_flat_quad((x0, y0, z0), (x0, y0, z1), (x0, y1, z1), (x0, y1, z0), (0, 0), (uz, 0), (uz, uy), (0, uy))
        self.add_flat_quad((x1, y0, z1), (x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (0, 0), (uz, 0), (uz, uy), (0, uy))
        self.add_flat_quad((x0, y1, z1), (x1, y1, z1), (x1, y1, z0), (x0, y1, z0), (0, 0), (ux, 0), (ux, uz), (0, uz))
        self.add_flat_quad((x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1), (0, 0), (ux, 0), (ux, uz), (0, uz))

    def add_branch_tube(self, start, end, r0: float, r1: float, segs: int = 7):
        dx, dy, dz = end[0] - start[0], end[1] - start[1], end[2] - start[2]
        L = math.sqrt(dx * dx + dy * dy + dz * dz)
        if L < 1e-4:
            return
        fwd = (dx / L, dy / L, dz / L)
        up_ref = (0.0, 1.0, 0.0) if abs(fwd[1]) < 0.92 else (1.0, 0.0, 0.0)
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
            u0, u1 = s / float(segs) * 1.5, (s + 1) / float(segs) * 1.5
            self.add_quad_uv(
                rA[s], (u0, 0.0), nA[s],
                rA[s + 1], (u1, 0.0), nA[s + 1],
                rB[s + 1], (u1, L * 0.5), nA[s + 1],
                rB[s], (u0, L * 0.5), nA[s],
            )

    def add_foliage_cluster_3d(self, center, size: float, crown_center, rng: random.Random):
        """Adds 3 intersecting angled leaf-cluster cards at 'center' with spherical canopy normals!"""
        self.set_group("Foliage")
        cx, cy, cz = center
        # Outward spherical normal from crown center -> lush sunlit tops & shadowed undersides!
        dx, dy, dz = cx - crown_center[0], cy - crown_center[1] + 0.8, cz - crown_center[2]
        dm = max(0.001, math.sqrt(dx * dx + dy * dy + dz * dz))
        out_n = (dx / dm, max(-0.15, dy / dm), dz / dm)

        half = size * 0.5
        for k in range(3):
            yaw = rng.uniform(0, math.pi) + k * (math.pi / 3.0)
            tilt = rng.uniform(-0.48, 0.48) if k < 2 else rng.uniform(0.65, 1.05)
            cy_r, sy_r = math.cos(yaw), math.sin(yaw)
            ct, st = math.cos(tilt), math.sin(tilt)

            rx, ry, rz = cy_r, 0.0, -sy_r
            ux, uy, uz = sy_r * st, ct, cy_r * st

            p0 = (cx - rx * half - ux * half, cy - ry * half - uy * half, cz - rz * half - uz * half)
            p1 = (cx + rx * half - ux * half, cy + ry * half - uy * half, cz + rz * half - uz * half)
            p2 = (cx + rx * half + ux * half, cy + ry * half + uy * half, cz + rz * half + uz * half)
            p3 = (cx - rx * half + ux * half, cy - ry * half + uy * half, cz - rz * half + uz * half)
            self.add_quad_uv(p0, (0, 0), out_n, p1, (1, 0), out_n, p2, (1, 1), out_n, p3, (0, 1), out_n)

    def save(self, path: Path) -> None:
        path.parent.mkdir(parents=True, exist_ok=True)
        lines = ["# Realistic Countryside 3D Asset (Poly Haven CC0 PBR Ready)", ""]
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
                lines.append(f"f {v2}/{t2}/{n2} {v1}/{t1}/{n1} {v0}/{t0}/{n0}")
            lines.append("")
        path.write_text("\n".join(lines), encoding="utf-8")
        print(f"Generated {path.name}: {len(self.v)} verts, {sum(len(t) for t in self.groups.values())} tris ({path.stat().st_size // 1024} KB)")


def generate_countryside_oak() -> None:
    """Majestic wide-crowned French countryside Oak tree (like the hero right & left trees in Env_Fields.jpg!)."""
    rng = random.Random(501)
    b = ObjMeshBuilder()
    b.set_group("Trunk")

    # Gnarled flared trunk rising to 5.4m then splitting into sweeping primary oak limbs
    trunk_pts = [
        ((0.0, 0.0, 0.0), 0.56),
        ((0.08, 1.3, -0.05), 0.42),
        ((0.18, 2.8, 0.04), 0.36),
        ((0.12, 4.4, 0.10), 0.31),
        ((0.04, 5.6, 0.06), 0.24),
    ]
    for i in range(len(trunk_pts) - 1):
        b.add_branch_tube(trunk_pts[i][0], trunk_pts[i + 1][0], trunk_pts[i][1], trunk_pts[i + 1][1], segs=9)

    crown_center = (0.0, 8.2, 0.0)
    # 7 sweeping primary oak limbs + secondary forks
    limbs = [
        ((0.14, 3.8, 0.08), (-3.8, 6.4,  2.2), 0.22, 0.08),
        ((0.14, 4.1, 0.08), ( 3.9, 6.8,  2.0), 0.22, 0.08),
        ((0.10, 4.4, 0.08), (-3.5, 6.9, -2.6), 0.21, 0.07),
        ((0.10, 4.6, 0.08), ( 3.6, 7.2, -2.4), 0.21, 0.07),
        ((0.06, 5.2, 0.06), ( 0.2, 8.6,  3.5), 0.19, 0.07),
        ((0.06, 5.3, 0.06), (-0.4, 8.8, -3.4), 0.19, 0.07),
        ((0.04, 5.5, 0.06), ( 0.1, 10.6, 0.2), 0.18, 0.06),
    ]
    foliage_anchors = []
    for (s, e, r0, r1) in limbs:
        b.set_group("Trunk")
        b.add_branch_tube(s, e, r0, r1, segs=6)
        mid = ((s[0] + e[0]) * 0.5, (s[1] + e[1]) * 0.5, (s[2] + e[2]) * 0.5)
        foliage_anchors.append((e, 4.2))
        foliage_anchors.append((mid, 3.6))
        # Secondary fork twigs
        for _ in range(2):
            sub_e = (e[0] + rng.uniform(-2.0, 2.0), e[1] + rng.uniform(0.4, 2.0), e[2] + rng.uniform(-2.0, 2.0))
            b.set_group("Trunk")
            b.add_branch_tube(mid, sub_e, r1 * 1.1, 0.035, segs=5)
            foliage_anchors.append((sub_e, 3.5))

    # Rich rounded multi-lobed countryside oak canopy (broad, lush, organic gaps showing limbs!)
    for (anc, sz) in foliage_anchors:
        b.add_foliage_cluster_3d(anc, sz * rng.uniform(0.88, 1.15), crown_center, rng)
        for _ in range(2):
            off = (anc[0] + rng.uniform(-1.5, 1.5), anc[1] + rng.uniform(-0.8, 1.3), anc[2] + rng.uniform(-1.5, 1.5))
            b.add_foliage_cluster_3d(off, sz * rng.uniform(0.75, 1.05), crown_center, rng)

    # Extra upper sunlit crown dome lobes
    for k in range(10):
        a = 2.0 * math.pi * k / 10.0
        rad = rng.uniform(1.4, 3.4)
        pos = (math.cos(a) * rad, rng.uniform(9.4, 11.8), math.sin(a) * rad)
        b.add_foliage_cluster_3d(pos, rng.uniform(3.2, 4.3), crown_center, rng)
    b.add_foliage_cluster_3d((0.0, 12.2, 0.0), 3.9, crown_center, rng)

    b.save(MOD_DIR / "Tree_CountrysideOak.obj")


def generate_poplar_slim() -> None:
    """Tall slender Lombardy/countryside poplar tree (just like the slender tree left of the oak in Env_Fields.jpg!)."""
    rng = random.Random(602)
    b = ObjMeshBuilder()
    b.set_group("Trunk")

    H = 14.2
    b.add_branch_tube((0.0, 0.0, 0.0), (0.06, H * 0.45, -0.04), 0.28, 0.16, segs=8)
    b.add_branch_tube((0.06, H * 0.45, -0.04), (0.02, H * 0.88, 0.03), 0.16, 0.04, segs=7)

    crown_center = (0.0, 7.6, 0.0)
    # Columnar upright clusters from y=2.6m up to 14.0m
    for ti in range(11):
        t = ti / 10.0
        y = 2.6 + t * 11.0
        env = math.sin(t * math.pi) ** 0.72  # Classic tall spindle silhouette
        rad = 0.55 + env * 1.55
        n_cl = 4 if env > 0.45 else 2
        for k in range(n_cl):
            a = ti * 1.1 + 2.0 * math.pi * k / n_cl + rng.uniform(-0.3, 0.3)
            px = math.cos(a) * rad * rng.uniform(0.65, 1.05)
            pz = math.sin(a) * rad * rng.uniform(0.65, 1.05)
            sz = (1.65 + env * 1.55) * rng.uniform(0.88, 1.12)
            b.add_foliage_cluster_3d((px, y + rng.uniform(-0.3, 0.3), pz), sz, crown_center, rng)

    b.add_foliage_cluster_3d((0.0, 13.8, 0.0), 1.9, crown_center, rng)
    b.save(MOD_DIR / "Tree_PoplarSlim.obj")


def generate_red_barn() -> None:
    """
    Iconic rustic red wooden gambrel-roof barn with attached right lean-to shed,
    weathered corrugated metal roof, dark open barn doorway & timber trim — matching Env_Fields.jpg!
    Dimensions: Main barn 10.0m wide (X) x 8.6m tall (Y) x 13.5m deep (Z), front faces -Z toward player!
    """
    b = ObjMeshBuilder()

    W = 5.0   # half-width (total 10m)
    L = 6.6   # half-length (total 13.2m)
    y_eave = 4.6
    y_knee = 6.9
    x_knee = 3.2
    y_peak = 8.3

    # ==========================================================
    # 1. MAIN BARN RED WOODEN WALLS (Group: BarnWalls)
    # ==========================================================
    b.set_group("BarnWalls")
    # Left & Right side walls
    b.add_flat_quad((-W, 0,  L), (-W, 0, -L), (-W, y_eave, -L), (-W, y_eave,  L), (0, 0), (4, 0), (4, 1.6), (0, 1.6))
    b.add_flat_quad(( W, 0, -L), ( W, 0,  L), ( W, y_eave,  L), ( W, y_eave, -L), (0, 0), (4, 0), (4, 1.6), (0, 1.6))

    # Front (-Z) and Back (+Z) Gambrel End Walls
    for z, flip in ((-L, False), (L, True)):
        # Lower rectangle (0 -> y_eave)
        pts_low = [(-W, 0, z), (W, 0, z), (W, y_eave, z), (-W, y_eave, z)]
        # Mid trapezoid (y_eave -> y_knee)
        pts_mid = [(-W, y_eave, z), (W, y_eave, z), (x_knee, y_knee, z), (-x_knee, y_knee, z)]
        # Top gable triangle (y_knee -> y_peak)
        pts_top = [(-x_knee, y_knee, z), (x_knee, y_knee, z), (0.0, y_peak, z)]

        if not flip:
            b.add_flat_quad(pts_low[1], pts_low[0], pts_low[3], pts_low[2], (0, 0), (3.2, 0), (3.2, 1.5), (0, 1.5))
            b.add_flat_quad(pts_mid[1], pts_mid[0], pts_mid[3], pts_mid[2], (0, 0), (3.0, 0), (2.2, 0.9), (0.4, 0.9))
            b.add_flat_tri(pts_top[1], pts_top[0], pts_top[2], (0, 0), (2.2, 0), (1.1, 0.7))
        else:
            b.add_flat_quad(pts_low[0], pts_low[1], pts_low[2], pts_low[3], (0, 0), (3.2, 0), (3.2, 1.5), (0, 1.5))
            b.add_flat_quad(pts_mid[0], pts_mid[1], pts_mid[2], pts_mid[3], (0, 0), (3.0, 0), (2.2, 0.9), (0.4, 0.9))
            b.add_flat_tri(pts_top[0], pts_top[1], pts_top[2], (0, 0), (2.2, 0), (1.1, 0.7))

    # Attached Right-Side Lean-To Shed (X: +5.0 -> +8.2, Z: -4.2 -> +5.2) — iconic detail from Env_Fields.jpg!
    s_x0, s_x1 = W - 0.1, W + 3.2
    s_z0, s_z1 = -4.0, 5.4
    s_y_low, s_y_hi = 2.6, 4.1
    # Shed front, back, right outer wall
    b.add_flat_quad((s_x1, 0, s_z0), (s_x0, 0, s_z0), (s_x0, s_y_hi, s_z0), (s_x1, s_y_low, s_z0), (0, 0), (1.2, 0), (1.2, 1.2), (0, 0.9))
    b.add_flat_quad((s_x0, 0, s_z1), (s_x1, 0, s_z1), (s_x1, s_y_low, s_z1), (s_x0, s_y_hi, s_z1), (0, 0), (1.2, 0), (1.2, 0.9), (0, 1.2))
    b.add_flat_quad((s_x1, 0, s_z0), (s_x1, 0, s_z1), (s_x1, s_y_low, s_z1), (s_x1, s_y_low, s_z0), (0, 0), (3.0, 0), (3.0, 1.0), (0, 1.0))

    # ==========================================================
    # 2. WEATHERED CORRUGATED METAL GAMBREL ROOF (Group: BarnRoof)
    # ==========================================================
    b.set_group("BarnRoof")
    ov = 0.55  # Roof overhang eaves
    rz0, rz1 = -L - ov, L + ov
    # 4 sloped gambrel roof planes (thick double-sided slab look with trim underside)
    roof_panels = [
        ((-W - ov * 0.7, y_eave - 0.25), (-x_knee, y_knee)),  # Left lower steep slope
        ((-x_knee, y_knee),              (0.0, y_peak + 0.08)),  # Left upper gentle slope
        ((0.0, y_peak + 0.08),           (x_knee, y_knee)),   # Right upper gentle slope
        ((x_knee, y_knee),               (W + ov * 0.7, y_eave - 0.25)),  # Right lower steep slope
    ]
    for (pA, pB) in roof_panels:
        b.add_flat_quad((pA[0], pA[1], rz1), (pA[0], pA[1], rz0), (pB[0], pB[1], rz0), (pB[0], pB[1], rz1),
                        (0, 0), (4.5, 0), (4.5, 1.6), (0, 1.6))
        # Underside eave closure
        b.add_flat_quad((pB[0], pB[1] - 0.14, rz1), (pB[0], pB[1] - 0.14, rz0), (pA[0], pA[1] - 0.14, rz0), (pA[0], pA[1] - 0.14, rz1),
                        (0, 0), (4.5, 0), (4.5, 1.6), (0, 1.6))

    # Shed sloped corrugated metal roof
    b.add_flat_quad((s_x0, s_y_hi + 0.08, s_z1 + 0.35), (s_x0, s_y_hi + 0.08, s_z0 - 0.35),
                    (s_x1 + 0.45, s_y_low - 0.12, s_z0 - 0.35), (s_x1 + 0.45, s_y_low - 0.12, s_z1 + 0.35),
                    (0, 0), (3.4, 0), (3.4, 1.4), (0, 1.4))

    # ==========================================================
    # 3. DARK OPEN BARN DOORWAY & LOFT SHADOW (Group: BarnInterior)
    # ==========================================================
    b.set_group("BarnInterior")
    # Recessed dark central barn entrance facing the player (-Z)
    b.add_box(0.0, 1.75, -L - 0.04, 2.7, 3.5, 0.12)
    # Dark hay-loft opening under front peak
    b.add_box(0.0, 5.85, -L - 0.04, 1.5, 1.4, 0.12)
    # Side shed dark window cutouts
    b.add_box(s_x1 + 0.04, 1.55, -1.2, 0.10, 0.95, 1.2)
    b.add_box(s_x1 + 0.04, 1.55,  2.2, 0.10, 0.95, 1.2)

    # ==========================================================
    # 4. TIMBER TRIM, CORNER POSTS & SLIDING DOORS (Group: BarnTrim)
    # ==========================================================
    b.set_group("BarnTrim")
    # Corner timber trim pillars
    for sx in (-W, W):
        for sz in (-L, L):
            b.add_box(sx, y_eave * 0.5, sz, 0.24, y_eave, 0.24)
    # Door frame & sliding door track beam
    b.add_box(0.0, 3.58, -L - 0.12, 6.2, 0.22, 0.20)
    b.add_box(-1.45, 1.75, -L - 0.10, 0.20, 3.5, 0.18)
    b.add_box( 1.45, 1.75, -L - 0.10, 0.20, 3.5, 0.18)
    # Loft frame
    b.add_box(0.0, 6.62, -L - 0.10, 1.75, 0.16, 0.16)
    b.add_box(0.0, 5.08, -L - 0.10, 1.75, 0.16, 0.16)
    # Roof ridge cap beam
    b.add_box(0.0, y_peak + 0.14, 0.0, 0.28, 0.20, L * 2.0 + ov * 2.0)

    b.save(MOD_DIR / "Farm_RedBarn.obj")


def generate_wheat_patch() -> None:
    """Multi-crossed 3D golden wheat field patch (3.2m x 3.2m, 14 angled cards = lush swaying waves of grain!)."""
    rng = random.Random(808)
    b = ObjMeshBuilder()
    b.set_group("Wheat")

    # 12 overlapping curved cards arranged organically in a 3.4m x 3.4m cluster
    for i in range(12):
        angle = (i * math.pi / 6.0) + rng.uniform(-0.22, 0.22)
        cx = rng.uniform(-1.15, 1.15)
        cz = rng.uniform(-1.15, 1.15)
        w = rng.uniform(1.55, 2.15)
        h = rng.uniform(0.95, 1.30)
        lean = rng.uniform(-0.18, 0.18)

        rx, rz = math.cos(angle) * (w * 0.5), math.sin(angle) * (w * 0.5)
        nx, nz = -math.sin(angle), math.cos(angle)
        n_up = (nx * 0.25, 0.94, nz * 0.25)

        p0 = (cx - rx, 0.0, cz - rz)
        p1 = (cx + rx, 0.0, cz + rz)
        p2 = (cx + rx + nx * lean, h, cz + rz + nz * lean)
        p3 = (cx - rx + nx * lean, h, cz - rz + nz * lean)
        b.add_quad_uv(p0, (0, 0), n_up, p1, (1, 0), n_up, p2, (1, 1), n_up, p3, (0, 1), n_up)

    b.save(MOD_DIR / "WheatPatch_3D.obj")


def main() -> None:
    build_oak_leaf_card()
    build_golden_wheat_card()
    generate_countryside_oak()
    generate_poplar_slim()
    generate_red_barn()
    generate_wheat_patch()


if __name__ == "__main__":
    main()
