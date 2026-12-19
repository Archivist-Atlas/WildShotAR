"""
Downloads CC0 photorealistic countryside 3D models & PBR textures from Poly Haven's public API:
- 3D FBX Models: flower_ursinia (yellow wildflowers), flower_gazania (warm roadside flowers)
- PBR Textures (1K):
  - brown_mud_dry (dirt country path)
  - withered_grass (golden wheatfield ground)
  - brown_planks_05 (barn & fence timber planks)
  - corrugated_iron_02 (weathered corrugated metal barn roof)
  - jolcham_oak_bark_01 (deciduous oak/poplar bark)
  - island_tree_01 leaves_diff + leaves_alpha (real scanned broadleaf tree leaves!)
"""
import json
import urllib.request
from pathlib import Path
from PIL import Image, ImageFilter

ROOT = Path(__file__).resolve().parent.parent / "Assets" / "_Project" / "Art" / "Fields3D"
MODELS_DIR = ROOT / "Models"
TEX_DIR = ROOT / "Textures"
TMP_DIR = Path(__file__).resolve().parent.parent / "Library" / "PolyHavenCache"

HEADERS = {"User-Agent": "ARFPS-Unity6-FieldsBuilder/1.0"}


def fetch_json(url: str) -> dict:
    req = urllib.request.Request(url, headers=HEADERS)
    with urllib.request.urlopen(req, timeout=25) as r:
        return json.loads(r.read().decode("utf-8"))


def download_file(url: str, dest: Path) -> Path:
    dest.parent.mkdir(parents=True, exist_ok=True)
    if dest.exists() and dest.stat().st_size > 1000:
        print(f"  [cached] {dest.name} ({dest.stat().st_size // 1024} KB)")
        return dest
    req = urllib.request.Request(url, headers=HEADERS)
    with urllib.request.urlopen(req, timeout=60) as r:
        data = r.read()
    dest.write_bytes(data)
    print(f"  [saved]  {dest.name} ({len(data) // 1024} KB)")
    return dest


def merge_diff_and_alpha(diff_path: Path, alpha_path: Path, out_rgba_path: Path, max_size: int = 1024) -> None:
    rgb = Image.open(diff_path).convert("RGB")
    alpha = Image.open(alpha_path).convert("L")
    if rgb.size != alpha.size:
        alpha = alpha.resize(rgb.size, Image.Resampling.BILINEAR)
    if rgb.width > max_size or rgb.height > max_size:
        rgb = rgb.resize((max_size, max_size), Image.Resampling.LANCZOS)
        alpha = alpha.resize((max_size, max_size), Image.Resampling.LANCZOS)

    blurred = rgb.filter(ImageFilter.GaussianBlur(radius=4))
    clean_rgb = Image.composite(rgb, blurred, alpha.point(lambda p: 255 if p > 40 else 0))

    rgba = clean_rgb.convert("RGBA")
    rgba.putalpha(alpha)
    out_rgba_path.parent.mkdir(parents=True, exist_ok=True)
    rgba.save(out_rgba_path, "PNG", optimize=True)
    print(f"  [merged] {out_rgba_path.name} ({rgba.width}x{rgba.height}, {out_rgba_path.stat().st_size // 1024} KB)")


def download_fbx_model(slug: str) -> None:
    print(f"\n=== Poly Haven 3D Model: {slug} ===")
    meta = fetch_json(f"https://api.polyhaven.com/files/{slug}")
    download_file(meta["fbx"]["1k"]["fbx"]["url"], MODELS_DIR / f"{slug}.fbx")

    d1k = meta["Diffuse"]["1k"]
    diff_url = (d1k.get("jpg") or d1k.get("png"))["url"]
    a1k = meta["Alpha"]["1k"]
    alpha_url = (a1k.get("png") or a1k.get("jpg"))["url"]

    d_tmp = download_file(diff_url, TMP_DIR / f"{slug}_diff.jpg")
    a_tmp = download_file(alpha_url, TMP_DIR / f"{slug}_alpha.png")
    merge_diff_and_alpha(d_tmp, a_tmp, TEX_DIR / f"{slug}_albedo_rgba.png", max_size=1024)

    if "nor_gl" in meta and "1k" in meta["nor_gl"]:
        n1k = meta["nor_gl"]["1k"]
        nurl = (n1k.get("jpg") or n1k.get("png"))["url"]
        ext = ".png" if nurl.endswith(".png") else ".jpg"
        download_file(nurl, TEX_DIR / f"{slug}_nor_gl{ext}")


def download_pbr_texture(slug: str) -> None:
    print(f"\n=== Poly Haven PBR Texture: {slug} ===")
    meta = fetch_json(f"https://api.polyhaven.com/files/{slug}")
    d1k = meta["Diffuse"]["1k"]
    durl = (d1k.get("jpg") or d1k.get("png"))["url"]
    download_file(durl, TEX_DIR / f"{slug}_diff.jpg")

    if "nor_gl" in meta and "1k" in meta["nor_gl"]:
        n1k = meta["nor_gl"]["1k"]
        nurl = (n1k.get("jpg") or n1k.get("png"))["url"]
        ext = ".png" if nurl.endswith(".png") else ".jpg"
        download_file(nurl, TEX_DIR / f"{slug}_nor_gl{ext}")


def download_broadleaf_textures() -> None:
    print("\n=== Poly Haven Broadleaf Foliage Textures: island_tree_01 ===")
    meta = fetch_json("https://api.polyhaven.com/files/island_tree_01")
    ld = download_file(meta["leaves_diff"]["1k"]["jpg"]["url"], TMP_DIR / "island_tree_01_leaves_diff.jpg")
    la = download_file(meta["leaves_alpha"]["1k"]["png"]["url"], TMP_DIR / "island_tree_01_leaves_alpha.png")
    merge_diff_and_alpha(ld, la, TEX_DIR / "island_tree_01_leaves_rgba.png", max_size=1024)


def main() -> None:
    MODELS_DIR.mkdir(parents=True, exist_ok=True)
    TEX_DIR.mkdir(parents=True, exist_ok=True)

    # 1. Real scanned 3D roadside wildflowers
    download_fbx_model("flower_ursinia")
    download_fbx_model("flower_gazania")

    # 2. Real scanned countryside PBR textures
    download_pbr_texture("brown_mud_dry")
    download_pbr_texture("withered_grass")
    download_pbr_texture("brown_planks_05")
    download_pbr_texture("corrugated_iron_02")
    download_pbr_texture("jolcham_oak_bark_01")

    # 3. Real scanned broadleaf foliage leaves
    download_broadleaf_textures()

    print("\nALL POLY HAVEN CC0 FIELDS ASSETS READY!")


if __name__ == "__main__":
    main()
