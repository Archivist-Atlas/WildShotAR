"""
Generates a clean, detailed, multi-part, beveled 3D FPS Pistol (.obj) with separate
animatable groups (Frame, GripPanels, Slide, SightsGlow, Barrel, SafetyTip, Trigger, Magazine, StatusLed).
Coordinate convention: Unity left-handed (+X right, +Y up, +Z forward toward muzzle).
Scale: real-world metric meters (~0.21m length, ~0.135m height).
"""
import math
from pathlib import Path

OUT_DIR = Path(__file__).resolve().parent.parent / "Assets" / "_Project" / "Art" / "Models"
OUT_OBJ = OUT_DIR / "FPS_Pistol.obj"


class ObjBuilder:
    def __init__(self) -> None:
        self.vertices: list[tuple[float, float, float]] = []
        self.normals: list[tuple[float, float, float]] = []
        self.groups: dict[str, list[tuple[str, list[tuple[int, int]]]]] = {}
        self.current_group = "Default"
        self.current_mat = "DefaultMat"

    def set_group(self, group_name: str, mat_name: str) -> None:
        self.current_group = group_name
        self.current_mat = mat_name
        self.groups.setdefault(group_name, [])

    def _add_v(self, v: tuple[float, float, float]) -> int:
        self.vertices.append(v)
        return len(self.vertices)

    def _add_n(self, n: tuple[float, float, float]) -> int:
        lx, ly, lz = n
        mag = math.sqrt(lx * lx + ly * ly + lz * lz)
        if mag > 1e-8:
            n = (lx / mag, ly / mag, lz / mag)
        else:
            n = (0.0, 1.0, 0.0)
        self.normals.append(n)
        return len(self.normals)

    def add_quad(self, p0, p1, p2, p3) -> None:
        # Compute flat outward normal (Unity OBJ importer flips X, so winding order matches standard right-handed -> Unity)
        ux, uy, uz = p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2]
        vx, vy, vz = p2[0] - p0[0], p2[1] - p0[1], p2[2] - p0[2]
        nx = uy * vz - uz * vy
        ny = uz * vx - ux * vz
        nz = ux * vy - uy * vx
        ni = self._add_n((nx, ny, nz))
        i0 = self._add_v(p0)
        i1 = self._add_v(p1)
        i2 = self._add_v(p2)
        i3 = self._add_v(p3)
        self.groups[self.current_group].append((self.current_mat, [(i0, ni), (i1, ni), (i2, ni)]))
        self.groups[self.current_group].append((self.current_mat, [(i0, ni), (i2, ni), (i3, ni)]))

    def add_tri(self, p0, p1, p2) -> None:
        ux, uy, uz = p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2]
        vx, vy, vz = p2[0] - p0[0], p2[1] - p0[1], p2[2] - p0[2]
        nx = uy * vz - uz * vy
        ny = uz * vx - ux * vz
        nz = ux * vy - uy * vx
        ni = self._add_n((nx, ny, nz))
        i0 = self._add_v(p0)
        i1 = self._add_v(p1)
        i2 = self._add_v(p2)
        self.groups[self.current_group].append((self.current_mat, [(i0, ni), (i1, ni), (i2, ni)]))

    def add_extruded_profile_z(self, profile_xy: list[tuple[float, float]], z0: float, z1: float,
                               scale_front: tuple[float, float] = (1.0, 1.0),
                               offset_front: tuple[float, float] = (0.0, 0.0)) -> None:
        """Extrudes a CCW 2D polygon in XY from z0 (back) to z1 (front)."""
        n = len(profile_xy)
        cx = sum(p[0] for p in profile_xy) / n
        cy = sum(p[1] for p in profile_xy) / n

        back = [(x, y, z0) for (x, y) in profile_xy]
        front = [
            (cx + (x - cx) * scale_front[0] + offset_front[0],
             cy + (y - cy) * scale_front[1] + offset_front[1],
             z1)
            for (x, y) in profile_xy
        ]

        # Side walls
        for i in range(n):
            j = (i + 1) % n
            self.add_quad(back[i], back[j], front[j], front[i])

        # Back cap (facing -Z)
        bc = (cx, cy, z0)
        for i in range(n):
            j = (i + 1) % n
            self.add_tri(bc, back[j], back[i])

        # Front cap (facing +Z)
        fc = (cx + offset_front[0], cy + offset_front[1], z1)
        for i in range(n):
            j = (i + 1) % n
            self.add_tri(fc, front[i], front[j])

    def add_extruded_profile_x(self, profile_yz: list[tuple[float, float]], x0: float, x1: float) -> None:
        """Extrudes a 2D side-silhouette polygon in (y, z) across width x0..x1."""
        n = len(profile_yz)
        cy = sum(p[0] for p in profile_yz) / n
        cz = sum(p[1] for p in profile_yz) / n

        left = [(x0, y, z) for (y, z) in profile_yz]
        right = [(x1, y, z) for (y, z) in profile_yz]

        # Ensure consistent outward winding by checking signed area in (z, y)
        area = 0.0
        for i in range(n):
            j = (i + 1) % n
            area += (profile_yz[i][1] * profile_yz[j][0] - profile_yz[j][1] * profile_yz[i][0])
        if area < 0:
            left.reverse()
            right.reverse()

        for i in range(n):
            j = (i + 1) % n
            self.add_quad(left[i], left[j], right[j], right[i])

        lc = (x0, cy, cz)
        rc = (x1, cy, cz)
        for i in range(n):
            j = (i + 1) % n
            self.add_tri(lc, left[j], left[i])
            self.add_tri(rc, right[i], right[j])

    def add_box(self, cx: float, cy: float, cz: float, sx: float, sy: float, sz: float,
                rot_x_deg: float = 0.0, bevel: float = 0.0) -> None:
        hx, hy, hz = sx * 0.5, sy * 0.5, sz * 0.5
        if bevel > 0.0 and bevel < min(hx, hy) * 0.9:
            b = bevel
            prof = [
                (-hx + b, -hy), (hx - b, -hy), (hx, -hy + b), (hx, hy - b),
                (hx - b, hy), (-hx + b, hy), (-hx, hy - b), (-hx, -hy + b)
            ]
        else:
            prof = [(-hx, -hy), (hx, -hy), (hx, hy), (-hx, hy)]

        rad = math.radians(rot_x_deg)
        c, s = math.cos(rad), math.sin(rad)

        def xform(x, y, z):
            ry = y * c - z * s
            rz = y * s + z * c
            return (cx + x, cy + ry, cz + rz)

        n = len(prof)
        back = [xform(x, y, -hz) for (x, y) in prof]
        front = [xform(x, y, hz) for (x, y) in prof]
        for i in range(n):
            j = (i + 1) % n
            self.add_quad(back[i], back[j], front[j], front[i])

        bc = xform(0.0, 0.0, -hz)
        fc = xform(0.0, 0.0, hz)
        for i in range(n):
            j = (i + 1) % n
            self.add_tri(bc, back[j], back[i])
            self.add_tri(fc, front[i], front[j])

    def add_cylinder_z(self, cx: float, cy: float, z0: float, z1: float, radius: float,
                       segments: int = 20, hollow_radius: float = 0.0) -> None:
        ring0 = []
        ring1 = []
        for i in range(segments):
            a = 2.0 * math.pi * i / segments
            px = cx + math.cos(a) * radius
            py = cy + math.sin(a) * radius
            ring0.append((px, py, z0))
            ring1.append((px, py, z1))

        for i in range(segments):
            j = (i + 1) % segments
            self.add_quad(ring0[i], ring0[j], ring1[j], ring1[i])

        if hollow_radius > 0.0 and hollow_radius < radius:
            in0 = []
            in1 = []
            for i in range(segments):
                a = 2.0 * math.pi * i / segments
                px = cx + math.cos(a) * hollow_radius
                py = cy + math.sin(a) * hollow_radius
                in0.append((px, py, z0))
                in1.append((px, py, z1))
            for i in range(segments):
                j = (i + 1) % segments
                # Inner bore wall
                self.add_quad(in1[i], in1[j], in0[j], in0[i])
                # Front muzzle crown annulus
                self.add_quad(ring1[i], ring1[j], in1[j], in1[i])
                # Back annulus
                self.add_quad(in0[i], in0[j], ring0[j], ring0[i])
        else:
            c0 = (cx, cy, z0)
            c1 = (cx, cy, z1)
            for i in range(segments):
                j = (i + 1) % segments
                self.add_tri(c0, ring0[j], ring0[i])
                self.add_tri(c1, ring1[i], ring1[j])

    def save(self, path: Path) -> None:
        path.parent.mkdir(parents=True, exist_ok=True)
        lines = [
            "# AR Laser Tag - Detailed First-Person Stylized Tactical Pistol",
            "# Generated cleanly for Unity 6 URP (CC0 procedural geometry)",
            "",
        ]
        # Flip X on export so Unity's OBJ importer (which negates X) restores exact +X/+Y/+Z winding
        for x, y, z in self.vertices:
            lines.append(f"v {-x:.6f} {y:.6f} {z:.6f}")
        lines.append("")
        for nx, ny, nz in self.normals:
            lines.append(f"vn {-nx:.6f} {ny:.6f} {nz:.6f}")
        lines.append("")

        for gname, faces in self.groups.items():
            if not faces:
                continue
            lines.append(f"o {gname}")
            lines.append(f"g {gname}")
            last_mat = None
            for mat, verts in faces:
                if mat != last_mat:
                    lines.append(f"usemtl {mat}")
                    last_mat = mat
                # Reverse triangle order when flipping X to keep outward normals
                v_str = " ".join(f"{vi}//{ni}" for (vi, ni) in reversed(verts))
                lines.append(f"f {v_str}")
            lines.append("")

        path.write_text("\n".join(lines), encoding="utf-8")


