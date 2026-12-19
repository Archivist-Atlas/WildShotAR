"""
Creates photorealistic 3D marshland & lakeside assets for the 100% 3D Lake (Étang) environment:
1) ReedsCattails_Card_RGBA.png (1024x1024) - Lush green/golden reed blades, feathery plumes & velvety dark-brown cattails
2) LilyPad_Card_RGBA.png       (512x512)   - Realistic veined floating water lily pads + delicate white water lily bloom
3) ReedsCattails_Cluster.obj   - Multi-angled curved 3D marsh reed & cattail clump
4) LilyPad_Cluster.obj         - Organic floating cluster of 5 varied lily pads on water surface
5) Lake_WoodenDock.obj         - Rustic weathered lakeside timber pier with individual planks & submerged pilings
"""
import math
import random
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter

LAKE_DIR = Path(__file__).resolve().parent.parent / "Assets" / "_Project" / "Art" / "Lake3D"
TEX_DIR = LAKE_DIR / "Textures"
MOD_DIR = LAKE_DIR / "Models"
FIELDS_TEX_DIR = Path(__file__).resolve().parent.parent / "Assets" / "_Project" / "Art" / "Fields3D" / "Textures"


def dilate_and_save_rgba(canvas: Image.Image, out_path: Path) -> None:
    out_path.parent.mkdir(parents=True, exist_ok=True)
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


def draw_tapered_blade(draw: ImageDraw.ImageDraw, bx: float, by: float, h: float, lean: float, base_w: float, col: tuple, steps: int = 12):
    left_pts, right_pts = [], []
    for s in range(steps + 1):
        t = s / float(steps)
        cx = bx + lean * (t ** 1.55)
        cy = by - h * t
        # Tangent normal for width
        dx = 1.55 * lean * (max(0.01, t) ** 0.55)
        dy = -h
        mag = math.hypot(dx, dy)
        nx, ny = -dy / mag, dx / mag
        w = base_w * ((1.0 - t) ** 0.85)
        left_pts.append((cx - nx * w * 0.5, cy - ny * w * 0.5))
        right_pts.append((cx + nx * w * 0.5, cy + ny * w * 0.5))
    poly = left_pts + list(reversed(right_pts))
    draw.polygon(poly, fill=col)


