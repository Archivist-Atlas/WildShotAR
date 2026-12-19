"""
Generates a high-detail, smooth-shaded, articulated Side-by-Side Double-Barrel
Break-Action Hunting Shotgun (.obj) for Solo Duck Hunt (AR & Scenic 3D).

Visual upgrades:
- Smooth radial vertex normals on twin 12-gauge barrels, tapered walnut forend,
  and 12G shells (no blocky faceted shading!).
- Sculpted engraved silver receiver side-plates (lockplates) & scalloped breech shoulders.
- Ventilated sighting rib with raised bridge posts + glowing fiber-optic front sight bead
  at (0, 0.036, 0.555) for exact crosshair alignment!
- Articulated hinge point at (0, -0.008, 0.060) so Barrels + Forend + Rib + FrontSight
  pivot open smoothly 42° during break-action reload.
"""
import math
from pathlib import Path

OUT_DIR = Path(__file__).resolve().parent.parent / "Assets" / "_Project" / "Art" / "Models"
OUT_OBJ = OUT_DIR / "FPS_Shotgun.obj"


class ObjBuilder:
    def __init__(self) -> None:
        self.vertices: list[tuple[float, float, float]] = []
        self.normals: list[tuple[float, float, float]] = []
        self.groups: dict[str, list[tuple[str, list[tuple[int, int]]]]] = {}
        self.current_group = "Default"
        self.current_mat = "DefaultMat"

    def set_group(self, g: str, m: str) -> None:
        self.current_group = g
        self.current_mat = m
        self.groups.setdefault(g, [])

    def _add_v(self, v):
        self.vertices.append(v)
        return len(self.vertices)

    def _add_n(self, n):
        lx, ly, lz = n
        mag = math.sqrt(lx * lx + ly * ly + lz * lz)
        self.normals.append((lx / mag, ly / mag, lz / mag) if mag > 1e-8 else (0.0, 1.0, 0.0))
        return len(self.normals)

    def add_tri(self, p0, p1, p2):
        ux, uy, uz = p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2]
        vx, vy, vz = p2[0] - p0[0], p2[1] - p0[1], p2[2] - p0[2]
        nx = uy * vz - uz * vy
        ny = uz * vx - ux * vz
        nz = ux * vy - uy * vx
        ni = self._add_n((nx, ny, nz))
        i0, i1, i2 = self._add_v(p0), self._add_v(p1), self._add_v(p2)
        self.groups[self.current_group].append((self.current_mat, [(i0, ni), (i1, ni), (i2, ni)]))

    def add_smooth_quad(self, p0, n0, p1, n1, p2, n2, p3, n3):
        v0, v1, v2, v3 = self._add_v(p0), self._add_v(p1), self._add_v(p2), self._add_v(p3)
        ni0, ni1, ni2, ni3 = self._add_n(n0), self._add_n(n1), self._add_n(n2), self._add_n(n3)
        self.groups[self.current_group].append((self.current_mat, [(v0, ni0), (v1, ni1), (v2, ni2)]))
        self.groups[self.current_group].append((self.current_mat, [(v0, ni0), (v2, ni2), (v3, ni3)]))

    def add_quad(self, p0, p1, p2, p3):
        self.add_tri(p0, p1, p2)
        self.add_tri(p0, p2, p3)

    def add_box(self, cx, cy, cz, sx, sy, sz, rot_x_deg=0.0, rot_y_deg=0.0, bevel=0.0):
        hx, hy, hz = sx * 0.5, sy * 0.5, sz * 0.5
        if bevel > 0.0 and bevel < min(hx, hy) * 0.9:
            b = bevel
            prof = [
                (-hx + b, -hy), (hx - b, -hy), (hx, -hy + b), (hx, hy - b),
                (hx - b, hy), (-hx + b, hy), (-hx, hy - b), (-hx, -hy + b)
            ]
        else:
            prof = [(-hx, -hy), (hx, -hy), (hx, hy), (-hx, hy)]

        rx, ry = math.radians(rot_x_deg), math.radians(rot_y_deg)
        cxr, sxr = math.cos(rx), math.sin(rx)
        cyr, syr = math.cos(ry), math.sin(ry)

        def xform(x, y, z):
            y1 = y * cxr - z * sxr
            z1 = y * sxr + z * cxr
            x2 = x * cyr + z1 * syr
            z2 = -x * syr + z1 * cyr
            return (cx + x2, cy + y1, cz + z2)

        n = len(prof)
        back = [xform(x, y, -hz) for (x, y) in prof]
        front = [xform(x, y, hz) for (x, y) in prof]
        for i in range(n):
            j = (i + 1) % n
            self.add_quad(back[i], back[j], front[j], front[i])
        bc, fc = xform(0, 0, -hz), xform(0, 0, hz)
        for i in range(n):
            j = (i + 1) % n
            self.add_tri(bc, back[j], back[i])
            self.add_tri(fc, front[i], front[j])

    def add_smooth_cylinder_z(self, cx, cy, z0, z1, r0, r1=None, segments=28, hollow_r=0.0):
        if r1 is None:
            r1 = r0
        dz = z1 - z0
        slope = (r0 - r1) / dz if abs(dz) > 1e-6 else 0.0

        ring0, ring1, norms = [], [], []
        for i in range(segments):
            a = 2.0 * math.pi * i / segments
            ca, sa = math.cos(a), math.sin(a)
            ring0.append((cx + ca * r0, cy + sa * r0, z0))
            ring1.append((cx + ca * r1, cy + sa * r1, z1))
            norms.append((ca, sa, slope))

        for i in range(segments):
            j = (i + 1) % segments
            self.add_smooth_quad(
                ring0[i], norms[i],
                ring0[j], norms[j],
                ring1[j], norms[j],
                ring1[i], norms[i],
            )

        if hollow_r > 0.0 and hollow_r < min(r0, r1):
            in0, in1, in_norms = [], [], []
            for i in range(segments):
                a = 2.0 * math.pi * i / segments
                ca, sa = math.cos(a), math.sin(a)
                in0.append((cx + ca * hollow_r, cy + sa * hollow_r, z0))
                in1.append((cx + ca * hollow_r, cy + sa * hollow_r, z1))
                in_norms.append((-ca, -sa, 0.0))
            for i in range(segments):
                j = (i + 1) % segments
                self.add_smooth_quad(
                    in1[i], in_norms[i],
                    in1[j], in_norms[j],
                    in0[j], in_norms[j],
                    in0[i], in_norms[i],
                )
                self.add_quad(ring1[i], ring1[j], in1[j], in1[i])
                self.add_quad(in0[i], in0[j], ring0[j], ring0[i])
        else:
            c0, c1 = (cx, cy, z0), (cx, cy, z1)
            for i in range(segments):
                j = (i + 1) % segments
                self.add_tri(c0, ring0[j], ring0[i])
                self.add_tri(c1, ring1[i], ring1[j])

    def add_sculpted_loft_z(self, sections: list[tuple[float, float, float, float, float]], segments=22):
        """
        Smooth organic elliptical/squircle loft along Z.
        Each section: (z, cy, rx, ry, bottom_flatness)
        """
        rings = []
        ring_norms = []
        for (z, cy, rx, ry, power) in sections:
            pts = []
            nrms = []
            for i in range(segments):
                a = 2.0 * math.pi * i / segments
                ca, sa = math.cos(a), math.sin(a)
                # Superellipse cross-section for sleek ergonomic wood curves
                sx = math.copysign(abs(ca) ** power, ca) * rx
                sy = math.copysign(abs(sa) ** power, sa) * ry
                pts.append((sx, cy + sy, z))
                nrms.append((ca / max(rx, 1e-4), sa / max(ry, 1e-4), 0.0))
            rings.append(pts)
            ring_norms.append(nrms)

        for s in range(len(rings) - 1):
            rA, rB = rings[s], rings[s + 1]
            nA, nB = ring_norms[s], ring_norms[s + 1]
            for i in range(segments):
                j = (i + 1) % segments
                self.add_smooth_quad(rA[i], nA[i], rA[j], nA[j], rB[j], nB[j], rB[i], nB[i])

        # Cap back & front
        z0, cy0 = sections[0][0], sections[0][1]
        z1, cy1 = sections[-1][0], sections[-1][1]
        c0 = (0.0, cy0, z0)
        c1 = (0.0, cy1, z1)
        for i in range(segments):
            j = (i + 1) % segments
            self.add_tri(c0, rings[0][j], rings[0][i])
            self.add_tri(c1, rings[-1][i], rings[-1][j])

    def save(self, path: Path) -> None:
        path.parent.mkdir(parents=True, exist_ok=True)
        lines = [
            "# AR FPS - Upgraded Smooth-Shaded Articulated Double-Barrel Hunting Shotgun",
            "",
        ]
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
                v_str = " ".join(f"{vi}//{ni}" for (vi, ni) in reversed(verts))
                lines.append(f"f {v_str}")
            lines.append("")
        path.write_text("\n".join(lines), encoding="utf-8")