def build_fps_pistol() -> None:
    b = ObjBuilder()

    # ==========================================================
    # 1. FRAME (Tactical Matte Dark Polymer)
    # ==========================================================
    b.set_group("Frame", "Mat_PolymerDark")

    # Main lower receiver + dust cover (chamfered octagonal section)
    frame_prof = [
        (-0.0145, -0.014), (0.0145, -0.014),
        (0.0165, -0.008), (0.0165, 0.004),
        (0.0145, 0.006), (-0.0145, 0.006),
        (-0.0165, 0.004), (-0.0165, -0.008),
    ]
    b.add_extruded_profile_z(frame_prof, z0=-0.072, z1=0.118)

    # Slanted nose under muzzle (dust cover taper)
    b.add_extruded_profile_z(
        [(-0.013, -0.012), (0.013, -0.012), (0.015, 0.004), (-0.015, 0.004)],
        z0=0.118, z1=0.130, scale_front=(0.88, 0.72), offset_front=(0.0, 0.002)
    )

    # Picatinny under-barrel accessory rail with 3 real slots
    for k in range(4):
        z_slot = 0.068 + k * 0.014
        b.add_box(0.0, -0.0165, z_slot, 0.021, 0.006, 0.009, bevel=0.0015)

    # Rear beaver-tail tang (ergonomic curve over hand)
    beavertail_yz = [
        (0.004, -0.070), (0.002, -0.094), (-0.007, -0.092), (-0.014, -0.072)
    ]
    b.add_extruded_profile_x(beavertail_yz, -0.014, 0.014)

    # Ergonomic Grip (angled ~17 deg back, sculpted contour)
    b.add_box(0.0, -0.056, -0.056, 0.030, 0.102, 0.048, rot_x_deg=17.0, bevel=0.004)
    # Flared magwell lip at bottom of grip
    b.add_box(0.0, -0.102, -0.070, 0.034, 0.012, 0.053, rot_x_deg=17.0, bevel=0.0025)

    # Sculpted Trigger Guard (bottom bar, front strut, subtle combat hook)
    b.add_box(0.0, -0.044, 0.006, 0.013, 0.007, 0.052, bevel=0.0015)
    b.add_box(0.0, -0.027, 0.033, 0.013, 0.038, 0.007, rot_x_deg=-14.0, bevel=0.0015)
    b.add_box(0.0, -0.038, -0.020, 0.014, 0.016, 0.012, rot_x_deg=15.0, bevel=0.0015)

    # Controls: slide stop lever (left), takedown lever, magazine release button
    b.add_box(-0.0175, 0.002, -0.018, 0.003, 0.006, 0.028, bevel=0.0008)
    b.add_box(-0.0175, -0.003, 0.028, 0.004, 0.007, 0.012, bevel=0.001)
    b.add_box(-0.0165, -0.024, -0.026, 0.004, 0.009, 0.010, bevel=0.0015)

    # ==========================================================
    # 2. GRIP PANELS (Textured Graphite Inlays)
    # ==========================================================
    b.set_group("GripPanels", "Mat_GripRubber")
    b.add_box(-0.0155, -0.058, -0.056, 0.0035, 0.076, 0.034, rot_x_deg=17.0, bevel=0.0012)
    b.add_box(0.0155, -0.058, -0.056, 0.0035, 0.076, 0.034, rot_x_deg=17.0, bevel=0.0012)
    # Front grip finger ridges
    for i in range(3):
        b.add_box(0.0, -0.038 - i * 0.019, -0.026 - i * 0.006, 0.024, 0.006, 0.006, rot_x_deg=17.0, bevel=0.001)

    # ==========================================================
    # 3. SLIDE (Gunmetal Brushed Steel — Animatable Blowback!)
    # ==========================================================
    b.set_group("Slide", "Mat_SlideMetal")

    # Classic chamfered tactical pistol slide cross-section
    slide_prof = [
        (-0.0160, 0.0055), (0.0160, 0.0055),
        (0.0160, 0.0295), (0.0105, 0.0365),
        (-0.0105, 0.0365), (-0.0160, 0.0295),
    ]
    # Rear section of slide (behind ejection port)
    b.add_extruded_profile_z(slide_prof, z0=-0.078, z1=0.005)
    # Left wall beside ejection port (continuous)
    b.add_extruded_profile_z(
        [(-0.0160, 0.0055), (-0.0060, 0.0055), (-0.0060, 0.0365), (-0.0105, 0.0365), (-0.0160, 0.0295)],
        z0=0.005, z1=0.044
    )
    # Lower right rail under ejection port
    b.add_extruded_profile_z(
        [(0.008, 0.0055), (0.0160, 0.0055), (0.0160, 0.0155), (0.008, 0.0155)],
        z0=0.005, z1=0.044
    )
    # Front section of slide (ahead of ejection port)
    b.add_extruded_profile_z(slide_prof, z0=0.044, z1=0.128)
    # Slight nose bevel at very front of slide
    b.add_extruded_profile_z(slide_prof, z0=0.128, z1=0.133, scale_front=(0.90, 0.90))

    # Rear cocking serrations (7 crisp vertical/slanted ribs on both sides)
    for k in range(7):
        zs = -0.068 + k * 0.0068
        b.add_box(-0.0164, 0.0185, zs, 0.0022, 0.020, 0.0028, rot_x_deg=-8.0)
        b.add_box(0.0164, 0.0185, zs, 0.0022, 0.020, 0.0028, rot_x_deg=-8.0)

    # Front tactical press-check serrations (4 ribs)
    for k in range(4):
        zs = 0.088 + k * 0.0068
        b.add_box(-0.0164, 0.0185, zs, 0.0020, 0.018, 0.0026, rot_x_deg=-8.0)
        b.add_box(0.0164, 0.0185, zs, 0.0020, 0.018, 0.0026, rot_x_deg=-8.0)

    # Rear iron sight (two-post notch sight)
    b.add_box(0.0, 0.038, -0.066, 0.019, 0.0035, 0.011, bevel=0.0008)
    b.add_box(-0.0062, 0.0425, -0.066, 0.0062, 0.0075, 0.009, bevel=0.0008)
    b.add_box(0.0062, 0.0425, -0.066, 0.0062, 0.0075, 0.009, bevel=0.0008)

    # Front iron sight blade
    b.add_box(0.0, 0.0415, 0.120, 0.0042, 0.0095, 0.013, bevel=0.0007)

    # ==========================================================
    # 4. SIGHTS GLOW (3-Dot Night Tritium Iron Sights)
    # ==========================================================
    b.set_group("SightsGlow", "Mat_TritiumGreen")
    # Two rear glowing dots facing the shooter (-Z)
    b.add_box(-0.0062, 0.0425, -0.0710, 0.0026, 0.0026, 0.0014)
    b.add_box(0.0062, 0.0425, -0.0710, 0.0026, 0.0026, 0.0014)
    # Front bright dot facing the shooter
    b.add_box(0.0, 0.0425, 0.1130, 0.0028, 0.0028, 0.0016)

    # ==========================================================
    # 5. STATUS LED (Subtle Rear Slide Ammo Indicator)
    # ==========================================================
    b.set_group("StatusLed", "Mat_StatusLed")
    b.add_box(0.0, 0.0285, -0.0788, 0.016, 0.0042, 0.0016)

    # ==========================================================
    # 6. BARREL (Polished Steel Inner Barrel + Chamber Block)
    # ==========================================================
    b.set_group("Barrel", "Mat_BarrelSteel")
    # Chamber hood visible inside the ejection port
    b.add_box(0.0015, 0.023, 0.024, 0.017, 0.017, 0.039, bevel=0.002)
    # Cylindrical hollow barrel extending to muzzle
    b.add_cylinder_z(0.0, 0.021, z0=0.040, z1=0.141, radius=0.0085, segments=20, hollow_radius=0.0052)
    # Recoil spring guide rod under barrel
    b.add_cylinder_z(0.0, 0.008, z0=0.044, z1=0.132, radius=0.0045, segments=14)

    # ==========================================================
    # 7. SAFETY TIP (High-Visibility Stylized Game Ring at Muzzle)
    # ==========================================================
    b.set_group("SafetyTip", "Mat_SafetyOrange")
    b.add_cylinder_z(0.0, 0.021, z0=0.135, z1=0.144, radius=0.0094, segments=20, hollow_radius=0.0056)

    # ==========================================================
    # 8. TRIGGER (Curved Metallic Trigger)
    # ==========================================================
    b.set_group("Trigger", "Mat_BarrelSteel")
    b.add_box(0.0, -0.021, 0.007, 0.0055, 0.022, 0.005, rot_x_deg=26.0, bevel=0.0008)

    # ==========================================================
    # 9. MAGAZINE (Animatable Removable Magazine!)
    # ==========================================================
    b.set_group("Magazine", "Mat_MagazineMetal")
    # Steel magazine body (fits inside grip, slides out on reload)
    b.add_box(0.0, -0.064, -0.059, 0.022, 0.095, 0.034, rot_x_deg=17.0, bevel=0.002)
    # Extended tactical basepad protruding below magwell
    b.add_box(0.0, -0.112, -0.073, 0.032, 0.015, 0.050, rot_x_deg=17.0, bevel=0.0025)

    b.save(OUT_OBJ)
    print(f"Generated {OUT_OBJ} ({len(b.vertices)} verts, {sum(len(f) for f in b.groups.values())} tris)")


if __name__ == "__main__":
    build_fps_pistol()