def build_reeds_cattails_card() -> None:
    """Renders lush sunlit marsh reeds, golden phragmites plumes & velvety brown cattails."""
    canvas = Image.new("RGBA", (1024, 1024), (0, 0, 0, 0))
    draw = ImageDraw.Draw(canvas)
    rng = random.Random(909)

    # 1. Layer 0: Deep shaded green & golden-ochre background reed blades
    for i in range(44):
        bx = rng.uniform(40, 984)
        h = rng.uniform(460, 860)
        lean = rng.uniform(-220, 220)
        w = rng.uniform(14, 26)
        is_dry = rng.random() < 0.34
        shade = rng.uniform(0.55, 0.78)
        if is_dry:
            col = (int(184 * shade), int(148 * shade), int(76 * shade), 255)
        else:
            col = (int(76 * shade), int(124 * shade), int(56 * shade), 255)
        draw_tapered_blade(draw, bx, 1023, h, lean, w, col)

    # 2. Layer 1: Iconic Velvety Dark-Brown Cattails ("Massettes / Quenouilles") + Feathery Plumes!
    cattail_specs = [
        (210, 790, -55),
        (365, 865, -22),
        (540, 820,  18),
        (710, 885,  45),
        (845, 760,  75),
    ]
    for (bx, h, lean) in cattail_specs:
        # Sturdy straight-curved green-olive cattail stalk
        stalk_col = (84, 118, 52, 255)
        pts = []
        for s in range(11):
            t = s / 10.0
            pts.append((bx + lean * (t ** 1.35), 1023 - h * t))
        draw.line(pts, fill=stalk_col, width=10)

        # Pointed upper spike tip extending past the brown velvet cylinder
        tip_x, tip_y = pts[-1]
        p2_x, p2_y = pts[-3]
        ang = math.atan2(tip_y - p2_y, tip_x - p2_x)
        ca, sa = math.cos(ang), math.sin(ang)
        px_n, py_n = -sa, ca
        draw.line([(tip_x, tip_y), (tip_x + ca * 68, tip_y + sa * 68)], fill=(138, 120, 74, 255), width=4)

        # Velvety cigar-shaped dark espresso-brown cattail head (with warm sunlit rim highlight!)
        head_len = rng.uniform(125, 165)
        head_rad = rng.uniform(21, 27)
        segs = 18
        for k in range(segs):
            kt = k / float(segs - 1)
            gx = tip_x - ca * (head_len * (1.0 - kt))
            gy = tip_y - sa * (head_len * (1.0 - kt))
            r = head_rad * (0.65 + 0.35 * math.sin(kt * math.pi))
            # Dark velvet base
            draw.ellipse([gx - r, gy - r, gx + r, gy + r], fill=(82, 42, 20, 255))
            # Warm sunlit side edge highlight
            hx = gx + px_n * r * 0.28
            hy = gy + py_n * r * 0.28
            draw.ellipse([hx - r * 0.55, hy - r * 0.55, hx + r * 0.55, hy + r * 0.55], fill=(122, 68, 34, 255))

    # Feathery golden-tan phragmites reed plumes (like Env_Lake.jpg!)
    for (bx, h, lean) in [(130, 810, -110), (455, 895, -40), (630, 845, 55), (905, 825, 125)]:
        pts = [(bx + lean * ((s / 10.0) ** 1.4), 1023 - h * (s / 10.0)) for s in range(11)]
        draw.line(pts, fill=(134, 124, 68, 255), width=7)
        tx, ty = pts[-1]
        p2x, p2y = pts[-3]
        ang = math.atan2(ty - p2y, tx - p2x)
        ca, sa = math.cos(ang), math.sin(ang)
        px_n, py_n = -sa, ca
        for k in range(28):
            kt = k / 27.0
            gx = tx - ca * (155 * (1.0 - kt))
            gy = ty - sa * (155 * (1.0 - kt))
            spread = (1.0 - kt * 0.65) * 44.0
            for side in (-1, 1):
                ex = gx + ca * rng.uniform(22, 48) + px_n * side * rng.uniform(8, spread)
                ey = gy + sa * rng.uniform(22, 48) + py_n * side * rng.uniform(8, spread)
                c = (212, 182, 126, 255) if side == 1 else (164, 134, 86, 255)
                draw.line([(gx, gy), (ex, ey)], fill=c, width=3)

    # 3. Layer 2: Bright sunlit foreground green & golden-tipped marsh blades
    for i in range(42):
        bx = rng.uniform(55, 970)
        h = rng.uniform(380, 740)
        lean = rng.uniform(-240, 240)
        w = rng.uniform(13, 24)
        is_gold = rng.random() < 0.28
        shade = rng.uniform(0.88, 1.12)
        if is_gold:
            col = (min(255, int(206 * shade)), min(255, int(170 * shade)), min(255, int(84 * shade)), 255)
        else:
            col = (min(255, int(92 * shade)), min(255, int(148 * shade)), min(255, int(62 * shade)), 255)
        draw_tapered_blade(draw, bx, 1023, h, lean, w, col)

    # Subtle photographic micro-grain from Poly Haven withered_grass
    tex_path = FIELDS_TEX_DIR / "withered_grass_diff.jpg"
    if tex_path.exists():
        grain = Image.open(tex_path).convert("RGB").resize((1024, 1024), Image.Resampling.BILINEAR)
        cpx, gpx = canvas.load(), grain.load()
        for y in range(1024):
            for x in range(1024):
                r, g, b, a = cpx[x, y]
                if a > 0:
                    gr, gg, gb = gpx[x, y]
                    mod = 0.84 + 0.32 * ((gr * 0.3 + gg * 0.59 + gb * 0.11) / 255.0)
                    cpx[x, y] = (min(255, int(r * mod)), min(255, int(g * mod)), min(255, int(b * mod)), a)

    dilate_and_save_rgba(canvas, TEX_DIR / "ReedsCattails_Card_RGBA.png")


