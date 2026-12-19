"""
Generates a stylized, vibrant, multi-part 3D Duck (.obj) for AR Duck Hunt mode.
Separate animatable sub-meshes: Body, Head, NeckRing, Beak, Eyes, Tail, WingLeft, WingRight.
Coordinate convention: Unity (+X right, +Y up, +Z forward flight direction).
Wing pivots are cleanly aligned near the shoulder (+/-X = 0.085, Y = 0.03) so scripts
can hinge-flap WingLeft and WingRight smoothly in flight!
"""
import math
from pathlib import Path

OUT_DIR = Path(__file__).resolve().parent.parent / "Assets" / "_Project" / "Art" / "Models"
OUT_OBJ = OUT_DIR / "AR_Duck.obj"


class ObjBuilder:
    def __init__(self) -> None:
        self.vertices: list[tuple[float, float, float]] = []
        self.normals: list[tuple[float, float, float]] = []
        self.groups: dict[str, list[tuple[str, list[tuple[int, int]]]]] = {}
        self.current_group = "Body"
        self.current_mat = "Mat_Default"

    def set_group(self, group_name: str, mat_name: str) -> None:
        self.current_group = group_name
        self.current_mat = mat_name
        self.groups.setdefault(group_name, [])

    def _add_v(self, v):
        self.vertices.append(v)
        return len(self.vertices)

    def _add_n(self, n):
        lx, ly, lz = n
        m = math.sqrt(lx * lx + ly * ly + lz * lz)
        self.normals.append((lx / m, ly / m, lz / m) if m > 1e-8 else (0.0, 1.0, 0.0))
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

    def add_quad(self, p0, p1, p2, p3):
        self.add_tri(p0, p1, p2)
        self.add_tri(p0, p2, p3)

    def add_ellipsoid(self, cx, cy, cz, rx, ry, rz, lat_seg=10, lon_seg=14, rot_x_deg=0.0):
        rad = math.radians(rot_x_deg)
        cs, sn = math.cos(rad), math.sin(rad)

        def pt(theta, phi):
            x = rx * math.sin(theta) * math.cos(phi)
            y = ry * math.cos(theta)
            z = rz * math.sin(theta) * math.sin(phi)
            ry2 = y * cs - z * sn
            rz2 = y * sn + z * cs
            return (cx + x, cy + ry2, cz + rz2)

        rings = []
        for i in range(lat_seg + 1):
            theta = math.pi * i / lat_seg
            ring = [pt(theta, 2.0 * math.pi * j / lon_seg) for j in range(lon_seg)]
            rings.append(ring)

        for i in range(lat_seg):
            for j in range(lon_seg):
                jn = (j + 1) % lon_seg
                p00, p01 = rings[i][j], rings[i][jn]
                p10, p11 = rings[i + 1][j], rings[i + 1][jn]
                if i == 0:
                    self.add_tri(p00, p11, p10)
                elif i == lat_seg - 1:
                    self.add_tri(p00, p01, p10)
                else:
                    self.add_quad(p00, p01, p11, p10)

    def add_box(self, cx, cy, cz, sx, sy, sz, rot_x_deg=0.0, rot_y_deg=0.0, rot_z_deg=0.0):
        hx, hy, hz = sx * 0.5, sy * 0.5, sz * 0.5
        rx, ry, rz = map(math.radians, (rot_x_deg, rot_y_deg, rot_z_deg))
        cx_r, sx_r = math.cos(rx), math.sin(rx)
        cy_r, sy_r = math.cos(ry), math.sin(ry)
        cz_r, sz_r = math.cos(rz), math.sin(rz)

        def xform(x, y, z):
            # Z -> X -> Y rotation
            x1, y1 = x * cz_r - y * sz_r, x * sz_r + y * cz_r
            y2, z2 = y1 * cx_r - z * sx_r, y1 * sx_r + z * cx_r
            x3, z3 = x1 * cy_r + z2 * sy_r, -x1 * sy_r + z2 * cy_r
            return (cx + x3, cy + y2, cz + z3)

        corners = [
            xform(-hx, -hy, -hz), xform(hx, -hy, -hz), xform(hx, hy, -hz), xform(-hx, hy, -hz),
            xform(-hx, -hy, hz),  xform(hx, -hy, hz),  xform(hx, hy, hz),  xform(-hx, hy, hz),
        ]
        # 6 outward faces
        self.add_quad(corners[0], corners[3], corners[2], corners[1])  # back -Z
        self.add_quad(corners[4], corners[5], corners[6], corners[7])  # front +Z
        self.add_quad(corners[0], corners[1], corners[5], corners[4])  # bottom -Y
        self.add_quad(corners[3], corners[7], corners[6], corners[2])  # top +Y
        self.add_quad(corners[0], corners[4], corners[7], corners[3])  # left -X
        self.add_quad(corners[1], corners[2], corners[6], corners[5])  # right +X

    def add_wing(self, side: float):
        """Builds a sculpted swept wing starting at shoulder x = side * 0.08 outward to tip x = side * 0.44."""
        # Profile stations from shoulder (s=0) to wingtip (s=1)
        stations = [
            # (x_dist, y_off, z_lead, z_trail, thickness)
            (0.00, 0.00,  0.11, -0.10, 0.036),
            (0.11, 0.02,  0.12, -0.12, 0.030),
            (0.24, 0.03,  0.08, -0.13, 0.022),
            (0.36, 0.01, -0.02, -0.12, 0.014),
        ]
        rings = []
        for xd, yo, zl, zt, th in stations:
            x = side * xd
            zm = (zl + zt) * 0.5
            ring = [
                (x, yo, zl),              # leading edge
                (x, yo + th * 0.65, zm),  # upper camber
                (x, yo, zt),              # trailing edge
                (x, yo - th * 0.35, zm),  # lower camber
            ]
            rings.append(ring)

        for i in range(len(rings) - 1):
            r0, r1 = rings[i], rings[i + 1]
            for k in range(4):
                kn = (k + 1) % 4
                if side > 0:
                    self.add_quad(r0[k], r0[kn], r1[kn], r1[k])
                else:
                    self.add_quad(r0[kn], r0[k], r1[k], r1[kn])

        # Cap wingtip
        tip = rings[-1]
        if side > 0:
            self.add_quad(tip[0], tip[1], tip[2], tip[3])
        else:
            self.add_quad(tip[3], tip[2], tip[1], tip[0])

    def save(self, path: Path) -> None:
        path.parent.mkdir(parents=True, exist_ok=True)
        lines = [
            "# AR Duck Hunt - Stylized 3D Flying Mallard Duck",
            "# Generated cleanly for Unity 6 URP",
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


def build_duck():
    b = ObjBuilder()

    # 1. Plump aerodynamic duck body + chest
    b.set_group("Body", "Mat_DuckBody")
    b.add_ellipsoid(0.0, 0.0, 0.0, 0.115, 0.098, 0.215, lat_seg=10, lon_seg=14)
    # Outstretched flying neck base
    b.add_ellipsoid(0.0, 0.045, 0.195, 0.056, 0.056, 0.095, lat_seg=8, lon_seg=12, rot_x_deg=-18.0)

    # 2. Classic white mallard neck ring
    b.set_group("NeckRing", "Mat_DuckWhite")
    b.add_ellipsoid(0.0, 0.068, 0.245, 0.056, 0.056, 0.026, lat_seg=8, lon_seg=12, rot_x_deg=-15.0)

    # 3. Sleek mallard head (vibrant emerald green / blue / gold per variant)
    b.set_group("Head", "Mat_DuckHead")
    b.add_ellipsoid(0.0, 0.088, 0.305, 0.064, 0.062, 0.082, lat_seg=10, lon_seg=14)

    # 4. Flat orange duck bill
    b.set_group("Beak", "Mat_DuckBeak")
    b.add_ellipsoid(0.0, 0.072, 0.395, 0.044, 0.018, 0.062, lat_seg=8, lon_seg=12)
    b.add_ellipsoid(0.0, 0.060, 0.382, 0.036, 0.012, 0.048, lat_seg=6, lon_seg=10)

    # 5. Expressive dark eyes (both sides of head)
    b.set_group("Eyes", "Mat_DuckEye")
    b.add_ellipsoid(-0.052, 0.105, 0.332, 0.014, 0.014, 0.014, lat_seg=6, lon_seg=8)
    b.add_ellipsoid(0.052, 0.105, 0.332, 0.014, 0.014, 0.014, lat_seg=6, lon_seg=8)

    # 6. Tail feathers + tucked orange feet
    b.set_group("Tail", "Mat_DuckWhite")
    b.add_box(0.0, 0.025, -0.235, 0.11, 0.022, 0.11, rot_x_deg=14.0)
    b.set_group("Feet", "Mat_DuckBeak")
    b.add_box(-0.042, -0.052, -0.175, 0.045, 0.014, 0.075, rot_x_deg=-12.0)
    b.add_box(0.042, -0.052, -0.175, 0.045, 0.014, 0.075, rot_x_deg=-12.0)

    # 7. Animatable Wings (vertices centered around local origin x=0 so we offset the pivot cleanly in Unity!)
    b.set_group("WingLeft", "Mat_DuckWing")
    b.add_wing(-1.0)

    b.set_group("WingRight", "Mat_DuckWing")
    b.add_wing(1.0)

    b.save(OUT_OBJ)
    print(f"Generated {OUT_OBJ} ({len(b.vertices)} verts, {sum(len(f) for f in b.groups.values())} tris)")


if __name__ == "__main__":
    build_duck()
