import os
import random
from PIL import Image, ImageDraw, ImageFont

OUT_DIR = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "Assets", "_Project", "Resources", "Props")
os.makedirs(OUT_DIR, exist_ok=True)

SIZE = 512
IMPACT_PATH = r"C:\Windows\Fonts\impact.ttf"
ARIALBD_PATH = r"C:\Windows\Fonts\arialbd.ttf"


def load_font(path, size):
    try:
        return ImageFont.truetype(path, size)
    except Exception:
        return ImageFont.load_default()


def add_grain(img, amount=10, seed=42):
    rng = random.Random(seed)
    px = img.load()
    w, h = img.size
    for y in range(h):
        for x in range(w):
            r, g, b = px[x, y]
            d = rng.randint(-amount, amount)
            px[x, y] = (
                max(0, min(255, r + d)),
                max(0, min(255, g + d)),
                max(0, min(255, b + d)),
            )


def draw_centered(draw, text, y, font, fill):
    bbox = draw.textbbox((0, 0), text, font=font)
    tw = bbox[2] - bbox[0]
    draw.text(((SIZE - tw) // 2, y), text, font=font, fill=fill)


def make_9mm():
    img = Image.new("RGB", (SIZE, SIZE), (24, 62, 118))
    d = ImageDraw.Draw(img)

    # Cream/gold lower band & top flap seam
    d.rectangle([0, 310, SIZE, SIZE], fill=(236, 224, 192))
    d.rectangle([0, 294, SIZE, 314], fill=(214, 168, 52))
    d.rectangle([0, 0, SIZE, 46], fill=(16, 44, 88))
    d.line([0, 46, SIZE, 46], fill=(214, 168, 52), width=6)

    # Outer cardboard border
    d.rectangle([16, 16, SIZE - 16, SIZE - 16], outline=(214, 168, 52), width=6)

    # Bullet silhouettes
    for i, bx in enumerate([90, 128, 166]):
        by = 342
        d.rectangle([bx, by + 40, bx + 24, by + 112], fill=(198, 146, 42), outline=(80, 56, 14), width=2)
        d.pieslice([bx, by + 10, bx + 24, by + 70], 180, 360, fill=(176, 108, 46), outline=(80, 56, 14), width=2)

    f_big = load_font(IMPACT_PATH, 106)
    f_mid = load_font(ARIALBD_PATH, 42)
    f_sm = load_font(ARIALBD_PATH, 30)

    draw_centered(d, "9MM", 76, f_big, (248, 248, 250))
    draw_centered(d, "LUGER • FMJ", 198, f_mid, (240, 196, 72))
    d.text((230, 355), "50 ROUNDS", font=f_mid, fill=(24, 48, 86))
    d.text((232, 412), "115 GR • BRASS", font=f_sm, fill=(64, 62, 54))

    add_grain(img, amount=8, seed=1)
    path = os.path.join(OUT_DIR, "Tex_AmmoBox_9mm.png")
    img.save(path)
    return path


def make_12g():
    img = Image.new("RGB", (SIZE, SIZE), (168, 24, 24))
    d = ImageDraw.Draw(img)

    # Classic black & gold hunting stripe
    d.rectangle([0, 0, SIZE, 54], fill=(22, 22, 24))
    d.rectangle([0, 316, SIZE, SIZE], fill=(24, 22, 22))
    d.rectangle([0, 302, SIZE, 320], fill=(226, 180, 48))
    d.rectangle([18, 18, SIZE - 18, SIZE - 18], outline=(226, 180, 48), width=6)

    # Horizontal 12G shotgun shell graphic
    sx, sy = 76, 358
    d.rectangle([sx, sy, sx + 152, sy + 64], fill=(196, 26, 24), outline=(12, 12, 12), width=3)
    d.rectangle([sx + 132, sy - 2, sx + 190, sy + 66], fill=(214, 174, 58), outline=(80, 56, 14), width=3)
    d.rectangle([sx + 188, sy - 5, sx + 198, sy + 69], fill=(238, 200, 80))

    f_big = load_font(IMPACT_PATH, 102)
    f_mid = load_font(ARIALBD_PATH, 40)
    f_sm = load_font(ARIALBD_PATH, 28)

    draw_centered(d, "12 GAUGE", 84, f_big, (252, 246, 232))
    draw_centered(d, "BUCKSHOT • 00", 206, f_mid, (242, 198, 66))
    d.text((302, 352), "25 SHELLS", font=f_mid, fill=(246, 244, 236))
    d.text((306, 404), '2-3/4" MAX', font=f_sm, fill=(226, 180, 48))

    add_grain(img, amount=9, seed=2)
    path = os.path.join(OUT_DIR, "Tex_AmmoBox_12G.png")
    img.save(path)
    return path


def make_uzi():
    img = Image.new("RGB", (SIZE, SIZE), (34, 38, 44))
    d = ImageDraw.Draw(img)

    # Hazard yellow/black diagonal caution band across top & bottom
    for band_y in (0, 448):
        d.rectangle([0, band_y, SIZE, band_y + 64], fill=(238, 188, 28))
        for x in range(-64, SIZE + 64, 56):
            poly = [(x, band_y + 64), (x + 28, band_y + 64), (x + 56, band_y), (x + 28, band_y)]
            d.polygon(poly, fill=(22, 24, 28))

    d.rectangle([18, 80, SIZE - 18, 432], outline=(238, 188, 28), width=6)
    d.rectangle([34, 96, SIZE - 34, 416], outline=(84, 92, 102), width=3)

    # Stencil corner brackets
    f_big = load_font(IMPACT_PATH, 94)
    f_mid = load_font(ARIALBD_PATH, 42)
    f_sm = load_font(ARIALBD_PATH, 32)

    draw_centered(d, "9x19MM", 118, f_big, (242, 198, 42))
    draw_centered(d, "SMG • NATO", 232, f_mid, (242, 245, 248))
    d.line([64, 294, SIZE - 64, 294], fill=(238, 188, 28), width=5)
    draw_centered(d, "100 ROUNDS • FMJ", 322, f_sm, (214, 222, 232))
    draw_centered(d, "FULL METAL JACKET", 368, load_font(ARIALBD_PATH, 24), (156, 168, 182))

    add_grain(img, amount=10, seed=3)
    path = os.path.join(OUT_DIR, "Tex_AmmoBox_Uzi.png")
    img.save(path)
    return path


def make_ak47():
    img = Image.new("RGB", (SIZE, SIZE), (68, 78, 52))
    d = ImageDraw.Draw(img)

    # Embossed steel stamping border & horizontal stiffening ribs
    d.rectangle([14, 14, SIZE - 14, SIZE - 14], outline=(42, 48, 32), width=12)
    d.rectangle([30, 30, SIZE - 30, SIZE - 30], outline=(92, 104, 72), width=4)
    for ry in (88, 424):
        d.rectangle([36, ry, SIZE - 36, ry + 14], fill=(50, 58, 38))
        d.line([36, ry + 14, SIZE - 36, ry + 14], fill=(96, 108, 76), width=3)

    # Corner rivets
    for rx in (44, SIZE - 44):
        for ry in (44, SIZE - 44):
            d.ellipse([rx - 9, ry - 9, rx + 9, ry + 9], fill=(48, 56, 36), outline=(104, 116, 84), width=2)

    stencil = (232, 198, 78)
    stencil_dim = (206, 174, 62)

    f_big = load_font(IMPACT_PATH, 88)
    f_mid = load_font(ARIALBD_PATH, 42)
    f_sm = load_font(ARIALBD_PATH, 32)

    draw_centered(d, "7.62 x 39MM", 122, f_big, stencil)
    draw_centered(d, "500 RDS • FMJ", 232, f_mid, stencil)
    d.line([70, 294, SIZE - 70, 294], fill=stencil_dim, width=5)
    draw_centered(d, "LOT AK-47 • M43", 316, f_sm, stencil_dim)
    draw_centered(d, "STEEL CASE • BALL", 364, load_font(ARIALBD_PATH, 26), (186, 168, 92))

    # Slight weathered paint scuffs
    rng = random.Random(4)
    for _ in range(90):
        x = rng.randint(0, SIZE - 1)
        y = rng.randint(0, SIZE - 1)
        w = rng.randint(2, 18)
        d.line([x, y, min(SIZE - 1, x + w), y], fill=(56, 64, 42), width=1)

    add_grain(img, amount=11, seed=4)
    path = os.path.join(OUT_DIR, "Tex_AmmoCrate_AK47.png")
    img.save(path)
    return path


def main():
    for fn in (make_9mm, make_12g, make_uzi, make_ak47):
        p = fn()
        print("Wrote", p, os.path.getsize(p), "bytes")


if __name__ == "__main__":
    main()
