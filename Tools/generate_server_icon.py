import os
from PIL import Image, ImageDraw

OUT_PATH = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "Assets", "_Project", "Art", "UI", "UI_ServerIcon.png")
os.makedirs(os.path.dirname(OUT_PATH), exist_ok=True)

SIZE = 128
img = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
d = ImageDraw.Draw(img)

# Sleek 3-unit stacked server rack blades in crisp cyan-white with glowing green status LEDs
blade_ys = [16, 48, 80]
for by in blade_ys:
    # Dark outer bevel shadow
    d.rounded_rectangle([14, by + 2, 114, by + 28], radius=6, fill=(18, 34, 58, 255))
    # Bright cyan-white blade body
    d.rounded_rectangle([14, by, 114, by + 24], radius=6, fill=(92, 224, 255, 255), outline=(228, 248, 255, 255), width=2)
    # Recessed dark ventilation strip
    d.rounded_rectangle([24, by + 7, 74, by + 17], radius=2, fill=(14, 28, 48, 255))
    for vx in [30, 40, 50, 60]:
        d.rectangle([vx, by + 9, vx + 4, by + 15], fill=(64, 138, 176, 255))
    # Glowing green status LEDs
    d.ellipse([84, by + 7, 94, by + 17], fill=(42, 240, 128, 255))
    d.ellipse([98, by + 8, 106, by + 16], fill=(255, 212, 68, 255))

# Subtle base stand indicator
d.rounded_rectangle([38, 110, 90, 116], radius=3, fill=(92, 224, 255, 230))

img.save(OUT_PATH)
print("Wrote", OUT_PATH, os.path.getsize(OUT_PATH), "bytes")