def build_shotgun() -> None:
    b = ObjBuilder()

    # ==========================================================
    # 1. SCULPTED WALNUT WOOD STOCK (Tucked cleanly behind camera when aiming)
    # ==========================================================
    b.set_group("StockWood", "Mat_ShotgunWood")
    b.add_sculpted_loft_z([
        (-0.340, -0.078, 0.022, 0.048, 0.78),
        (-0.220, -0.058, 0.021, 0.040, 0.78),
        (-0.115, -0.032, 0.019, 0.024, 0.85),
        (-0.048, -0.008, 0.023, 0.022, 0.80),
    ], segments=20)

    # Dark rubber recoil pad at far rear
    b.set_group("ButtPad", "Mat_ShotgunMetalDark")
    b.add_box(0.0, -0.079, -0.348, 0.042, 0.094, 0.016, rot_x_deg=-9.0, bevel=0.006)

    # ==========================================================
    # 2. LUXURY ENGRAVED SILVER/STEEL RECEIVER & LOCKPLATES
    # ==========================================================
    b.set_group("Receiver", "Mat_ShotgunReceiver")
    # Smooth sculpted receiver body
    b.add_sculpted_loft_z([
        (-0.052, 0.000, 0.025, 0.022, 0.72),
        (-0.010, 0.004, 0.028, 0.025, 0.65),
        (0.045,  0.007, 0.029, 0.026, 0.62),
        (0.062,  0.009, 0.028, 0.025, 0.65),
    ], segments=22)

    # Twin scalloped breech bolster domes matching the two barrels!
    b.add_smooth_cylinder_z(-0.0158, 0.0185, 0.030, 0.064, 0.0168, 0.0164, segments=22)
    b.add_smooth_cylinder_z(0.0158,  0.0185, 0.030, 0.064, 0.0168, 0.0164, segments=22)

    # Under-lug hinge housing at exact pivot Z = +0.060
    b.add_box(0.0, -0.012, 0.060, 0.044, 0.020, 0.036, bevel=0.004)

    # Raised engraved filigree side-plates & top tang accent
    b.set_group("ReceiverEngraving", "Mat_ShotgunSilver")
    b.add_box(-0.0285, 0.004, 0.012, 0.004, 0.030, 0.078, bevel=0.0015)
    b.add_box(0.0285,  0.004, 0.012, 0.004, 0.030, 0.078, bevel=0.0015)
    b.add_box(0.0, 0.026, -0.026, 0.018, 0.006, 0.052, rot_x_deg=-8.0, bevel=0.002)

    # Trigger guard loop
    b.set_group("Receiver", "Mat_ShotgunReceiver")
    b.add_box(0.0, -0.034, -0.018, 0.015, 0.005, 0.068, bevel=0.0015)
    b.add_box(0.0, -0.022, 0.016, 0.015, 0.024, 0.005, rot_x_deg=-12.0, bevel=0.001)
    b.add_box(0.0, -0.022, -0.050, 0.015, 0.024, 0.005, rot_x_deg=18.0, bevel=0.001)

    # Top Break-Open Thumb Lever + Safety Tang Switch
    b.set_group("BreakLever", "Mat_ShotgunMetalDark")
    b.add_box(0.0, 0.033, -0.014, 0.009, 0.007, 0.044, rot_x_deg=-5.0, bevel=0.002)
    b.add_smooth_cylinder_z(0.0, 0.034, 0.006, 0.022, 0.008, 0.008, segments=14)

    # Gold-Plated Double Triggers
    b.set_group("Triggers", "Mat_ShotgunBrass")
    b.add_box(0.0, -0.021, -0.008, 0.0045, 0.020, 0.0045, rot_x_deg=22.0)
    b.add_box(0.0, -0.022, -0.026, 0.0045, 0.020, 0.0045, rot_x_deg=22.0)

    # ==========================================================
    # 3. SMOOTH TWIN 12-GAUGE BLUED-STEEL BARRELS (Pivot around Z=0.060!)
    # ==========================================================
    b.set_group("Barrels", "Mat_ShotgunMetalDark")
    # Twin full-length tapered barrels Z = 0.062 -> 0.556
    b.add_smooth_cylinder_z(-0.0158, 0.0185, 0.062, 0.556, 0.0156, 0.0132, segments=28, hollow_r=0.0096)
    b.add_smooth_cylinder_z(0.0158,  0.0185, 0.062, 0.556, 0.0156, 0.0132, segments=28, hollow_r=0.0096)

    # Machined ventilated top sighting rib (clean low profile between barrels)
    b.add_box(0.0, 0.0325, 0.308, 0.0115, 0.0045, 0.486, bevel=0.0012)
    # Ventilated rib posts along barrel length for realistic sporting-shotgun detail
    for i in range(11):
        pz = 0.092 + i * 0.043
        b.add_box(0.0, 0.0285, pz, 0.0085, 0.0065, 0.012, bevel=0.001)

    # Under-rib joining twin barrels cleanly
    b.add_box(0.0, 0.005, 0.305, 0.015, 0.008, 0.478)

    # Mid-rib subtle brass guide bead + front brass sight pedestal
    b.set_group("BrassBead", "Mat_ShotgunBrass")
    b.add_smooth_cylinder_z(0.0, 0.0355, 0.285, 0.293, 0.0022, 0.0022, segments=12)
    b.add_box(0.0, 0.0355, 0.542, 0.0065, 0.0042, 0.018, bevel=0.001)

    # Bright Glowing Fiber-Optic Front Sight Bead right at muzzle (0, 0.0385, 0.548) -> aligns with crosshair!
    b.set_group("SightBeadGlow", "Mat_ShotgunFiberSight")
    b.add_smooth_cylinder_z(0.0, 0.0392, 0.534, 0.552, 0.0032, 0.0032, segments=16)

    # Sleek High-Visibility Safety Tip Collar Rings right at muzzle edge (Z = 0.548 -> 0.560)
    b.set_group("SafetyTips", "Mat_SafetyOrange")
    b.add_smooth_cylinder_z(-0.0158, 0.0185, 0.548, 0.560, 0.0138, 0.0136, segments=28, hollow_r=0.0098)
    b.add_smooth_cylinder_z(0.0158,  0.0185, 0.548, 0.560, 0.0138, 0.0136, segments=28, hollow_r=0.0098)

    # Sculpted Ergonomic Walnut Forend (rounded beaver-tail grip under barrels!)
    b.set_group("ForendWood", "Mat_ShotgunWood")
    b.add_sculpted_loft_z([
        (0.068, -0.001, 0.028, 0.017, 0.72),
        (0.115, -0.003, 0.029, 0.019, 0.74),
        (0.220, -0.003, 0.027, 0.018, 0.76),
        (0.295,  0.000, 0.023, 0.014, 0.80),
        (0.320,  0.003, 0.016, 0.009, 0.85),
    ], segments=22)

    # Darker checkered side grip panels & silver forend latch nosepiece
    b.set_group("ForendCheckering", "Mat_ShotgunWoodDark")
    b.add_box(-0.0275, -0.002, 0.190, 0.0035, 0.015, 0.135, bevel=0.001)
    b.add_box(0.0275,  -0.002, 0.190, 0.0035, 0.015, 0.135, bevel=0.001)
    b.set_group("ForendIron", "Mat_ShotgunSilver")
    b.add_box(0.0, -0.017, 0.115, 0.016, 0.006, 0.056, bevel=0.0015)

    # ==========================================================
    # 4. TWO 12-GAUGE SHELLS (Smooth red hulls + gleaming brass rims!)
    # ==========================================================
    b.set_group("ShellsRed", "Mat_ShellRed")
    b.add_smooth_cylinder_z(-0.0158, 0.0185, 0.074, 0.130, 0.0093, 0.0093, segments=20)
    b.add_smooth_cylinder_z(0.0158,  0.0185, 0.074, 0.130, 0.0093, 0.0093, segments=20)

    b.set_group("ShellsBrass", "Mat_ShotgunBrass")
    b.add_smooth_cylinder_z(-0.0158, 0.0185, 0.062, 0.078, 0.0099, 0.0099, segments=20)
    b.add_smooth_cylinder_z(0.0158,  0.0185, 0.062, 0.078, 0.0099, 0.0099, segments=20)

    b.save(OUT_OBJ)
    print(f"Generated {OUT_OBJ} ({len(b.vertices)} verts, {sum(len(f) for f in b.groups.values())} tris)")


if __name__ == "__main__":
    build_shotgun()