def build_lilypad_card() -> None:
    """Renders a realistic veined floating water lily pad with classic V-notch cutout & soft sunlit edge."""
    canvas = Image.new("RGBA", (512, 512), (0, 0, 0, 0))
    draw = ImageDraw.Draw(canvas)
    cx, cy, R = 256, 256, 224

    # Organic slightly ruffled pad outline with classic V-notch at angle ~0°
    pts = []
    segs = 72
    for i in range(segs):
        t = i / float(segs)
        ang = 0.24 + t * (2.0 * math.pi - 0.48)
        ruffle = 1.0 + 0.03 * math.sin(ang * 7.0) + 0.02 * math.cos(ang * 13.0)
        pts.append((cx + math.cos(ang) * R * ruffle, cy + math.sin(ang) * R * ruffle))
    pts.append((cx + 12, cy))
    draw.polygon(pts, fill=(64, 114, 50, 255))

    # Subtle warm sunlit inner gradient & maroon-tinted rim
    inner_pts = []
    for i in range(segs):
        t = i / float(segs)
        ang = 0.28 + t * (2.0 * math.pi - 0.56)
        inner_pts.append((cx + math.cos(ang) * (R * 0.88), cy + math.sin(ang) * (R * 0.88)))
    inner_pts.append((cx + 14, cy))
    draw.polygon(inner_pts, fill=(84, 138, 60, 255))

    # Radiating botanical leaf veins from stem center
    for k in range(15):
        ang = 0.36 + (k / 14.0) * (2.0 * math.pi - 0.72)
        ex = cx + math.cos(ang) * (R * 0.86)
        ey = cy + math.sin(ang) * (R * 0.86)
        draw.line([(cx, cy), (ex, ey)], fill=(116, 166, 78, 255), width=3)
        # Fine sub-branch veins
        mx = cx + math.cos(ang) * (R * 0.52)
        my = cy + math.sin(ang) * (R * 0.52)
        for da in (-0.25, 0.25):
            draw.line([(mx, my), (mx + math.cos(ang + da) * 58, my + math.sin(ang + da) * 58)], fill=(104, 154, 70, 255), width=2)

    draw.ellipse([cx - 10, cy - 10, cx + 10, cy + 10], fill=(138, 174, 82, 255))
    dilate_and_save_rgba(canvas, TEX_DIR / "LilyPad_Card_RGBA.png")


class LakeObjBuilder:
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

    def add_box(self, cx, cy, cz, sx, sy, sz, uv_scale=0.5):
        hx, hy, hz = sx * 0.5, sy * 0.5, sz * 0.5
        x0, x1 = cx - hx, cx + hx
        y0, y1 = cy - hy, cy + hy
        z0, z1 = cz - hz, cz + hz
        ux, uy, uz = sx * uv_scale, sy * uv_scale, sz * uv_scale
        self.add_flat_quad((x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1), (0, 0), (ux, 0), (ux, uy), (0, uy))
        self.add_flat_quad((x1, y0, z0), (x0, y0, z0), (x0, y1, z0), (x1, y1, z0), (0, 0), (ux, 0), (ux, uy), (0, uy))
        self.add_flat_quad((x0, y0, z0), (x0, y0, z1), (x0, y1, z1), (x0, y1, z0), (0, 0), (uz, 0), (uz, uy), (0, uy))
        self.add_flat_quad((x1, y0, z1), (x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (0, 0), (uz, 0), (uz, uy), (0, uy))
        self.add_flat_quad((x0, y1, z1), (x1, y1, z1), (x1, y1, z0), (x0, y1, z0), (0, 0), (ux, 0), (ux, uz), (0, uz))
        self.add_flat_quad((x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1), (0, 0), (ux, 0), (ux, uz), (0, uz))

    def add_cylinder_y(self, cx, cz, y0, y1, r, segs=10):
        rA, rB, nrms = [], [], []
        for s in range(segs + 1):
            a = 2.0 * math.pi * s / segs
            ca, sa = math.cos(a), math.sin(a)
            rA.append((cx + ca * r, y0, cz + sa * r))
            rB.append((cx + ca * r, y1, cz + sa * r))
            nrms.append((ca, 0.0, sa))
        for s in range(segs):
            u0, u1 = s / float(segs), (s + 1) / float(segs)
            self.add_quad_uv(rA[s], (u0, 0), nrms[s], rA[s + 1], (u1, 0), nrms[s + 1],
                             rB[s + 1], (u1, (y1 - y0) * 0.5), nrms[s + 1], rB[s], (u0, (y1 - y0) * 0.5), nrms[s])

    def save(self, path: Path) -> None:
        path.parent.mkdir(parents=True, exist_ok=True)
        lines = ["# Realistic Lake / Marshland 3D Asset", ""]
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


def generate_reeds_cluster() -> None:
    """Multi-crossed lush 3D marsh reeds & cattails cluster (~2.4m wide x 1.85m tall)."""
    rng = random.Random(414)
    b = LakeObjBuilder()
    b.set_group("Reeds")

    for i in range(9):
        ang = (i * math.pi / 4.5) + rng.uniform(-0.24, 0.24)
        cx = rng.uniform(-0.75, 0.75)
        cz = rng.uniform(-0.75, 0.75)
        w = rng.uniform(1.35, 1.95)
        h = rng.uniform(1.45, 2.05)
        lean = rng.uniform(-0.22, 0.22)

        rx, rz = math.cos(ang) * (w * 0.5), math.sin(ang) * (w * 0.5)
        nx, nz = -math.sin(ang), math.cos(ang)
        n_up = (nx * 0.25, 0.94, nz * 0.25)

        p0 = (cx - rx, 0.0, cz - rz)
        p1 = (cx + rx, 0.0, cz + rz)
        p2 = (cx + rx + nx * lean, h, cz + rz + nz * lean)
        p3 = (cx - rx + nx * lean, h, cz - rz + nz * lean)
        b.add_quad_uv(p0, (0, 0), n_up, p1, (1, 0), n_up, p2, (1, 1), n_up, p3, (0, 1), n_up)

    b.save(MOD_DIR / "ReedsCattails_Cluster.obj")


def generate_lilypad_cluster() -> None:
    """Organic floating cluster of 5 water lily pads sitting flat on the calm water surface."""
    rng = random.Random(515)
    b = LakeObjBuilder()
    b.set_group("LilyPads")

    offsets = [(0.0, 0.0, 0.52), (0.62, 0.38, 0.44), (-0.54, 0.46, 0.48), (0.28, -0.56, 0.40), (-0.42, -0.44, 0.36)]
    for (ox, oz, sz) in offsets:
        yaw = rng.uniform(0, 2.0 * math.pi)
        cy, sy = math.cos(yaw), math.sin(yaw)
        h = sz * 0.5
        y = 0.02 + rng.uniform(0.0, 0.008)
        n_up = (0.0, 1.0, 0.0)
        corners = [(-h, -h), (h, -h), (h, h), (-h, h)]
        pts = [(ox + lx * cy - lz * sy, y, oz + lx * sy + lz * cy) for (lx, lz) in corners]
        b.add_quad_uv(pts[0], (0, 0), n_up, pts[1], (1, 0), n_up, pts[2], (1, 1), n_up, pts[3], (0, 1), n_up)

    b.save(MOD_DIR / "LilyPad_Cluster.obj")


def generate_wooden_dock() -> None:
    """Rustic weathered timber fishing dock extending out over the pond's shallow edge (Z = -4.2 to +2.4, Y = 0.42)."""
    rng = random.Random(616)
    b = LakeObjBuilder()
    b.set_group("DockWood")

    deck_y = 0.42
    width = 3.2
    # Longitudinal support stringer beams under deck
    for sx in (-1.25, 0.0, 1.25):
        b.add_box(sx, deck_y - 0.14, -0.9, 0.16, 0.18, 6.4)

    # 18 individual weathered wooden deck planks with natural tiny gaps & rustic variation
    z_start = -4.0
    for i in range(18):
        pz = z_start + i * 0.36
        pw = width + rng.uniform(-0.08, 0.08)
        py = deck_y + rng.uniform(-0.006, 0.006)
        b.add_box(0.0, py, pz, pw, 0.075, 0.31)

    # Sturdy round weathered timber pilings driven down into the lakebed (Y = -2.2 -> +1.15)
    for sx in (-1.52, 1.52):
        for pz in (-3.6, -1.2, 1.1, 2.2):
            top_y = deck_y + (0.68 if pz > 0.5 else 0.42)
            b.add_cylinder_y(sx, pz, -2.2, top_y, 0.115, segs=10)

    b.save(MOD_DIR / "Lake_WoodenDock.obj")


def main() -> None:
    build_reeds_cattails_card()
    build_lilypad_card()
    generate_reeds_cluster()
    generate_lilypad_cluster()
    generate_wooden_dock()


if __name__ == "__main__":
    main()
